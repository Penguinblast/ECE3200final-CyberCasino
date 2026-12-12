using System;
using UnityEngine;
using System.Collections.Generic;
using CyberCasino.Poker;
using UnityEngine.SceneManagement;

public sealed class CasinoNetwork : MonoBehaviour
{
    const float ConnectionTime = 0.5f;
    const string Lobby = "lobby";
    internal const string MarketZone = "market";
    internal const string MarketPanel = "merchant";
    const string MarketDoor = "room.market";
    const string MarketStreet = "region.market";
    const string MarketTrader = "device.merchant";
    const string Johnny = "npc.johnny";
    internal const string JohnnyPanel = "johnny";
    const string MarketExit = "exit.market";
    static readonly Rect LobbyFrame = Rect.MinMaxRect(-2f, -22.5f, 42f, 3.4f);
    internal const string SlotPanelId = "slots";
    readonly Dictionary<string, CasinoAnchor> nodes = new Dictionary<string, CasinoAnchor>();
    readonly List<CasinoAnchor> tables = new List<CasinoAnchor>();
    readonly CasinoPauseMenu pauseMenu = new CasinoPauseMenu();
    readonly CasinoConsole console = new CasinoConsole();
    readonly RouletteTable roulette = new RouletteTable();
    readonly BlackjackTable blackjack = new BlackjackTable();
    readonly DuckRaceTable duckRace = new DuckRaceTable();
    readonly PinballTable pinball = new PinballTable();
    readonly NeonShuttleTable neonShuttle = new NeonShuttleTable();
    readonly CasinoFeedOverlay overlay = new CasinoFeedOverlay();
    [SerializeField] PokerTableView pokerViewPrefab;
    [SerializeField] SlotMachineSkillSettings slotSkills = new SlotMachineSkillSettings();
    [Header("Poker guest mission markers (-1 = none, seats 0 / 1 / 2)")]
    [Range(-1, 2)] public int pokerPartnerSeat = 0;
    [Range(-1, 2)] public int pokerEscortSeat = -1;
    PokerTerminal poker;
    DiceTerminal dice;
    CasinoRewardView rewards;
    Canvas tableBackdrop;
    Camera feed;
    CasinoAnchor hover, destination, activeTable;
    string nextZone;
    float elapsed, connectionStarted, leftLight, rightLight, streetLight;
    Vector2 startCenter;
    float startSize;
    MirrorVisitor visitor;
    CasinoCrowd crowd;
    bool focused = true;
    bool applicationPaused;
    bool AtGameTable => Panel.Length > 0 && activeTable && activeTable.anchorId.StartsWith("table.", StringComparison.Ordinal);
    bool PlayPaused => pauseMenu.IsOpen || !focused || applicationPaused || (dice != null && dice.IsPaused) || roulette.IsPaused || (poker!=null&&poker.IsPaused);
    UpgradeId? claimedUpgrade;
    bool RewardVisible => claimedUpgrade.HasValue || (Session.Run.HasOffer &&
        (poker == null || !poker.IsShowingPayout) && !roulette.IsShowingResult && !blackjack.IsShowingResult &&
        (dice == null || !dice.IsShowingResult) && !duckRace.IsShowingResult && !pinball.IsShowingResult && !neonShuttle.IsShowingResult &&
        !console.IsShowingTableResult);

    public string Zone { get; private set; } = Lobby;
    public string Panel { get; private set; } = "";
    public bool IsConnecting => nextZone != null;
    public string FocusedTarget => hover ? hover.anchorId : "";
    public CasinoSession Session { get; private set; }
    internal CasinoAnchor ActiveWishAnchor => Session?.WishActive == true &&
        nodes.TryGetValue(Session.WishTable, out var target) ? target : null;

