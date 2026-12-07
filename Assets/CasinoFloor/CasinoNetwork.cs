using UnityEngine;
using System.Collections.Generic;
using CyberCasino.Poker;
using UnityEngine.SceneManagement;

public sealed class CasinoNetwork : MonoBehaviour
{
    const float ConnectionTime = 0.5f;
    const string Lobby = "lobby";
    internal const string SlotPanelId = "slots";
    readonly Dictionary<string, CasinoAnchor> nodes = new Dictionary<string, CasinoAnchor>();
    readonly List<CasinoAnchor> tables = new List<CasinoAnchor>();
    readonly CasinoConsole console = new CasinoConsole();
    readonly RouletteTable roulette = new RouletteTable();
    readonly BlackjackTable blackjack = new BlackjackTable();
    readonly DuckRaceTable duckRace = new DuckRaceTable();
    readonly PinballTable pinball = new PinballTable();
    readonly CasinoFeedOverlay overlay = new CasinoFeedOverlay();
    [SerializeField] PokerTableView pokerViewPrefab;
    [SerializeField] SlotMachineSkillSettings slotSkills = new SlotMachineSkillSettings();
    [Header("Poker guest mission markers (-1 = none, seats 0 / 1 / 2)")]
    [Range(-1, 2)] public int pokerPartnerSeat = 0;
    [Range(-1, 2)] public int pokerEscortSeat = -1;
    PokerTerminal poker;
    DiceTerminal dice;
    CasinoRewardView rewards;
    Camera feed;
    CasinoAnchor hover, destination, activeTable;
    string nextZone;
    float elapsed, connectionStarted, leftLight, rightLight;
    Vector2 startCenter;
    float startSize;
    MirrorVisitor visitor;
    bool focused = true;
    bool applicationPaused;
    bool PlayPaused => !focused || applicationPaused || (dice != null && dice.IsPaused);
    UpgradeId? claimedUpgrade;
    bool RewardVisible => claimedUpgrade.HasValue || (Session.Run.HasOffer &&
        (poker == null || !poker.IsShowingPayout) && !roulette.IsShowingResult && !blackjack.IsShowingResult &&
        (dice == null || !dice.IsShowingResult) && !duckRace.IsShowingResult && !pinball.IsShowingResult &&
        !console.IsShowingTableResult);

    public string Zone { get; private set; } = Lobby;
    public string Panel { get; private set; } = "";
    public bool IsConnecting => nextZone != null;
    public string FocusedTarget => hover ? hover.anchorId : "";
    public CasinoSession Session { get; private set; }

    void Awake()
    {
        feed = Camera.main;
        Session = new CasinoSession(slotSkills);
        foreach (var node in FindObjectsOfType<CasinoAnchor>())
        {
            nodes.Add(node.anchorId, node);
            if (node.anchorId.StartsWith("table.")) tables.Add(node);
        }
        visitor = new MirrorVisitor(transform, nodes);
        if (pokerViewPrefab)
            poker = new PokerTerminal(pokerViewPrefab, transform, Session, nodes, Back);
        if (nodes.TryGetValue(DiceTerminal.AnchorId, out var diceTable))
        {
            diceTable.displayName = "Three-Dice Table";
            dice = new DiceTerminal(Session, Back, pokerViewPrefab ? pokerViewPrefab.FeltSprite : null,
                new[] { GuestSprite("npc.guest1"), GuestSprite("npc.guest2"), GuestSprite("npc.guard1") });
        }
        rewards = new CasinoRewardView(transform, ClaimUpgrade, () => Session.RerollUpgrades(),
            ReturnAfterReward, ContinueAfterReward, WithdrawAfterReward);
        SetLens(Lobby, 1f);
        if (Session.RouletteSpinsCompleted > 0 &&
            nodes.TryGetValue(RouletteGame.AnchorId, out var wheel)) BeginConnection(Lobby, wheel);
    }

