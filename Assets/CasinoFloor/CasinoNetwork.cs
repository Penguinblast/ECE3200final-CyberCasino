using UnityEngine;
using System.Collections.Generic;
using CyberCasino.Poker;
using UnityEngine.SceneManagement;

public sealed class CasinoNetwork : MonoBehaviour
{
    const float ConnectionTime = 0.5f;
    const string Lobby = "lobby";
    readonly Dictionary<string, CasinoAnchor> nodes = new Dictionary<string, CasinoAnchor>();
    readonly List<CasinoAnchor> tables = new List<CasinoAnchor>();
    readonly CasinoConsole console = new CasinoConsole();
    readonly RouletteTable roulette = new RouletteTable();
    readonly CasinoFeedOverlay overlay = new CasinoFeedOverlay();
    [SerializeField] PokerTableView pokerViewPrefab;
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
    UpgradeId? claimedUpgrade;
    bool RewardVisible => claimedUpgrade.HasValue || (Session.Run.HasOffer &&
        (poker == null || !poker.IsShowingPayout) && !roulette.IsShowingResult &&
        (dice == null || !dice.IsShowingResult) && !console.IsShowingTableResult);

    public string Zone { get; private set; } = Lobby;
    public string Panel { get; private set; } = "";
    public bool IsConnecting => nextZone != null;
    public string FocusedTarget => hover ? hover.anchorId : "";
    public CasinoSession Session { get; private set; }

    void Awake()
    {
        feed = Camera.main;
        Session = new CasinoSession();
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
            if(pokerViewPrefab)dice.SetSounds(pokerViewPrefab.WagerSound,pokerViewPrefab.PayoutSound);
        }
        roulette.SetSceneAssets(pokerViewPrefab?pokerViewPrefab.FeltSprite:null,new[]{GuestSprite("npc.guest1"),GuestSprite("npc.guest2")},pokerViewPrefab?pokerViewPrefab.WagerSound:null,pokerViewPrefab?pokerViewPrefab.PayoutSound:null);
        rewards = new CasinoRewardView(transform, ClaimUpgrade, () => Session.RerollUpgrades(),
            ReturnAfterReward, ContinueAfterReward, WithdrawAfterReward);
        SetLens(Lobby, 1f);
        if (Session.RouletteSpinsCompleted > 0 &&
            nodes.TryGetValue(RouletteGame.AnchorId, out var wheel)) BeginConnection(Lobby, wheel);
    }

    void Update()
    {
        if(poker!=null&&poker.IsPaused){if(Input.GetKeyDown(KeyCode.Escape))poker.ToggleSettings();return;}
        if (focused && (dice == null || !dice.IsPaused) && !roulette.IsPaused)
            Session.Tick(Time.deltaTime, choosingDestination: claimedUpgrade.HasValue);
        visitor.Update(Session.VisitorIndex, Session.WishActive, Time.deltaTime);
        if (focused) roulette.Tick(Time.unscaledDeltaTime);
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
        if (Input.GetKeyDown(KeyCode.Escape)&&poker!=null&&poker.IsOpen){poker.ToggleSettings();return;}
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Panel == DiceTerminal.PanelId) dice.ToggleMenu();
            else if(Panel=="roulette")roulette.ToggleMenu();
            else Back();
            return;
        }
        Vector2 pointer = Input.mousePosition;
        bool onMap = focused && Panel.Length == 0 && feed.pixelRect.Contains(pointer)
            && !console.OwnsPointer(Panel);
        hover = onMap ? FindTarget(feed.ScreenToWorldPoint(pointer)) : null;
        leftLight = LightLevel(leftLight, "room.restroom");
        rightLight = LightLevel(rightLight, "room.office");
        if (hover && Input.GetMouseButtonDown(0)) Connect(hover);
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
        if (id.StartsWith("table."))
        {
            activeTable = target;
            Session.EnterTable(id);
            if (id == RouletteGame.AnchorId)
            {
                roulette.Open(Session);
                Panel = "roulette";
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
        if (Session.Run.active && poker != null && poker.HasInspection) return;
        hover = null;
        if (Panel.Length != 0) DisconnectPanel();
        else if (Zone != Lobby) BeginConnection(Lobby, null);
    }

    void DisconnectPanel()
    {
        if (Panel == "roulette") roulette.Close();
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
        console.Draw(Session, Panel, activeTable, Zone, Back, OpenPokerPractice, DrawLiveRoulette);
        if (IsConnecting && Event.current.type == EventType.Repaint)
            overlay.DrawConnection(feed, destination, elapsed / ConnectionTime);
    }

    void OnApplicationPause(bool paused) { if (paused) Session?.Save(); }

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
        else if(Panel==DiceTerminal.PanelId)dice.ContinueAfterReward();
        else if (poker != null && poker.IsOpen) poker.Prepare();
    }

    void WithdrawAfterReward()
    {
        if (claimedUpgrade.HasValue && Session.WithdrawRun()) ReturnAfterReward();
    }

    void DrawLiveRoulette(Rect area) => roulette.Draw(area, () => LeaveRoulette(authorizeFee: true));

    void LeaveRoulette(bool authorizeFee)
    {
        if (Panel != "roulette" || Session.Run.HasOffer || !roulette.TryLeave(authorizeFee)) return;
        DisconnectPanel();
    }

    internal void OpenPokerPractice()
    {
        const string practiceScene = "Assets/PokerTable/PokerTablePreview.unity";
        if (Session.Run.HasOffer || claimedUpgrade.HasValue || IsConnecting || Zone != Lobby || Panel.Length != 0) return;
        Session.Save();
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
    void OnApplicationQuit() { Session?.Save(); }
    void OnDestroy()
    {
        dice?.Close();
        roulette.Dispose();
    }
}