    void Awake()
    {
        feed = Camera.main;
        soundtrack = new CasinoSoundtrack(gameObject);
        CasinoAudioSettings.Attach(soundtrack);
        Session = new CasinoSession(slotSkills);
        foreach (var node in FindObjectsOfType<CasinoAnchor>())
        {
            nodes.Add(node.anchorId, node);
            if (node.anchorId.StartsWith("table.")) tables.Add(node);
        }
        crowd = new CasinoCrowd(transform, nodes, Session);
        visitor = new MirrorVisitor(nodes["device.mirror"].transform.position);
        if (pokerViewPrefab)
            poker = new PokerTerminal(pokerViewPrefab, transform, Session, Back);
        if (nodes.TryGetValue(DiceTerminal.AnchorId, out var diceTable))
        {
            diceTable.displayName = "Three-Dice Table";
            dice = new DiceTerminal(Session, Back, pokerViewPrefab ? pokerViewPrefab.FeltSprite : null,
                new[] { CasinoCharacterArt.Guest(3), CasinoCharacterArt.Guest(13), CasinoCharacterArt.Guest(8) });
            if(pokerViewPrefab)dice.SetSounds(pokerViewPrefab.WagerSound,pokerViewPrefab.PayoutSound);
        }
        roulette.SetSceneAssets(pokerViewPrefab ? pokerViewPrefab.FeltSprite : null,
            new[] { CasinoCharacterArt.Guest(3), CasinoCharacterArt.Guest(13) },
            pokerViewPrefab ? pokerViewPrefab.WagerSound : null, pokerViewPrefab ? pokerViewPrefab.PayoutSound : null);
        console.RulesRequested = OpenTableRules;
        if (poker != null)
        {
            poker.RulesRequested += OpenTableRules;
            poker.SettingsRequested = OpenCurrentSettings;
        }
        if (dice != null)
        {
            dice.RulesRequested += OpenTableRules;
            dice.SettingsRequested = OpenCurrentSettings;
        }
        rewards = new CasinoRewardView(transform, ClaimUpgrade, () => Session.RerollUpgrades(),
            ReturnAfterReward, ContinueAfterReward, WithdrawAfterReward);
        tableBackdrop = new GameObject("Table backdrop canvas", typeof(Canvas)).GetComponent<Canvas>();
        tableBackdrop.transform.SetParent(transform, false);
        tableBackdrop.renderMode = RenderMode.ScreenSpaceOverlay;
        tableBackdrop.sortingOrder = -1;
        tableBackdrop.enabled = false;
        PixelCasinoSkin.AddTableBackdrop(tableBackdrop.transform);
        SetLens(Lobby, 1f);
        if (Session.EndingPending) { console.BeginEnding(true); return; }
        if (Session.RouletteSpinsCompleted > 0 &&
            nodes.TryGetValue(RouletteGame.AnchorId, out var wheel)) BeginConnection(Lobby, wheel);
    }

    SlotCabinetAudio slotAudio;
    readonly SlotBusinessDisplay slotDisplay = new SlotBusinessDisplay();
    bool ViewingSlots => Panel == SlotPanelId && !PlayPaused && !Session.Run.HasOffer &&
        !claimedUpgrade.HasValue && !console.InEnding && !IsConnecting && (poker == null || !poker.IsOpen);

#if UNITY_EDITOR
    [ContextMenu("测试下一次试机出现777")]
    void ForceSlot777()
    {
        if (Application.isPlaying && ViewingSlots) console.SlotLights.ForceNext = true;
    }

    [ContextMenu("仅预览777庆祝动画")]
    void PreviewSlot777()
    {
        if (Application.isPlaying && ViewingSlots) console.SlotLights.PreviewSecret();
    }
#endif

    void ResetSlotPresentation()
    {
        slotDisplay.Clear();
        console.SlotFeedback.Reset();
        console.SlotCircuits.Sync(SlotMachineSkill.None);
        console.SlotPrinter.Close();
        slotAudio?.Stop();
        console.SlotLights.Reset();
    }

    void OnDisable() => ResetSlotPresentation();

    void Update()
    {
        if (ViewingSlots)
        {
            var slots = Session.SlotMachine;
            if (!console.SlotPrinter.Open)
            {
                console.SlotPrinter.Sync(slots);
                console.SlotCircuits.Sync(slots.ActiveSkill);
            }
            if (Input.GetKey(KeyCode.X) && Input.GetKey(KeyCode.Y) &&
                (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Y)))
                console.SlotLights.PullLever(Session, forceSevens: true);
            console.SlotLights.Tick(Time.unscaledDeltaTime, !slots.IsInspecting);
            slotAudio?.Tick(Time.unscaledDeltaTime);
        }
        else if (console.SlotPrinter.Open || console.SlotLights.Active || slotDisplay.Pending.HasValue)
            ResetSlotPresentation();