    void Update()
    {
        if (!PlayPaused)
            Session.Tick(Time.deltaTime, choosingDestination: claimedUpgrade.HasValue);
        visitor.Update(Session.VisitorIndex, Session.WishActive, Time.deltaTime);
        if (focused) roulette.Tick(Time.unscaledDeltaTime);
        if (!PlayPaused) blackjack.Tick(Time.unscaledDeltaTime);
        if (focused) duckRace.Tick(Time.unscaledDeltaTime);
        if (focused) dice?.Tick(Time.unscaledDeltaTime);
        if (poker != null) {
            poker.PartnerSeat = pokerPartnerSeat;
            poker.EscortSeat = pokerEscortSeat;
            if (focused) poker.Tick(Time.deltaTime);
            poker.CoverWithReward(RewardVisible);
        }
        rewards.Update(RewardVisible, Session, claimedUpgrade, activeTable);
        if (Session.Run.HasOffer || claimedUpgrade.HasValue)
        {
            hover = null;
            if (claimedUpgrade.HasValue && Input.GetKeyDown(KeyCode.Escape)) ReturnAfterReward();
            return;
        }
        if (IsConnecting)
        {
            elapsed = Time.realtimeSinceStartup - connectionStarted;
            float ratio = Mathf.Clamp01(elapsed / ConnectionTime);
            SetLens(nextZone, Mathf.SmoothStep(0f, 1f, ratio));
            if (ratio >= 1f) FinishConnection();
            return;
        }

        SetLens(Zone, 1f); // Also refit immediately on window resize.
        HandleFloorInput(Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetKeyDown(KeyCode.Escape));
    }

    internal void HandleFloorInput(Vector2 pointer, bool primaryDown, bool escapeDown)
    {
        if (escapeDown)
        {
            if (Panel == DiceTerminal.PanelId) dice.ToggleMenu();
            else Back();
            return;
        }
        if (primaryDown && Panel == SlotPanelId && !PlayPaused) console.HandleSlotSkillPress(Session, pointer);
        bool onMap = focused && Panel.Length == 0 && feed.pixelRect.Contains(pointer)
            && !console.HandlePointer(Zone, pointer, primaryDown, Session.SlotMachine);
        hover = onMap ? FindTarget(feed.ScreenToWorldPoint(pointer)) : null;
        leftLight = LightLevel(leftLight, "room.restroom");
        rightLight = LightLevel(rightLight, "room.office");
        if (hover && primaryDown) Connect(hover);
    }

    void FixedUpdate()
    {
        if (focused && Panel == PinballTable.PanelId) pinball.FixedTick(Time.fixedDeltaTime);
    }

    Sprite GuestSprite(string id) => nodes.TryGetValue(id, out var node) &&
        node.TryGetComponent<SpriteRenderer>(out var renderer) ? renderer.sprite : null;

    float LightLevel(float previous, string id)
    {
        return Mathf.MoveTowards(previous, hover && hover.anchorId == id ? 1f : 0f, Time.unscaledDeltaTime * 7f);
    }

    public CasinoAnchor FindTarget(Vector2 worldPoint)
    {
        if (Zone == Lobby)
        {
            foreach (var table in tables)
                if (table.HitRect.Contains(worldPoint)) return table;
            if (nodes["room.restroom"].HitRect.Contains(worldPoint)) return nodes["room.restroom"];
            if (nodes["room.office"].HitRect.Contains(worldPoint)) return nodes["room.office"];
            return null;
        }
        var device = nodes[Zone == "restroom" ? "device.mirror" : "device.computer"];
        return device.HitRect.Contains(worldPoint) ? device : null;
    }

    public void Connect(CasinoAnchor target)
    {
        if (!target || Session.Run.HasOffer || claimedUpgrade.HasValue || IsConnecting || Panel.Length != 0 || FindTarget(target.transform.position) != target) return;
        string id = target.anchorId;
        string zone = id.StartsWith("room.") ? id.Substring(5) : Zone;
        BeginConnection(zone, target);
    }

    void BeginConnection(string zone, CasinoAnchor target)
    {
        nextZone = zone;
        destination = target;
        hover = null;
        elapsed = 0f;
        connectionStarted = Time.realtimeSinceStartup;
        startCenter = feed.transform.position;
        startSize = feed.orthographicSize;
    }

    void FinishConnection()
    {
        Zone = nextZone;
        string id = destination ? destination.anchorId : "";
        nextZone = null;
        var target = destination;
        destination = null;
        if (id == SlotMachineGame.AnchorId)
        {
            activeTable = target;
            Panel = SlotPanelId;
        }
        else if (id.StartsWith("table."))
        {
            activeTable = target;
            Session.EnterTable(id);
            if (id == RouletteGame.AnchorId)
            {
                roulette.Open(Session);
                Panel = "roulette";
            }
            else if (id == BlackjackGame.AnchorId)
            {
                blackjack.Open(Session);
                Panel = BlackjackTable.PanelId;
            }
            else if (id == DuckRaceGame.AnchorId)
            {
                duckRace.Open(Session);
                Panel = DuckRaceTable.PanelId;
            }
            else if (id == PinballGame.AnchorId)
            {
                pinball.Open(Session);
                Panel = PinballTable.PanelId;
            }
            else if (id == DiceTerminal.AnchorId)
            {
                dice.Open();
                Panel = DiceTerminal.PanelId;
            }
            else if (!activeTable.RequestGame())
            {
                Panel = "table";
                if (id == "table.poker" || id == "table.vip") poker?.Open(target);
            }
        }
        else if (id == "device.mirror") Panel = "mirror";
        else if (id == "device.computer") Panel = "manager";
    }

    public void Back()
    {
        if (claimedUpgrade.HasValue)
        {
            ReturnAfterReward();
            return;
        }
        if (IsConnecting || Session.Run.HasOffer) return;
        if (Panel == "roulette")
        {
            LeaveRoulette(authorizeFee: false);
            return;
        }
        if (Panel == BlackjackTable.PanelId && !blackjack.CanLeave) return;
        if (Panel == DuckRaceTable.PanelId && !duckRace.CanLeave) return;
        if (Panel == PinballTable.PanelId && !pinball.CanLeave) return;
        if (Session.Run.active && poker != null && poker.HasInspection) return;
        hover = null;
        if (Panel.Length != 0) DisconnectPanel();
        else if (Zone != Lobby) BeginConnection(Lobby, null);
    }

    void DisconnectPanel()
    {
        if (Panel == "roulette") roulette.Close();
        if (Panel == BlackjackTable.PanelId) blackjack.Close();
        if (Panel == DuckRaceTable.PanelId) duckRace.Close();
        if (Panel == PinballTable.PanelId) pinball.Close();
        if (Panel == DiceTerminal.PanelId) dice.Close();
        poker?.Close();
        Panel = "";
        activeTable = null;
    }

    void SetLens(string zone, float progress)
    {
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        float top = 58f * scale / Mathf.Max(1, Screen.height);
        float bottom = 48f * scale / Mathf.Max(1, Screen.height);
        feed.rect = new Rect(0f, bottom, 1f, 1f - top - bottom);
        var frame = zone == Lobby ? new Rect(0f, -18f, 40f, 18f) : nodes["room." + zone].HitRect;
        float margin = zone == Lobby ? 0.15f : 0.38f;
        float aspect = feed.pixelWidth / (float)Mathf.Max(1, feed.pixelHeight);
        float size = Mathf.Max(frame.height * 0.5f + margin, (frame.width * 0.5f + margin) / aspect);
        Vector2 center = Vector2.Lerp(startCenter, frame.center, progress);
        feed.transform.position = new Vector3(center.x, center.y, -10f);
        feed.orthographicSize = Mathf.Lerp(startSize, size, progress);
    }