        if (console.InEnding)
        {
            if (console.EndingDone)
            {
                CasinoStartupMenu.ShowCompletedSlots = true;
                SceneManager.LoadScene(CasinoStartupMenu.MenuScene);
            }
            else if (focused && !applicationPaused)
                console.TickEnding(Time.unscaledDeltaTime, Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space));
            return;
        }
        duckRace.SetAudioPaused(PlayPaused);
        if (Input.GetKeyDown(KeyCode.F1) && HandleRulesKey()) return;
        if (pauseMenu.IsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) ResumeOrGoBack();
            return;
        }
        if (!IsConnecting && focused && Input.GetKeyDown(KeyCode.Escape))
        {
            HandleFloorInput(Input.mousePosition, false, true);
            return;
        }
        if (!PlayPaused && Input.GetKey(KeyCode.Z) && Input.GetKey(KeyCode.B) && Input.GetKey(KeyCode.J)
            && (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.J)))
            Session.AddCheatCredits();

        if (Panel == JohnnyPanel)
        {
            if (!PlayPaused) console.TickJohnny(Session, Time.unscaledDeltaTime, Input.GetKeyDown(KeyCode.Space));
            SetLens(Zone, 1f);
            HandleFloorInput(Input.mousePosition, Input.GetMouseButtonDown(0), false);
            return;
        }
        if (!PlayPaused)
        {
            Session.Tick(Time.deltaTime, choosingDestination: claimedUpgrade.HasValue);
            if (ViewingSlots)
            {
                var slots = Session.SlotMachine;
                console.SlotFeedback.Tick(Time.unscaledDeltaTime, slots.ActiveSkill);
                console.SlotCircuits.Tick(Time.unscaledDeltaTime, new SlotPanelFeedback.Snapshot(Session));
                if (console.SlotPrinter.Tick(slots, Time.unscaledDeltaTime)) slotAudio?.Print();
                bool accepting = !slots.IsInspecting && slots.TargetTraffic > 0 && slots.CurrentTraffic > 0 && Time.deltaTime > 0;
                slotDisplay.Update(console.SlotLights, Session.HighestSlotMultiplierThisTick, accepting);
            }
            crowd.Tick(Time.deltaTime, Panel == "mirror");
        }
        visitor.Update(crowd.visits.AtMirror, Session.WishActive, PlayPaused ? 0f : Time.deltaTime);
        if (focused) roulette.Tick(Time.unscaledDeltaTime);
        if (!PlayPaused)
        {
            blackjack.Tick(Time.unscaledDeltaTime);
            pinball.TickTechnique(Time.unscaledDeltaTime);
        }
        if (Panel == NeonShuttleTable.PanelId && !PlayPaused && !RewardVisible) neonShuttle.Tick(Time.unscaledDeltaTime);
        if (focused) duckRace.Tick(Time.unscaledDeltaTime);
        if (focused && !applicationPaused) dice?.Tick(Time.unscaledDeltaTime);
        if (poker != null) {
            poker.PartnerSeat = pokerPartnerSeat;
            poker.EscortSeat = pokerEscortSeat;
            if (focused && !applicationPaused) poker.Tick(Time.deltaTime);
            poker.CoverWithReward(RewardVisible);
        }
        UpdateTableOverlays();
        if (Session.Run.HasOffer || claimedUpgrade.HasValue)
        {
            hover = null;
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
        HandleFloorInput(Input.mousePosition, Input.GetMouseButtonDown(0), false);
    }

    internal void HandleFloorInput(Vector2 pointer, bool primaryDown, bool escapeDown)
    {
        if (escapeDown)
        {
            if (crowd.Dismiss()) return;
            if (pauseMenu.IsOpen) ResumeOrGoBack();
            else if (Panel == DiceTerminal.PanelId && dice.IsPaused)
            {
                if (!dice.CloseShop()) dice.ToggleMenu();
            }
            else if (!IsConnecting) OpenPauseMenu();
            return;
        }
        if (pauseMenu.IsOpen) return;
        var guiPoint = new Vector2(pointer.x, Screen.height - pointer.y);
        if (TryGetRoomExit(out var exit, out _) &&
            (exit.Contains(guiPoint) || LobbyReturnArea().Contains(guiPoint) && !PanelCovers(guiPoint)))
        {
            hover = null;
            if (primaryDown)
            {
                if (Panel.Length != 0) DisconnectPanel();
                BeginConnection(Lobby, null);
            }
            return;
        }
        if (primaryDown && Panel == SlotPanelId && !PlayPaused) console.HandleSlotSkillPress(Session, pointer);
        bool onMap = focused && Panel.Length == 0 && feed.pixelRect.Contains(pointer)
            && !console.HandlePointer(Zone, pointer, primaryDown, Session.SlotMachine);
        hover = onMap ? FindTarget(feed.ScreenToWorldPoint(pointer)) : null;
        if (crowd.Point(onMap && Zone == Lobby && !IsConnecting, feed.ScreenToWorldPoint(pointer), primaryDown))
            hover = null;
        leftLight = LightLevel(leftLight, "room.restroom");
        rightLight = LightLevel(rightLight, "room.office");
        streetLight = LightLevel(streetLight, MarketDoor);
        if (hover && primaryDown) Connect(hover);
    }

    void OpenCurrentSettings()
    {
        if (!IsConnecting && !pauseMenu.IsOpen) OpenPauseMenu();
    }

    internal bool CanOpenDiceTools => Panel == DiceTerminal.PanelId;
    internal void OpenDiceTools()
    {
        if (!CanOpenDiceTools) return;
        pauseMenu.Close();
        ResumeTable();
        dice.ToggleMenu();
    }

    void OpenPauseMenu()
    {
        if (Panel == SlotPanelId) ResetSlotPresentation();
        hover = null;
        roulette.CancelSpinPress();
        dice?.CancelDrag();
        poker?.SetPausedByMenu(true);
        if (poker != null && poker.IsOpen) poker.CoverWithReward(true);
        pauseMenu.Open(RewardVisible ? "reward" : activeTable ? activeTable.anchorId :
            Panel.Length > 0 ? Panel : Zone);
        UpdateTableOverlays();
    }

    internal void OpenTableRules()
    {
        if (!activeTable || pauseMenu.IsOpen || RewardVisible) return;
        string table = activeTable.anchorId;
        OpenPauseMenu();
        pauseMenu.OpenRules(table, () => Session.AcknowledgeRules(table));
    }

    internal bool HandleRulesKey()
    {
        if (pauseMenu.IsOpen)
        {
            if (!pauseMenu.ShowingRules) return false;
            ResumeOrGoBack();
        }
        else
        {
            if (!focused || IsConnecting || !activeTable || RewardVisible) return false;
            OpenTableRules();
        }
        return true;
    }

    void ResumeOrGoBack()
    {
        pauseMenu.Back();
        if (!pauseMenu.IsOpen) ResumeTable();
    }

    void ResumeTable()
    {
        poker?.SetPausedByMenu(false);
        poker?.CoverWithReward(RewardVisible);
        UpdateTableOverlays();
    }

    void UpdateTableOverlays()
    {
        bool reward = !pauseMenu.IsOpen && RewardVisible;
        neonShuttle.SetAudioPaused(PlayPaused || reward);
        rewards.Update(reward, Session, claimedUpgrade, activeTable);
    }

    internal bool CanMenuExit(bool save)
    {
        if (IsConnecting || LockedReason().Length != 0) return false;
        if (save) return true;
        if (Session.Run.HasOffer) return false;
        if (Panel == "roulette" && Session.Credits < Session.RouletteExitFee) return false;
        return claimedUpgrade.HasValue || Panel.Length != 0 || Zone != Lobby;
    }

    static string Local(string english, string chinese) => CasinoLanguage.Chinese ? chinese : english;

    string LockedReason()
    {
        if (Session.Run.HasOffer || claimedUpgrade.HasValue) return "";
        if ((poker?.HasInspection ?? false) || roulette.HasInspection || blackjack.HasInspection ||
            duckRace.HasInspection || pinball.HasInspection || neonShuttle.HasInspection)
            return Local("Resolve the inspection before leaving or saving to title.", "请先处理核查，再离场或返回主菜单。");
        if ((poker?.HasLiveHand ?? false) || (Panel == BlackjackTable.PanelId && !blackjack.CanLeave) ||
            (AtBaccarat && console.BaccaratLocked))
            return Local("Finish dealing and settle this hand before leaving.", "请先完成发牌并结算本局，再离桌。");
        if (Panel == "roulette" && roulette.IsSpinning)
            return Local("Wait for the ball to land before leaving.", "请等待小球落定后离桌。");
        if ((Panel == DuckRaceTable.PanelId && !duckRace.CanLeave) || (Panel == PinballTable.PanelId && !pinball.CanLeave) ||
            (Panel == NeonShuttleTable.PanelId && !neonShuttle.CanLeave))
            return Local("Wait for the result and settlement before leaving.", "请等待比赛结束并结算后离场。");
        return "";
    }

    bool AtBaccarat => activeTable && activeTable.anchorId == CasinoTutorial.Table;
    internal string ExitNote(bool save)
    {
        if (!string.IsNullOrEmpty(Session.SaveWarning)) return CasinoLanguage.T(Session.SaveWarning);
        string locked = LockedReason();
        if (locked.Length > 0) return locked;
        if (Session.Run.HasOffer)
            return Local("Choose an upgrade to leave. Saving keeps these choices for your next visit.", "离场前需要选择强化。保存返回主菜单会保留待选强化。");
        if (Panel == "roulette" && Session.RouletteExitFee > 0)
        {
            if (save) return Local("Your finished spins are saved. Resume this series when you return.", "已完成的转数会保存，读档后继续本轮。");
            int fee = Session.RouletteExitFee;
            return Local($"Leaving ends this series and costs {fee} cr. Balance {Session.Credits} cr. Saving keeps the series.",
                $"提前离桌结束本轮，费用 {fee}，当前资金 {Session.Credits}。保存返回可保留转数。");
        }
        if (Panel == DiceTerminal.PanelId)
            return Local("Your dice and current round are saved. Return to this table to continue.", "当前骰局和装备会保存，回到此桌可继续。");
        if (activeTable && !claimedUpgrade.HasValue)
            return Local("Settled rewards are kept. Any uncommitted setup resets when you reconnect.", "已结算的奖励会保留。尚未锁定的准备操作将在重连后重置。");
        if (Zone == Lobby && Panel.Length == 0 && !claimedUpgrade.HasValue && !save)
            return Local("You are in the lobby. Save and return to title to end this session.", "你已在大厅。保存并返回主菜单可结束本次游玩。");
        return Local("Progress and accepted tasks are kept.", "当前进度和已接任务会保留。");
    }

    internal void MenuExit(bool save)
    {
        if (!CanMenuExit(save)) return;
        if (save)
        {
            if (Panel == DiceTerminal.PanelId) dice.CheckpointForMenu();
            Session.Save();
            if (Session.SaveWarning.Length != 0) { pauseMenu.Back(); return; }
            pauseMenu.Close();
            SceneManager.LoadScene(CasinoStartupMenu.MenuScene);
            return;
        }
        pauseMenu.Close();
        ResumeTable();
        if (claimedUpgrade.HasValue) { ReturnAfterReward(); return; }
        if (Panel == "roulette") { LeaveRoulette(authorizeFee: true); return; }
        if (Panel.Length > 0) DisconnectPanel();
        if (Zone != Lobby) BeginConnection(Lobby, null);
    }

    CasinoSoundtrack soundtrack;

    void LateUpdate()
    {
        tableBackdrop.enabled = AtGameTable && !console.InEnding && !RewardVisible && (poker == null || !poker.IsOpen);
        if (soundtrack == null) return;
        bool danger = false;
        if (activeTable && !RewardVisible && !PlayPaused)
        {
            switch (Panel)
            {
                case "roulette": danger = roulette.HighAlert; break;
                case BlackjackTable.PanelId: danger = blackjack.HighAlert; break;
                case DuckRaceTable.PanelId: danger = duckRace.HighAlert; break;
                case PinballTable.PanelId: danger = pinball.HighAlert; break;
                case NeonShuttleTable.PanelId: danger = neonShuttle.HighAlert; break;
                case DiceTerminal.PanelId: danger = dice != null && dice.HighAlert; break;
                default: danger = poker != null && poker.IsOpen && (poker.HighAlert || poker.HasInspection); break;
            }
        }
        soundtrack.Mix(Zone, activeTable != null, danger);
    }

    void FixedUpdate()
    {
        if (!PlayPaused && Panel == PinballTable.PanelId) pinball.FixedTick(Time.fixedDeltaTime);
    }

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
            if (nodes[MarketDoor].HitRect.Contains(worldPoint)) return nodes[MarketDoor];
            return null;
        }
        if (Zone == MarketZone && nodes[MarketExit].HitRect.Contains(worldPoint)) return nodes[MarketExit];
        if (Zone == MarketZone && nodes[Johnny].HitRect.Contains(worldPoint)) return nodes[Johnny];
        var device = ZoneDevice(Zone);
        return device.HitRect.Contains(worldPoint) ? device : null;
    }

    CasinoAnchor ZoneDevice(string zone)
    {
        if (zone == MarketZone) return nodes[MarketTrader];
        return nodes[zone == "restroom" ? "device.mirror" : "device.computer"];
    }

    public void Connect(CasinoAnchor target)
    {
        if (!target || pauseMenu.IsOpen || Session.Run.HasOffer || claimedUpgrade.HasValue || IsConnecting || Panel.Length != 0 || FindTarget(target.transform.position) != target) return;
        string id = target.anchorId;
        string zone = id == MarketExit ? Lobby : id.StartsWith("room.") ? id.Substring(5) : Zone;
        BeginConnection(zone, target);
    }

    void BeginConnection(string zone, CasinoAnchor target)
    {
        console.CollapseSlotQuickControls();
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
        if (id == CasinoTutorial.Table) console.ResetBaccarat();
        if (id.StartsWith("table.")) Session.SeatPatron(id, crowd.visits.AtTable(id));
        if (id == SlotMachineGame.AnchorId)
        {
            if (slotAudio == null) slotAudio = new SlotCabinetAudio(gameObject, console.SlotLights, console.SlotCircuits);
            console.SlotCircuits.Sync(Session.SlotMachine.ActiveSkill);
            console.SlotPrinter.Sync(Session.SlotMachine);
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
                pinball.Open(Session, target.GetComponent<SpriteRenderer>()?.sprite);
                Panel = PinballTable.PanelId;
            }
            else if (id == NeonShuttleGame.AnchorId)
            {
                neonShuttle.Open(Session);
                Panel = NeonShuttleTable.PanelId;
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
        else if (id == MarketTrader) Panel = MarketPanel;
        else if (id == Johnny)
        {
            Panel = JohnnyPanel;
            console.BeginJohnny(Session);
            CasinoAudioSettings.BeginConversation();
        }
        if (id.StartsWith("table.") && activeTable && Panel.Length > 0 && Session.NeedsRules(id))
            OpenTableRules();
        if (Session.TutorialStage == CasinoSession.TutorialContacts && (Panel == "manager" || Panel == "mirror"))
            Session.SetTutorialStage(0);
    }

    public void Back()
    {
        if (claimedUpgrade.HasValue)
        {
            ReturnAfterReward();
            return;
        }
        if (IsConnecting || Session.Run.HasOffer) return;
        if (LockedReason().Length > 0) { OpenPauseMenu(); return; }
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
        if (Panel == SlotPanelId) ResetSlotPresentation();
        if (Panel == JohnnyPanel) CasinoAudioSettings.EndConversation();
        if (AtBaccarat) console.ResetBaccarat();
        if (Panel == "roulette") roulette.Close();
        if (Panel == BlackjackTable.PanelId) blackjack.Close();
        if (Panel == DuckRaceTable.PanelId) duckRace.Close();
        if (Panel == PinballTable.PanelId) pinball.Close();
        if (Panel == NeonShuttleTable.PanelId) neonShuttle.Close();
        if (Panel == DiceTerminal.PanelId) dice.Close();
        poker?.Close();
        Panel = "";
        activeTable = null;
        Session.SeatPatron(null, -1);
    }

    void SetLens(string zone, float progress)
    {
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        float top = 58f * scale / Mathf.Max(1, Screen.height);
        float bottom = 48f * scale / Mathf.Max(1, Screen.height);
        feed.rect = new Rect(0f, bottom, 1f, 1f - top - bottom);
        var frame = zone == Lobby ? LobbyFrame : ZoneArea(zone).HitRect;
        float margin = zone == Lobby ? 0.15f : 0.38f;
        float aspect = feed.pixelWidth / (float)Mathf.Max(1, feed.pixelHeight);
        float size = Mathf.Max(frame.height * 0.5f + margin, (frame.width * 0.5f + margin) / aspect);
        // Reserve at least a quarter of the view for the adjoining casino floor.
        Vector2 target = frame.center;
        if (zone == MarketZone)
        {
            size = Mathf.Max(size, (frame.height + margin) / 1.5f);
            target.y = frame.yMax + margin - size;
        }
        else if (zone == "office" || zone == "restroom")
        {
            size = Mathf.Max(size, (frame.width + margin) / (1.5f * aspect));
            target.x = zone == "office" ? frame.xMax + margin - size * aspect
                : frame.xMin - margin + size * aspect;
        }
        Vector2 center = Vector2.Lerp(startCenter, target, progress);
        feed.transform.position = new Vector3(center.x, center.y, -10f);
        feed.orthographicSize = Mathf.Lerp(startSize, size, progress);
    }

    CasinoAnchor ZoneArea(string zone) => nodes[zone == MarketZone ? MarketStreet : "room." + zone];

    bool PanelCovers(Vector2 point)
    {
        if (Panel.Length == 0) return false;
        if (Panel == JohnnyPanel) return true;
        float scale = CasinoConsole.ViewportScale(Screen.width, Screen.height);
        return CasinoConsole.PanelArea(Screen.width / scale, Screen.height / scale).Contains(point / scale);
    }

    Rect LobbyReturnArea()
    {
        Rect view = feed.pixelRect;
        var area = Rect.MinMaxRect(view.xMin, Screen.height - view.yMax, view.xMax, Screen.height - view.yMin);
        Rect room = ZoneArea(Zone).HitRect;
        if (Zone == MarketZone) area.yMin = Screen.height - feed.WorldToScreenPoint(room.min).y;
        else if (Zone == "office") area.xMax = feed.WorldToScreenPoint(room.min).x;
        else area.xMin = feed.WorldToScreenPoint(room.max).x;
        return area;
    }

    bool TryGetRoomExit(out Rect bounds, out string arrow)
    {
        bounds = default;
        arrow = null;
        if (Zone == Lobby || IsConnecting || PlayPaused || Session.Run.HasOffer || claimedUpgrade.HasValue) return false;

        float scale = CasinoConsole.ViewportScale(Screen.width, Screen.height);
        Rect viewport = feed.pixelRect;
        float inset = 20 * scale, size = 50 * scale;
        float centerY = Screen.height - viewport.center.y;
        switch (Zone)
        {
            case "office":
                bounds = new Rect(viewport.xMin + inset, centerY - size / 2, size, size);
                arrow = "←";
                break;
            case "restroom":
                bounds = new Rect(viewport.xMax - inset - size, centerY - size / 2, size, size);
                arrow = "→";
                break;
            case MarketZone:
                float doorX = feed.WorldToScreenPoint(nodes[MarketExit].transform.position).x;
                float x = Mathf.Clamp(doorX - size / 2, viewport.xMin + inset, viewport.xMax - inset - size);
                bounds = new Rect(x, Screen.height - viewport.yMin - inset - size, size, size);
                arrow = "↓";
                break;
        }
        return arrow != null;
    }

    float TransitionLight(string zone, float idle, float progress)
    {
        if (nextZone == zone) return Mathf.Lerp(idle, 1f, progress);
        if (Zone == zone && nextZone == Lobby) return Mathf.Lerp(1f, idle, progress);
        return idle;
    }

    void OnGUI()
    {
        if (console.InEnding) { console.DrawEnding(Session); return; }
        bool paused = pauseMenu.IsOpen;
        if (paused)
        {
            pauseMenu.Draw(this);
            if (!pauseMenu.IsOpen) ResumeTable();
            return;
        }
        DrawFloor();
        if (Zone == Lobby && Panel.Length == 0 && !IsConnecting && !RewardVisible)
            crowd.DrawProfile(feed, Session);
        else crowd.Dismiss();
        if (Session != null && !IsConnecting && (RewardVisible || Panel.Length == 0 || AtBaccarat))
            CasinoTutorial.Draw(Session, Zone, Panel, activeTable ? activeTable.anchorId : null,
                AtBaccarat ? console.BaccaratHint : "", claimedUpgrade.HasValue);
    }

    void DrawFloor()
    {
        if (Session == null || RewardVisible || (poker != null && poker.IsOpen)) return;
        if (Panel == DiceTerminal.PanelId)
        {
            dice.Draw();
            return;
        }
        if (!AtGameTable) DrawFloorOverlays();
        console.Draw(Session, Panel, activeTable, Zone, PlayPaused, Back, OpenPokerPractice, OpenCurrentSettings,
            DrawLiveRoulette, DrawBlackjack, DrawDuckRace, DrawPinball, DrawNeonShuttle);
        if (Event.current.type == EventType.Repaint && TryGetRoomExit(out var exit, out var arrow))
            overlay.DrawRoomExit(exit, arrow, LobbyReturnArea().Contains(Event.current.mousePosition) && !PanelCovers(Event.current.mousePosition));
        if (IsConnecting && Event.current.type == EventType.Repaint)
            overlay.DrawConnection(feed, destination, elapsed / ConnectionTime);
    }

    void DrawFloorOverlays()
    {
        float transition = Mathf.Clamp01(elapsed / ConnectionTime);
        string room = Zone == Lobby ? nextZone : Zone;
        if (!string.IsNullOrEmpty(room) && room != Lobby)
        {
            float outside = !IsConnecting ? 1f : (Zone == Lobby ? transition : nextZone == Lobby ? 1f - transition : 1f);
            overlay.DrawOutside(feed, ZoneArea(room).HitRect, outside);
            if (TryGetRoomExit(out _, out _))
            {
                Rect hall = LobbyReturnArea();
                bool overHall = hall.Contains(Event.current.mousePosition) && !PanelCovers(Event.current.mousePosition);
                overlay.DrawLobbyReturn(hall, overHall);
            }
        }
        if (Zone == Lobby || nextZone == Lobby)
        {
            overlay.DrawRoomShade(feed, ZoneArea("restroom"), TransitionLight("restroom", leftLight, transition));
            overlay.DrawRoomShade(feed, ZoneArea("office"), TransitionLight("office", rightLight, transition));
            overlay.DrawRoomShade(feed, ZoneArea(MarketZone), TransitionLight(MarketZone, streetLight, transition));
        }
        if (Event.current.type == EventType.Repaint)
        {
            visitor.DrawCoins(feed);
            if (Zone == Lobby && Panel.Length == 0 && !IsConnecting && ActiveWishAnchor is CasinoAnchor wishTarget)
            {
                string caption = wishTarget.anchorId == NeonShuttleGame.AnchorId && wishTarget != hover
                    ? CasinoLanguage.T(Session.WishTableName) + " · " + CasinoLanguage.T(Session.WishAction) : null;
                overlay.DrawBeacon(feed, wishTarget, caption);
                var actor = crowd.visits.TrackedActor;
                if (actor) overlay.DrawPatron(feed, actor, Session.TrackedLabel);
            }
            if (Panel.Length == 0 && !IsConnecting)
            {
                var target = CasinoTutorial.Target(Session.TutorialStage, Zone);
                if (target != null) overlay.DrawSelection(feed, nodes[target]);
                else if (Session.TutorialStage == CasinoSession.TutorialContacts && Zone == Lobby)
                {
                    overlay.DrawBeacon(feed, nodes["room.office"]);
                    overlay.DrawBeacon(feed, nodes["room.restroom"]);
                }
                else overlay.DrawBeacon(feed, Zone == Lobby ? nodes[MarketDoor] : ZoneDevice(Zone));
                if (Zone == MarketZone) overlay.DrawBeacon(feed, nodes[Johnny]);
            }
            if (!IsConnecting && hover && Panel.Length == 0) overlay.DrawSelection(feed, hover);
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && Panel == SlotPanelId) ResetSlotPresentation();
        applicationPaused = paused;
        duckRace.SetAudioPaused(PlayPaused);
        neonShuttle.SetAudioPaused(PlayPaused);
        if (paused)
        {
            Session?.Save();
            CasinoAudioSettings.Save();
        }
    }

    void ClaimUpgrade(UpgradeId id)
    {
        if (!RewardVisible || !Session.ChooseUpgrade(id)) return;
        claimedUpgrade = id;
        if (Session.TutorialStage == CasinoSession.TutorialTable && Session.Run.rewardTable == CasinoTutorial.Table)
            Session.SetTutorialStage(CasinoSession.TutorialContacts);
    }

    void ReturnAfterReward()
    {
        if (!claimedUpgrade.HasValue) return;
        claimedUpgrade = null;
        DisconnectPanel();
        UpdateTableOverlays();
    }

    void ContinueAfterReward()
    {
        if (!claimedUpgrade.HasValue || !activeTable) return;
        claimedUpgrade = null;
        if (AtBaccarat) console.ResetBaccarat();
        else if (Panel == "roulette") roulette.ContinueAfterReward();
        else if (Panel == DiceTerminal.PanelId) dice.ContinueAfterReward();
        else if (Panel == BlackjackTable.PanelId) blackjack.ContinueAfterReward();
        else if (Panel == DuckRaceTable.PanelId) duckRace.ContinueAfterReward();
        else if (Panel == PinballTable.PanelId) pinball.ContinueAfterReward();
        else if (Panel == NeonShuttleTable.PanelId) neonShuttle.ContinueAfterReward();
        else if (poker != null && poker.IsOpen) poker.Prepare();
        UpdateTableOverlays();
    }

    void WithdrawAfterReward()
    {
        if (claimedUpgrade.HasValue && Session.WithdrawRun()) ReturnAfterReward();
    }

    void DrawLiveRoulette(Rect area) => roulette.Draw(area, () => LeaveRoulette(authorizeFee: true));
    void DrawBlackjack(Rect area) => blackjack.Draw(area, Back);
    void DrawDuckRace(Rect area) => duckRace.Draw(area, Back);
    void DrawPinball(Rect area) => pinball.Draw(area, Back);
    void DrawNeonShuttle(Rect area) => neonShuttle.Draw(area, Back);

    void LeaveRoulette(bool authorizeFee)
    {
        if (Panel != "roulette" || Session.Run.HasOffer || !roulette.TryLeave(authorizeFee)) return;
        DisconnectPanel();
    }

    internal void OpenPokerPractice()
    {
        const string practiceScene = "Assets/PokerTable/PokerTablePreview.unity";
        if (Session.Run.HasOffer || claimedUpgrade.HasValue || IsConnecting || Zone != Lobby || Panel.Length != 0) return;
        SceneManager.LoadScene(practiceScene);
    }
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && Panel == SlotPanelId) ResetSlotPresentation();
        focused = hasFocus;
        duckRace.SetAudioPaused(PlayPaused);
        neonShuttle.SetAudioPaused(PlayPaused);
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
        CasinoAudioSettings.Save();
        dice?.Close();
        duckRace.Close();
        roulette.Dispose();
        pinball.Close();
        neonShuttle.Close();
    }
}