    void OnGUI()
    {
        if (Session == null || RewardVisible || (poker != null && poker.IsOpen)) return;
        if (Panel == DiceTerminal.PanelId)
        {
            dice.Draw();
            return;
        }
        var left = nodes["room.restroom"];
        var right = nodes["room.office"];
        string room = Zone == Lobby ? nextZone : Zone;
        if (!string.IsNullOrEmpty(room) && room != Lobby)
        {
            float t = Mathf.Clamp01(elapsed / ConnectionTime);
            float outside = !IsConnecting ? 1f : (Zone == Lobby ? t : nextZone == Lobby ? 1f - t : 1f);
            overlay.DrawOutside(feed, nodes["room." + room].HitRect, outside);
        }
        if (Zone == Lobby || nextZone == Lobby)
        {
            float transition = Mathf.Clamp01(elapsed / ConnectionTime);
            float leftFocus = nextZone == "restroom" ? transition : leftLight;
            float rightFocus = nextZone == "office" ? transition : rightLight;
            if (nextZone == Lobby && Zone == "restroom") leftFocus = 1f - transition;
            if (nextZone == Lobby && Zone == "office") rightFocus = 1f - transition;
            overlay.DrawRoomShade(feed, left, leftFocus);
            overlay.DrawRoomShade(feed, right, rightFocus);
        }
        if (Event.current.type == EventType.Repaint)
        {
            visitor.DrawCoins(feed);
            if (Zone != Lobby && Panel.Length == 0 && !IsConnecting)
            {
                var device = nodes[Zone == "restroom" ? "device.mirror" : "device.computer"];
                overlay.DrawBeacon(feed, device);
            }
            if (!IsConnecting && hover && Panel.Length == 0) overlay.DrawSelection(feed, hover);
        }
        console.Draw(Session, Panel, activeTable, Zone, PlayPaused, Back, OpenPokerPractice,
            DrawLiveRoulette, DrawBlackjack, DrawDuckRace, DrawPinball);
        if (IsConnecting && Event.current.type == EventType.Repaint)
            overlay.DrawConnection(feed, destination, elapsed / ConnectionTime);
    }

    void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        if (paused) Session?.Save();
    }

    void ClaimUpgrade(UpgradeId id)
    {
        if (RewardVisible && Session.ChooseUpgrade(id)) claimedUpgrade = id;
    }

    void ReturnAfterReward()
    {
        if (!claimedUpgrade.HasValue) return;
        claimedUpgrade = null;
        DisconnectPanel();
    }

    void ContinueAfterReward()
    {
        if (!claimedUpgrade.HasValue || !activeTable) return;
        claimedUpgrade = null;
        if (Panel == "roulette") roulette.ContinueAfterReward();
        else if (Panel == BlackjackTable.PanelId) blackjack.ContinueAfterReward();
        else if (Panel == DuckRaceTable.PanelId) duckRace.ContinueAfterReward();
        else if (Panel == PinballTable.PanelId) pinball.ContinueAfterReward();
        else if (poker != null && poker.IsOpen) poker.Prepare();
    }

    void WithdrawAfterReward()
    {
        if (claimedUpgrade.HasValue && Session.WithdrawRun()) ReturnAfterReward();
    }

    void DrawLiveRoulette(Rect area) => roulette.Draw(area, () => LeaveRoulette(authorizeFee: true));
    void DrawBlackjack(Rect area) => blackjack.Draw(area, Back);
    void DrawDuckRace(Rect area) => duckRace.Draw(area, Back);
    void DrawPinball(Rect area) => pinball.Draw(area, Back);

    void LeaveRoulette(bool authorizeFee)
    {
        if (Panel != "roulette" || Session.Run.HasOffer || !roulette.TryLeave(authorizeFee)) return;
        DisconnectPanel();
    }

    internal void OpenPokerPractice()
    {
        const string practiceScene = "Assets/PokerTable/PokerTablePreview.scene";
        if (Session.Run.HasOffer || claimedUpgrade.HasValue || IsConnecting || Zone != Lobby || Panel.Length != 0) return;
        SceneManager.LoadScene(practiceScene);
    }
    void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
        if (!hasFocus)
        {
            roulette.CancelSpinPress();
            dice?.CancelDrag();
            Session?.Save();
        }
    }
    void OnDestroy()
    {
        Session?.Save();
        dice?.Close();
        roulette.Dispose();
        pinball.Close();
    }
}
