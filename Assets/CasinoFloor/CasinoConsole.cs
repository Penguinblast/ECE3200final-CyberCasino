using System;
using System.Collections.Generic;
using UnityEngine;
using static CasinoLanguage;
using SlotControl = SlotPanelFeedback.Control;
using SlotField = SlotPanelFeedback.Field;

// The floor controller owns navigation. The console handles its pointer targets before the map.
public sealed partial class CasinoConsole
{
    static readonly Color Ink = PixelCasinoSkin.Ink;
    static readonly Color Slate = PixelCasinoSkin.Slate;
    static readonly Color Rule = PixelCasinoSkin.Rule;
    static readonly Color Paper = PixelCasinoSkin.Paper;
    static readonly Color Mist = PixelCasinoSkin.Muted;
    static readonly Color Jade = PixelCasinoSkin.Mint;
    static readonly Color Gold = PixelCasinoSkin.Gold;
    static readonly Color Rose = PixelCasinoSkin.Alert;
    const float Header = 58f;
    const float Footer = 48f;
    static readonly Rect SlotEdgeDecrease = new Rect(142, 10, 26, 24);
    static readonly Rect SlotEdgeIncrease = new Rect(214, 10, 26, 24);
    static readonly string[] ModeLabels = { "HOUSE EDGE", "GUEST WIN", "SIGNATURE" };
    static readonly Color[] ModeColors = { Gold, Jade, Rose };
    static readonly Vector2Int[] DiePips =
    {
        new Vector2Int(0, 0), new Vector2Int(2, 2), new Vector2Int(0, 2),
        new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(2, 1)
    };
    static readonly string[][] PokerRanks = { new[] { "2", "5", "7", "9", "J" }, new[] { "4", "4", "8", "J", "K" }, new[] { "10", "J", "Q", "K", "A" } };
    static readonly string[][] BaccaratRanks = { new[] { "3", "2", "5", "3" }, new[] { "3", "4", "4", "2" }, new[] { "4", "5", "3", "4" } };
    readonly Dictionary<string, int> lastModes = new Dictionary<string, int>();
    readonly Dictionary<string, string> receipts = new Dictionary<string, string>();
    internal Action RulesRequested;
    GUIStyle lettering;
    GUIStyle hitArea;
    float tableResultVisibleUntil;
    bool slotQuickExpanded;
    internal readonly SlotCabinetLights SlotLights = new SlotCabinetLights();
    internal readonly SlotPanelFeedback SlotFeedback = new SlotPanelFeedback();
    internal readonly SlotPanelCircuits SlotCircuits;
    public CasinoConsole() => SlotCircuits = new SlotPanelCircuits(SlotFeedback, SlotLights);
    internal readonly SlotReceiptPrinter SlotPrinter = new SlotReceiptPrinter();
    readonly Dictionary<(int, bool, bool), string> receiptLines = new Dictionary<(int, bool, bool), string>();
    const string ProfitInk = "#185334", LossInk = "#862C28";
    SlotCabinetAnimation SlotAnimation => SlotLights.Animation;

    internal bool IsShowingTableResult => Time.unscaledTime < tableResultVisibleUntil;

    static float Scale => ViewportScale(Screen.width, Screen.height);

    internal static float ViewportScale(int width, int height) => Mathf.Min(width / 1280f, height / 720f);

    internal static Rect LiveTableArea(float width, float height) =>
        new Rect((width - 1000f) / 2f, Header + 20f, 1000f, height - Header - Footer - 40f);

    internal static Rect BlackjackArea(float width, float height)
    {
        float tableWidth = Mathf.Min(1224f, width - 48f);
        float availableHeight = height - Header - Footer;
        float tableHeight = Mathf.Min(650f, availableHeight - 16f);
        return new Rect((width - tableWidth) * .5f, Header + (availableHeight - tableHeight) * .5f, tableWidth, tableHeight);
    }

    internal static Rect SlotQuickToggleArea(float width) => new Rect(width - 169f, Header + 9f, 154f, 32f);

    internal static Rect SlotQuickArea(float width)
    {
        Rect toggle = SlotQuickToggleArea(width);
        return new Rect(toggle.xMax - 252f, toggle.yMax + 4f, 252f, 115f);
    }

    internal void CollapseSlotQuickControls() => slotQuickExpanded = false;

    static Rect SlotPanelArea(float width, float height) =>
        new Rect((width - 1000) / 2, (height - 574) / 2 + 6, 1000, 574);

    internal static Rect SlotSkillButton(float panelHeight, SlotMachineSkill skill) =>
        new Rect(522, panelHeight - (skill == SlotMachineSkill.PayoutSkim ? 194 : 117), 383, 34);

    static Rect RearEdgeMinus => new Rect(528, 161, 34, 31);
    static Rect RearEdgePlus => new Rect(642, 161, 34, 31);

    static Vector2 ConsolePoint(Vector2 screenPointer, float scale) =>
        new Vector2(screenPointer.x, Screen.height - screenPointer.y) / scale;

    internal static string RunStatus(CasinoRun run) =>
        F("Operation {0}/{1}  |  Strikes {2}/{3}", run.successes, CasinoRun.WithdrawalGoal, run.strikes, CasinoRun.StrikeLimit);

    internal bool HandlePointer(string zone, Vector2 screenPointer, bool primaryDown, SlotMachineGame slots)
    {
        float scale = Scale;
        var point = ConsolePoint(screenPointer, scale);
        float height = Screen.height / scale;
        if (point.y <= Header || point.y >= height - Footer) return true;

        if (zone != "lobby") return false;
        float width = Screen.width / scale;
        if (SlotQuickToggleArea(width).Contains(point))
        {
            if (primaryDown) slotQuickExpanded = !slotQuickExpanded;
            return true;
        }

        Rect quick = SlotQuickArea(width);
        if (!slotQuickExpanded || !quick.Contains(point)) return false;
        if (primaryDown)
        {
            Vector2 local = point - quick.position;
            if (SlotEdgeDecrease.Contains(local)) slots.TrySetHouseEdge(slots.HouseEdgePercent - 1);
            else if (SlotEdgeIncrease.Contains(local)) slots.TrySetHouseEdge(slots.HouseEdgePercent + 1);
        }
        return true;
    }

    internal void HandleSlotSkillPress(CasinoSession session, Vector2 screenPointer)
    {
        float scale = Scale;
        var panel = SlotPanelArea(Screen.width / scale, Screen.height / scale);
        var point = ConsolePoint(screenPointer, scale) - panel.position;
        if (SlotCabinetAnimation.HandleArea.Contains(point))
        {
            SlotLights.PullLever(session);
            return;
        }
        if (RearEdgeMinus.Contains(point) || RearEdgePlus.Contains(point))
        {
            if (TryAdjustSlotEdge(session, RearEdgePlus.Contains(point) ? 1 : -1) &&
                SlotFeedback.AllowSwitchSound(Time.unscaledTime))
                CasinoSfx.Play(CasinoCue.Switch, SlotPanelFeedback.SwitchGain);
            return;
        }
        SlotMachineSkill skill;
        if (SlotSkillButton(panel.height, SlotMachineSkill.PayoutSkim).Contains(point)) skill = SlotMachineSkill.PayoutSkim;
        else if (SlotSkillButton(panel.height, SlotMachineSkill.PlantGuests).Contains(point)) skill = SlotMachineSkill.PlantGuests;
        else return;
        TryBuySlotSkill(session, skill);
    }

    internal bool TryAdjustSlotEdge(CasinoSession session, int step)
    {
        var before = new SlotPanelFeedback.Snapshot(session);
        if (!session.SlotMachine.TrySetHouseEdge(before.Base + step)) return false;
        SlotFeedback.EdgeChanged(before, new SlotPanelFeedback.Snapshot(session));
        return true;
    }

    internal bool TryBuySlotSkill(CasinoSession session, SlotMachineSkill skill)
    {
        var before = new SlotPanelFeedback.Snapshot(session);
        if (!session.TryActivateSlotSkill(skill)) return false;
        SlotFeedback.Confirm(skill, before, new SlotPanelFeedback.Snapshot(session));
        return true;
    }

    public void Draw(CasinoSession session, string panel, CasinoAnchor table, string zone, bool playPaused, Action back, Action openPractice, Action openSettings,
        Action<Rect> drawRoulette, Action<Rect> drawBlackjack, Action<Rect> drawDuckRace, Action<Rect> drawPinball, Action<Rect> drawNeonShuttle)
    {
        float scale = Scale;
        if (session == null || scale <= 0) return;
        EnsureStyles();
        Matrix4x4 previous = GUI.matrix;
        Color savedColor = GUI.color;
        GUI.color = Color.white;
        GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1));
        try
        {
            float width = Screen.width / scale, height = Screen.height / scale;
            bool modal = !string.IsNullOrEmpty(panel);
            var viewport = new Rect(0, 0, width, height);
            if (modal && !(table && table.anchorId.StartsWith("table.", StringComparison.Ordinal)))
                Fill(viewport, new Color(0.065f, 0.045f, 0.06f, 0.69f));
            DrawHeader(session, zone, width, modal, table, openPractice, openSettings);
            DrawFooter(session, width, height);
            var tableArea = LiveTableArea(width, height);
            if (panel == "roulette") drawRoulette(tableArea);
            else if (panel == BlackjackTable.PanelId) drawBlackjack(BlackjackArea(width, height));
            else if (panel == DuckRaceTable.PanelId) drawDuckRace(tableArea);
            else if (panel == PinballTable.PanelId) drawPinball(tableArea);
            else if (panel == NeonShuttleTable.PanelId) drawNeonShuttle(tableArea);
            else if (panel == CasinoNetwork.SlotPanelId)
            {
                var cabinet = SlotPanelArea(width, height);
                DrawSlotDetails(session, cabinet, playPaused, back);
                if (SlotLights.Celebrating && Event.current.type == EventType.Repaint)
                    DrawSecret(cabinet.position, width);
            }
            else if (panel == CasinoNetwork.JohnnyPanel) DrawJohnny(session, width, height, back);
            else if (modal) DrawPanel(session, panel, table, zone, back, width, height);
            else if (zone == "lobby") DrawSlotQuickControls(session.SlotMachine, width);
        }
        finally
        {
            GUI.color = savedColor;
            GUI.matrix = previous;
        }
    }

    void EnsureStyles()
    {
        if (lettering != null) return;
        lettering = new GUIStyle(GUI.skin.label) { font = UiFont, padding = new RectOffset(), richText = false };
        hitArea = new GUIStyle(GUIStyle.none);
    }

    void DrawHeader(CasinoSession session, string zone, float width, bool modal, bool atTable, Action openPractice, Action openSettings)
    {
        Fill(new Rect(0, 0, width, Header), Ink);
        Fill(new Rect(0, Header - 2, width, 2), Rule);
        // Three offset bars form the same stepped silhouette as the lobby marquee.
        for (int i = 0; i < 3; i++)
        {
            Fill(new Rect(23 + i * 6, 32 - i * 7, 8, 7), Jade);
            Fill(new Rect(48 - i * 6, 32 - i * 7, 8, 7), Jade);
        }
        Text(new Rect(70, 7, 145, 23), "ARASAKA", 20, Paper, true);
        Text(new Rect(71, 32, 150, 16), "REMOTE ACCESS", 11, Jade, true);
        Fill(new Rect(222, 13, 1, 32), Rule);
        Text(new Rect(244, 9, 225, 40), ZoneName(zone), 19, Paper);
        if (!modal && zone == "lobby" && Button(new Rect(478, 10, 148, 36), "Poker practice", Jade))
            openPractice();
        if (modal && atTable && Button(new Rect(478, 10, 148, 36), Chinese ? "规则  F1" : "Rules  F1", Jade)) RulesRequested?.Invoke();
        if (CasinoGear.Button(new Rect(width - 82, 6, 40, 40))) openSettings();
        if (session.Run.active)
            Text(new Rect(478, 44, 300, 14), RunStatus(session.Run), 11, Jade);
        else if (zone == "lobby" && !modal)
            Text(new Rect(478, 44, 300, 14), session.Run.strikes >= CasinoRun.StrikeLimit
                ? "Run ended. Choose a table to restart." : "Choose a table to begin.", 11, Jade);
        Text(new Rect(width - 529, 11, 110, 36), F("HOUSE  {0}", Signed(session.HouseProfit)), 15, Mist, false, TextAnchor.MiddleRight);
        float bounce = SlotLights.Celebrating && SlotLights.Awarded ? SlotSecret.Bounce(SlotLights.SecretAge) : 0;
        Text(new Rect(width - 407, 11 - bounce * 3, 150, 36), F("CREDITS  {0}", session.Credits), 17 + Mathf.RoundToInt(2 * bounce),
            Color.Lerp(SlotFeedback.Tint(SlotField.Credits, Gold), SlotSecret.Cream, bounce), true, TextAnchor.MiddleRight);
        Text(new Rect(width - 248, 11, 153, 36), F("ACCESS LV  {0}", session.Level), 16, Jade, true, TextAnchor.MiddleRight);
    }

    void DrawFooter(CasinoSession session, float width, float height)
    {
        float y = height - Footer;
        Fill(new Rect(0, y, width, Footer), Ink);
        Fill(new Rect(0, y, width, 2), Rule);
        float half = width * 0.5f;
        PixelCasinoSkin.DrawIcon(new Rect(18, y + 14, 18, 18), 0);
        Text(new Rect(43, y + 5, 65, 37), "MIRROR", 12, Jade, true);
        string wish = session.WishActive ? T(session.VisitorName) + "  /  " + T(session.WishTableName) + "  /  " + T(session.WishAction) : "No wish in progress";
        Text(new Rect(110, y + 5, half - 124, 37), wish, 15, Paper);
        Fill(new Rect(half, y + 10, 1, 28), Rule);
        PixelCasinoSkin.DrawIcon(new Rect(half + 16, y + 14, 18, 18), 1);
        Text(new Rect(half + 41, y + 5, 75, 37), "CONTRACT", 12, Gold, true);
        string contract = session.MissionActive ? T(session.MissionTitle) + "   " + session.MissionProgress + "/" + session.MissionGoal + "   " + Clock(session.MissionSeconds) : "No active contract";
        Text(new Rect(half + 117, y + 5, half - 140, 37), contract, 15, Paper);
        if (!string.IsNullOrEmpty(session.SaveWarning))
            Text(new Rect(18, y - 34, width - 36, 30), session.SaveWarning, 15, Rose, true);
    }

    void DrawSlotQuickControls(SlotMachineGame game, float width)
    {
        Rect toggle = SlotQuickToggleArea(width);
        DrawButton(toggle, "Slot machine", Jade);
        // Draw the arrow in pixels so it works with either language's font.
        for (int row = 0; row < 4; row++)
        {
            int arrowWidth = 7 - row * 2;
            float y = toggle.center.y - 2 + (slotQuickExpanded ? 3 - row : row);
            Fill(new Rect(toggle.xMax - 15 - arrowWidth / 2, y, arrowWidth, 1), Jade);
        }
        if (!slotQuickExpanded) return;

        Rect bounds = SlotQuickArea(width);
        Fill(bounds, Ink);
        Border(bounds, Rule);
        PixelCasinoSkin.StatusLamp(new Rect(bounds.x + 4, bounds.y + 6, 8, 8), Jade);
        GUI.BeginGroup(bounds);
        try
        {
            int edge = game.HouseEdgePercent;
            string edgeLabel = edge == game.EffectiveHouseEdgePercent ? "Base house edge" :
                F("Base · effective {0}%", game.EffectiveHouseEdgePercent);
            Text(new Rect(14, 10, 124, 24), edgeLabel, 12, Mist);
            DrawButton(SlotEdgeDecrease, "−", Jade, enabled: edge > SlotMachineGame.MinHouseEdgePercent);
            DrawButton(SlotEdgeIncrease, "+", Jade, enabled: edge < SlotMachineGame.MaxHouseEdgePercent);
            Text(new Rect(168, 10, 46, 24), edge + "%", 16, Jade, true, TextAnchor.MiddleCenter);
            Fill(new Rect(14, 42, 226, 1), Rule);
            Text(new Rect(14, 43, 135, 35), "Guest traffic", 12, Mist);
            Text(new Rect(149, 43, 91, 35), game.CurrentTraffic.ToString("0%"), 16, Paper, true, TextAnchor.MiddleRight);
            Fill(new Rect(14, 78, 226, 1), Rule);
            Text(new Rect(14, 79, 135, 35), "Last 30 s net", 12, Mist);
            Text(new Rect(149, 79, 91, 35), F("{0} chips", Signed(game.RecentNetChips)), 16,
                game.RecentNetChips < 0 ? Rose : Jade, true, TextAnchor.MiddleRight);
        }
        finally { GUI.EndGroup(); }
    }

    void DrawSlotDetails(CasinoSession session, Rect bounds, bool paused, Action back)
    {
        SlotMachineGame game = session.SlotMachine;
        GUI.BeginGroup(bounds);
        try
        {
            Text(new Rect(28, 12, 440, 46), "Slot machine", 31, Paper, true);
            if (SlotButton(SlotControl.Back, new Rect(785, 16, 190, 38), "Return to lobby")) { back(); return; }

            float rearY = bounds.height - 510;
            bool hover = !paused && !SlotLights.Celebrating && SlotAnimation.CanPreview &&
                SlotCabinetAnimation.HandleArea.Contains(Event.current.mousePosition);
            SlotAnimation.Draw(hover);
            SlotLights.Draw();
            if (hover)
            {
                Fill(new Rect(269, 142, 156, 56), Gold);
                Fill(new Rect(271, 144, 152, 52), Ink);
                Text(new Rect(271, 145, 152, 25), Chinese ? "试运行" : "Test spin", 16, Gold, true, TextAnchor.MiddleCenter);
                Text(new Rect(271, 169, 152, 24), Chinese ? "不计入营业流水" : "No turnover recorded", 13, Paper, false, TextAnchor.MiddleCenter);
            }
            var rear = SlotPanelCircuits.Panel(rearY);
            if (PixelCasinoSkin.DrawPaletteArt(rear, "SlotCabinetRear", ScaleMode.StretchToFill))
                SlotCircuits.Draw(rear);

            var serviceHeader = new Rect(521, rearY + 28, 384, 30);
            string status = game.IsInspecting
                ? F(paused ? "Inspection paused · {0:0.0} s" : "Inspection · {0:0.0} s", game.InspectionSecondsRemaining)
                : paused ? "Machine paused" : game.TargetTraffic == 0 ? "No guests"
                : game.CurrentTraffic == 0 ? "Waiting for guests" : "Machine operating";
            Text(serviceHeader, status, 18, paused || game.IsInspecting ? Rose : Jade, true);

            Text(new Rect(523, 130, 170, 28), "Base house edge", 15, Mist);
            SlotButton(SlotControl.Minus, RearEdgeMinus, "−", !paused && game.HouseEdgePercent > SlotMachineGame.MinHouseEdgePercent);
            SlotButton(SlotControl.Plus, RearEdgePlus, "+", !paused && game.HouseEdgePercent < SlotMachineGame.MaxHouseEdgePercent);
            float jump = Mathf.Round(SlotFeedback.BaseOffset * Scale) / Scale;
            Text(new Rect(563, 160 + jump, 79, 33), game.HouseEdgePercent + "%", 21,
                SlotFeedback.Tint(SlotField.Base, Gold), true, TextAnchor.MiddleCenter);
            Text(new Rect(705, 119, 210, 24), T("Effective house edge") + "  " + game.EffectiveHouseEdgePercent + "%", 14,
                SlotFeedback.Tint(SlotField.Effective, Paper));
            Text(new Rect(705, 146, 210, 24), T("Return rate") + "  " + game.ExpectedReturnRate.ToString("0%"), 14,
                SlotFeedback.Tint(SlotField.Return, Paper));
            Text(new Rect(705, 173, 210, 24), T("Guest traffic") + "  " +
                SlotFeedback.Display(SlotField.Traffic, game.CurrentTraffic).ToString("0%"), 14, SlotFeedback.Tint(SlotField.Traffic, Paper));
            Text(new Rect(705, 197, 210, 24), T("Expected net") + "  " +
                F("{0:0.00} chips/s", SlotFeedback.Display(SlotField.Net, game.ExpectedNetChipsPerSecond)), 13,
                SlotFeedback.Tint(SlotField.Net, Jade));

            DrawSlotSkill(session, bounds.height, paused, SlotMachineSkill.PayoutSkim, "Payout skim", "Effective edge +4 pts");
            DrawSlotSkill(session, bounds.height, paused, SlotMachineSkill.PlantGuests, "Plant guests", "Target traffic ×1.25");
            Text(new Rect(522, bounds.height - 71, 383, 24), F("Exposure {0}/{1}", game.Exposure, SlotMachineGame.ExposureLimit),
                14, SlotFeedback.Tint(SlotField.Exposure, game.IsInspecting ? Rose : Gold), true);

            string cycle = (Chinese ? "营业周期 " : "Operating cycle ") + session.SlotCycleProgress + "/" + CasinoSession.SlotCycleLength;
            if (session.SlotCycleProgress >= CasinoSession.SlotCycleLength)
            {
                if (!paused && SlotButton(SlotControl.Cycle, new Rect(29, 358, 415, 33),
                    cycle + (Chinese ? "  结算并选强化" : "  Settle & upgrade"))) session.TryClaimSlotCycle();
            }
            else
            {
                SlotFeedback.Button(SlotControl.Cycle) = default;
                Text(new Rect(29, 358, 412, 32), cycle + "  ·  " + T("House net") + " " + Signed(session.SlotCycleNet), 15, Jade, true);
            }

            var receipt = new Rect(29, 400, 407, 147);
            Fill(receipt, PixelCasinoSkin.Ticket);
            for (int i = 0; i < 50; i++)
                Fill(new Rect(receipt.x + i * 8, receipt.yMax - 3, 4, 3), Ink);
            Text(new Rect(43, 405, 375, 25), T("Recent payouts") + "  " + Signed(game.RecentNetChips),
                15, PixelCasinoSkin.TicketInk, true);
            if (game.RecentPayoutCount == 0)
                Text(new Rect(43, 434, 375, 25), "Awaiting first spin", 14, PixelCasinoSkin.TicketInk);
            else DrawReceiptRows(game);
        }
        finally { GUI.EndGroup(); }
    }

    void DrawReceiptRows(SlotMachineGame game)
    {
        const int height = SlotReceiptPrinter.RowHeight;
        int count = SlotPrinter.Open ? SlotPrinter.RowCount : game.RecentPayoutCount;
        float scale = Scale;
        float offset = Mathf.Round(SlotPrinter.Offset * scale) / scale;
        bool richText = lettering.richText;
        GUI.BeginGroup(new Rect(43, 430, 375, height * SlotMachineGame.RecentPayoutLimit));
        try
        {
            for (int i = 0; i < count; i++)
            {
                var spin = SlotPrinter.Open ? SlotPrinter.Row(i) : game.GetRecentPayout(i);
                bool accent = SlotPrinter.Open && SlotPrinter.Highlighted(i);
                var key = (spin.PayoutMultiplier, Chinese, accent);
                if (!receiptLines.TryGetValue(key, out string line))
                {
                    string net = Signed(spin.HouseNetChips);
                    if (accent)
                        net = "<color=" + (spin.HouseNetChips > 0 ? ProfitInk : LossInk) + ">" + net + "</color>";
                    line = spin.PayoutMultiplier + "×   ·   " + T("Payout") + " " + spin.PayoutChips +
                        "   ·   " + T("House net") + " " + net;
                    receiptLines[key] = line;
                }
                lettering.richText = accent;
                Text(new Rect(0, offset + i * height, 375, height), line, 14, Ink, true);
            }
        }
        finally
        {
            lettering.richText = richText;
            GUI.EndGroup();
        }
    }

    // Edge and skill controls commit in Update on pointer down. Only Back and
    // Cycle use IMGUI's original release/cancel handling and unchanged hit rect.
    bool SlotButton(SlotControl id, Rect rect, string label, bool enabled = true)
    {
        bool primary = id == SlotControl.Cycle;
        bool ordinary = id == SlotControl.Back;
        bool onRelease = ordinary || primary;
        bool toggle = id == SlotControl.Minus || id == SlotControl.Plus;
        ref var motion = ref SlotFeedback.Button(id);
        var e = Event.current;
        bool inside = rect.Contains(e.mousePosition);
        if (onRelease && enabled && inside && e.type == EventType.MouseDown && e.button == 0)
            motion.Press();
        if (e.type == EventType.Repaint)
            motion.Step(Time.unscaledDeltaTime, enabled, inside, Input.GetMouseButton(0));

        float hover = motion.Hover, press = motion.Depth;
        int depth = ordinary ? SlotButtonFeedback.LightDepth :
            toggle ? SlotButtonFeedback.SwitchDepth : SlotButtonFeedback.HeavyDepth;
        float offset = Mathf.Round(depth * press * Scale) / Scale;
        Color face = primary ? Jade : Slate;
        Color text = primary ? Ink : enabled ? Paper : Mist;
        Color rim = Color.Lerp(primary ? Jade : Rule, toggle ? Gold : ordinary ? Mist : Jade, hover);
        if (!enabled)
        {
            face = Color.Lerp(face, Ink, .45f);
            rim = Color.Lerp(Rule, Ink, .5f);
            text = Color.Lerp(Mist, Color.gray, .35f);
        }
        float gain = enabled ? Mathf.Lerp(1, SlotButtonFeedback.HoverGain, hover) : SlotButtonFeedback.DisabledGain;
        face *= Mathf.Lerp(gain, SlotButtonFeedback.DownGain, press);
        face.a = 1;
        Fill(rect, face);
        rim = Color.Lerp(rim, Ink, press * SlotButtonFeedback.RimInset);
        if (motion.Confirmation > 0)
            rim = Color.Lerp(rim, Gold, Mathf.Clamp01(motion.Confirmation / SlotButtonFeedback.ConfirmFade));
        Border(rect, rim);
        if (offset > 0)
            Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, offset), Ink);
        else if (hover > 0)
            Fill(new Rect(rect.x + 1, rect.yMax - 2, rect.width - 2, 1), Color.Lerp(face, Ink, hover * SlotButtonFeedback.BottomShadow));
        Rect content = rect;
        content.y += offset;
        Text(content, label, primary ? 18 : 16, Color.Lerp(text, primary ? Slate : Color.white, hover * SlotButtonFeedback.TextLift),
            true, TextAnchor.MiddleCenter);

        if (!onRelease || !enabled || !GUI.Button(rect, GUIContent.none, hitArea)) return false;
        CasinoSfx.Play(CasinoCue.ChipTap, SlotPanelFeedback.ClickGain);
        return true;
    }

    void DrawSlotSkill(CasinoSession session, float height, bool paused, SlotMachineSkill skill, string name, string effect)
    {
        var tuning = session.SlotSkillTuning(skill);
        var game = session.SlotMachine;
        var button = SlotSkillButton(height, skill);
        double cooldown = game.Cooldown(skill);
        string state = game.ActiveSkill == skill ? F("{0:0.0} s", game.EffectSecondsRemaining) :
            cooldown > 0 ? F("Cooldown · {0:0.0} s", cooldown) : T(effect);
        Text(new Rect(button.x, button.y - 23, button.width, 20), state, 14, game.ActiveSkill == skill ? Jade : Mist);
        bool eligible = !paused && session.CanActivateSlotSkill(skill);
        if (Event.current.type == EventType.Repaint)
            SlotCircuits.Preview(skill, eligible, button.Contains(Event.current.mousePosition), Time.unscaledDeltaTime);
        SlotButton(SlotPanelFeedback.Module(skill), button, F("{0} · {1} cr · +{2} exposure", T(name), tuning.credits, tuning.exposure), eligible);
    }

    internal static Rect PanelArea(float width, float height) =>
        new Rect((width - 1000) / 2, (height - 518) / 2 + 5, 1000, 518);

    void DrawPanel(CasinoSession session, string panel, CasinoAnchor table, string zone, Action back, float width, float height)
    {
        const float w = 1000, h = 518;
        GUI.BeginGroup(PanelArea(width, height));
        try
        {
            bool market = panel == CasinoNetwork.MarketPanel;
            bool mirror = panel == "mirror";
            bool taskRoom = mirror || panel == "manager";
            Color accent = panel == "manager" || market ? Gold : Jade;
            var surface = new Rect(0, 0, w - 4, h - 5);
            if (taskRoom) DrawTaskRoomFrame(surface, mirror, accent);
            else if (panel == "table")
            {
                Fill(surface, new Color32(21, 21, 27, 112));
                Border(surface, Rule);
            }
            else
            {
                PixelCasinoSkin.Frame(surface, Slate);
            }
            if (!taskRoom) Fill(new Rect(0, 0, w, 3), accent);
            string title = panel == "mirror" ? "Wishing mirror" :
                panel == "manager" ? "Manager's computer" :
                market ? "Black-market merchant" : table ? table.displayName : "Table";
            Text(new Rect(28, 13, 560, 21), T(ZoneName(zone)).ToUpperInvariant(), 12, accent, true);
            Text(new Rect(26, 35, 650, 45), title, 32, Paper, true);
            if (panel == "table" && table && table.anchorId == BaccaratRound.Table && BaccaratLocked)
                DrawButton(new Rect(w - 222, 25, 192, 38), Chinese ? "结算后可离桌" : "Leave after payout", Mist, enabled: false);
            else
            {
                bool atTable = panel == "table";
                var exit = new Rect(w - (atTable ? 160 : 66), 25, atTable ? 130 : 38, 38);
                bool close = taskRoom ? TaskButton(exit, "×", accent) : Button(exit, atTable ? "Return to lobby" : "×", Mist);
                if (close) { back(); return; }
            }
            if (!taskRoom) Fill(new Rect(1, 91, w - 2, 1), Rule);
            if (market)
            {
                DrawMarket(session);
                return;
            }
            if (!taskRoom) Fill(new Rect(335, 92, 1, h - 92), Rule);
            if (panel == "mirror") DrawMirror(session);
            else if (panel == "manager") DrawManager(session);
            else if (table) DrawTable(session, table.anchorId);
        }
        finally { GUI.EndGroup(); }
    }

    CasinoSession.Supply selectedSupply;

    void DrawMarket(CasinoSession session)
    {
        Fill(new Rect(431, 92, 1, 420), Rule);
        Text(new Rect(29, 103, 220, 37), Chinese ? "黑市货架" : "Supplies", 18, Gold, true);
        Text(new Rect(310, 103, 90, 37), Chinese ? "持有" : "Owned", 15, Mist, false, TextAnchor.MiddleRight);
        float y = 149;
        foreach (var item in CasinoSession.MarketStock)
        {
            var rect = new Rect(28, y, 376, 58);
            if (GUI.Button(rect, GUIContent.none, hitArea)) selectedSupply = item;
            bool selected = item == selectedSupply;
            Fill(rect, selected || rect.Contains(Event.current.mousePosition) ? Rule : Ink);
            if (selected) PixelCasinoSkin.StatusLamp(new Rect(rect.x + 6, rect.center.y - 4, 8, 8), Jade);
            Text(new Rect(48, y, 210, 58), CasinoSession.SupplyName(item), 18, selected ? Jade : Paper, true);
            Text(new Rect(258, y, 78, 58), CasinoSession.Price(item).ToString(), 16, Gold, true, TextAnchor.MiddleRight);
            Text(new Rect(343, y, 45, 58), "×" + session.Stock(item), 16, Mist, false, TextAnchor.MiddleRight);
            y += 68;
        }

        int owned = session.Stock(selectedSupply);
        int price = CasinoSession.Price(selectedSupply);
        string locked = session.SupplyLock(selectedSupply);
        Text(new Rect(465, 133, 490, 52), CasinoSession.SupplyName(selectedSupply), 28, Paper, true);
        Text(new Rect(465, 188, 480, 66), session.SupplyEffect(selectedSupply), 18, Jade, false, TextAnchor.MiddleLeft, true);
        Text(new Rect(465, 268, 480, 34), (Chinese ? "库存  " : "In stock  ") + owned + " / " + CasinoSession.SupplyLimit, 17, Mist);
        Fill(new Rect(465, 317, 496, 1), Rule);
        bool full = owned >= CasinoSession.SupplyLimit;
        string buy = full ? (Chinese ? "已满" : "Full") : (Chinese ? "买入   " : "Buy   ") + price;
        if (MarketButton(new Rect(465, 349, 240, 50), buy, Gold, !full && session.Credits >= price))
            session.TradeSupply(selectedSupply, true);
        if (MarketButton(new Rect(721, 349, 240, 50), (Chinese ? "卖出   " : "Sell   ") + price / 2,
            Mist, owned > 0 && session.Credits <= int.MaxValue - price / 2))
            session.TradeSupply(selectedSupply, false);
        if (MarketButton(new Rect(465, 416, 496, 52), locked == "" ? (Chinese ? "使用" : "Use") : locked,
            Jade, owned > 0 && locked == ""))
            session.UseSupply(selectedSupply);
    }

    bool MarketButton(Rect rect, string label, Color accent, bool enabled)
    {
        if (enabled) return Button(rect, label, accent, accent != Mist);
        DrawButton(rect, label, accent, enabled: false);
        return false;
    }
    void DrawMirror(CasinoSession session)
    {
        Color tint = Jade;
        if (!session.WishActive && !session.MirrorOccupied)
        {
            DrawMirrorArt(new Rect(27, 117, 280, 144));
            Text(new Rect(366, 152, 590, 90), Chinese ? T(session.VisitorName) + " 将前来许愿。" : T(session.VisitorName) + " will visit the mirror.", 24, Mist);
            return;
        }
        CasinoCharacterArt.DrawPortrait(new Rect(27, 117, 280, 144), CasinoCharacterArt.SpriteFor(session.VisitorLook));
        Text(new Rect(28, 275, 283, 24), "VISITOR", 12, Mist, true);
        Text(new Rect(27, 301, 289, 42), session.VisitorName, 26, Paper, true);
        Text(new Rect(28, 354, 280, 33), session.TraitName, 19, tint, true);
        Text(new Rect(28, 394, 280, 95), session.TraitDescription, 17, Mist, false, TextAnchor.UpperLeft, true);

        Text(new Rect(366, 111, 603, 24), session.WishActive ? "ACCEPTED WISH" : "WISH AT THE MIRROR", 12, tint, true);
        Text(new Rect(365, 141, 600, 59), session.WishTitle, 25, Paper, true, TextAnchor.MiddleLeft, true);
        Text(new Rect(366, 204, 594, 50), T(session.WishTableName) + "   /   " + T(session.WishAction), 19, Mist, false, TextAnchor.MiddleLeft, true);
        DrawTaskMetrics(new Rect(352, 273, 620, 75), tint, 625);
        Metric(366, 280, 231, session.WishActive ? "OFFERING RECEIVED" : "COIN OFFERING", F("{0} cr", session.Offering), Gold);
        Metric(643, 280, 314, "BELIEF", session.VisitorBelieves ? "Believer" : "Testing the mirror", tint);
        string trust = (Chinese ? "信任 " : "Trust ") + session.VisitorSuccesses + " / " + session.TrustNeeded;
        Text(new Rect(366, 361, 600, 38), session.WishTier + "   /   " + trust, 16, Mist);
        if (!session.WishActive)
        {
            if (TaskButton(new Rect(366, 404, 285, 39), "Accept offering", tint, true)) session.AcceptWish();
            else if (TaskButton(new Rect(667, 404, 300, 39), "Call next visitor", tint)) session.NextVisitor();

            if (!session.WishActive)
            {
                DrawTaskRecess(new Rect(366, 452, 600, 45), tint);
                Text(new Rect(381, 453, 340, 43), T("Neon Shuttle") + " / " + T(session.NeonShuttleWishAction),
                    15, Paper, false, TextAnchor.MiddleLeft, true);
                if (TaskButton(new Rect(729, 452, 237, 45), "Book Neon Shuttle", tint))
                    session.TryAcceptNeonShuttleWish();
            }
        }
        else
        {
            DrawTaskRecess(new Rect(366, 428, 600, 60), tint);
            Fill(new Rect(371, 442, 2, 31), tint);
            Text(new Rect(382, 432, 567, 52), F("Return to the floor and deliver the requested result at {0}.", T(session.WishTableName)), 17, Paper, false, TextAnchor.MiddleLeft, true);
        }
    }

    int boardChoice;

    void DrawManager(CasinoSession session)
    {
        DrawComputerArt(new Rect(27, 117, 280, 144));
        Text(new Rect(28, 274, 280, 24), "ISSUED BY", 12, Mist, true);
        Text(new Rect(27, 300, 287, 37), "Ichiro Arasaka", 25, Paper, true);
        Text(new Rect(28, 352, 278, 27), F("Access level {0}", session.Level), 18, Gold, true);
        Text(new Rect(28, 384, 277, 42), F("Round lockout   {0} s", session.RoundDelay.ToString("0.0")), 16, Mist);
        if (!string.IsNullOrEmpty(session.MissionReport))
            Text(new Rect(28, 429, 285, 76), MissionReport(session.MissionReport), 15, Paper, false, TextAnchor.UpperLeft, true);

        bool active = session.MissionActive;
        if (!active)
        {
            for (int i = 0; i < 3; i++)
                if (TaskButton(new Rect(366 + 201 * i, 100, 194, 35), session.BoardTitle(i), Gold, selected: i == boardChoice))
                    boardChoice = i;
        }
        else Text(new Rect(366, 110, 606, 22), "CONTRACT IN PROGRESS", 12, Gold, true);
        Text(new Rect(365, 141, 603, 41), active ? session.MissionTitle : session.BoardTitle(boardChoice), 26, Paper, true);
        Text(new Rect(366, 187, 594, 75), active ? session.MissionDescription : session.BoardBrief(boardChoice), 18, Mist, false, TextAnchor.UpperLeft, true);
        DrawTaskMetrics(new Rect(352, 263, 620, 76), Gold, 544, 780);
        Metric(366, 269, 184, active ? "TIME LEFT" : "TIME LIMIT", Clock(active ? session.MissionSeconds : session.BoardSeconds(boardChoice)), active && session.MissionSeconds <= 15 ? Rose : Gold);
        Metric(555, 269, 220, "REWARD", F("+{0} cr   +{1} XP", active ? session.MissionReward : session.BoardPay(boardChoice), active ? session.MissionXP : session.BoardXP(boardChoice)), Jade);
        Metric(791, 269, 177, "ON FAILURE", F("−{0} cr", active ? session.MissionPenalty : session.BoardPenalty(boardChoice)), Rose);
        Text(new Rect(366, 339, 596, 31), session.ContractScope(boardChoice), 15, Mist);
        if (session.MissionActive)
        {
            Text(new Rect(366, 369, 272, 32), "Progress", 17, Paper, true);
            Text(new Rect(654, 369, 313, 32), session.MissionProgress + " / " + session.MissionGoal, 18, Gold, true, TextAnchor.MiddleRight);
            DrawTaskRecess(new Rect(366, 418, 601, 16), Gold);
            float progress = Mathf.Clamp01((float)session.MissionProgress / Mathf.Max(1, session.MissionGoal));
            if (progress > 0) Fill(new Rect(372, 423, 589 * progress, 6), Gold);
        }
        else
        {
            Text(new Rect(366, 374, 600, 34), T("Progress") + "  0 / " + session.BoardGoal(boardChoice), 17, Paper);
            if (TaskButton(new Rect(366, 433, 601, 52), "Accept contract", Gold, true)) session.AcceptMission(boardChoice);
        }
    }

    void DrawTable(CasinoSession session, string id)
    {
        if (id == BaccaratRound.Table)
        {
            DrawBaccarat(session);
            return;
        }
        int value;
        int lastMode = lastModes.TryGetValue(id, out value) ? value : -1;
        DrawTableArt(new Rect(27, 117, 280, 144), id, lastMode);
        var ticket = new Rect(27, 269, 280, 207);
        Fill(new Rect(ticket.x + 4, ticket.y + 5, ticket.width, ticket.height), Ink);
        Fill(ticket, PixelCasinoSkin.Ticket);
        for (int i = 0; i < 35; i++)
            Fill(new Rect(ticket.x + i * 8, ticket.yMax - 3, 4, 3), Slate);
        Fill(new Rect(ticket.x + 12, ticket.y + 35, ticket.width - 24, 1), PixelCasinoSkin.TicketInk);
        Text(new Rect(40, 277, 254, 24), "LAST ROUND", 12, PixelCasinoSkin.TicketInk, true);
        string receipt;
        if (receipts.TryGetValue(id, out receipt))
        {
            Text(new Rect(40, 313, 254, 44), session.OutcomeName(id, lastMode), 22, PixelCasinoSkin.TicketInk, true, TextAnchor.UpperLeft, true);
            Text(new Rect(40, 360, 254, 104), Receipt(receipt), 16, PixelCasinoSkin.TicketInk, false, TextAnchor.UpperLeft, true);
        }
        else Text(new Rect(40, 323, 254, 62), "Awaiting first round.", 20, PixelCasinoSkin.TicketInk, false, TextAnchor.UpperLeft, true);

        Text(new Rect(366, 110, 601, 25), "SELECT ROUND OUTCOME", 12, Jade, true);
        string matchingWish = session.WishActive && session.WishTable == id
            ? F("{0} requests {1}", T(session.VisitorName), T(session.WishAction)) : "Choose who benefits from the next round.";
        if (session.SeatName(id) != null)
        {
            CasinoCharacterArt.DrawPortrait(new Rect(253, 118, 54, 58), CasinoCharacterArt.SpriteFor(session.SeatLook), true);
            matchingWish = (session.Tracks(id) ? T("Wish guest") : T(session.SeatName(id))) + "  /  " + T(matchingWish);
        }
        Text(new Rect(366, 141, 596, 48), matchingWish, 18, Paper, false, TextAnchor.MiddleLeft, true);


        for (int mode = 0; mode < 3; mode++)
        {
            Rect row = new Rect(366, 200 + mode * 80, 600, 66);
            bool ready = session.Cooldown <= 0 && !session.Run.HasOffer;
            bool hover = ready && row.Contains(Event.current.mousePosition);
            Fill(row, hover ? Rule : Slate);
            PixelCasinoSkin.StatusLamp(new Rect(row.x + 5, row.y + 12, 8, 8), ready ? ModeColors[mode] : Rule);
            Text(new Rect(row.x + 17, row.y + 6, 350, 20), ModeLabels[mode], 12, ready ? ModeColors[mode] : Mist, true);
            Text(new Rect(row.x + 17, row.y + 27, 391, 33), session.OutcomeName(id, mode), 20, Paper, true);
            Text(new Rect(row.xMax - 170, row.y + 14, 151, 38), F("House  {0}", Signed(session.HouseDelta(id, mode))), 16, Mist, false, TextAnchor.MiddleRight);
            if (ready && GUI.Button(row, GUIContent.none, hitArea)) PlayCompactRound(session, id, mode);
        }
        if (session.Cooldown > 0)
        {
            float recovered = 1f - Mathf.Clamp01(session.Cooldown / Mathf.Max(0.01f, session.RoundDelay));
            Fill(new Rect(366, 457, 600, 4), Rule);
            Fill(new Rect(366, 457, 600 * recovered, 4), Jade);
            Text(new Rect(366, 466, 276, 23), F("Reconnecting in {0} s", session.Cooldown.ToString("0.0")), 14, Mist);
        }
    }

    internal bool PlayCompactRound(CasinoSession session, string id, int mode)
    {
        if (!session.PlayTable(id, mode)) return false;
        lastModes[id] = mode;
        receipts[id] = session.LastResult;
        tableResultVisibleUntil = Time.unscaledTime + 0.9f;
        return true;
    }

    void Metric(float x, float y, float w, string label, string value, Color tint)
    {
        Text(new Rect(x, y, w, 24), label, 12, Mist, true);
        Text(new Rect(x, y + 26, w, 43), value, 21, tint, true);
    }

    void DrawMirrorArt(Rect area)
    {
        var rim = new Rect(area.center.x - 52, area.y + 17, 104, 109);
        CutPlate(Offset(rim, 3, 4), 13, new Color32(10, 16, 19, 255));
        CutPlate(rim, 13, new Color32(76, 125, 117, 255));
        CutPlate(Inset(rim, 3), 10, new Color32(31, 62, 63, 255));
        CutPlate(Inset(rim, 8), 7, new Color32(33, 72, 77, 255));
        Fill(new Rect(rim.x + 16, rim.y + 3, 31, 2), Jade);
        Fill(new Rect(rim.xMax - 28, rim.yMax - 5, 13, 2), Jade);
        for (int i = 0; i < 6; i++)
        {
            Fill(new Rect(rim.x + 18 + 5 * i, rim.y + 54 - 5 * i, 8, 3), new Color32(84, 141, 141, 255));
            Fill(new Rect(rim.x + 23 + 5 * i, rim.y + 58 - 5 * i, 4, 2), new Color32(61, 112, 115, 255));
        }
    }

    void DrawComputerArt(Rect area)
    {
        var shell = new Rect(area.center.x - 65, area.y + 20, 130, 82);
        CutPlate(Offset(shell, 3, 3), 8, new Color32(13, 13, 17, 255));
        CutPlate(shell, 8, new Color32(103, 77, 65, 255));
        CutPlate(Inset(shell, 2), 6, new Color32(58, 44, 44, 255));
        var screen = new Rect(shell.x + 10, shell.y + 9, shell.width - 20, 58);
        CutPlate(screen, 4, Ink);
        for (int i = 0; i < 6; i++)
            Fill(new Rect(screen.x + 7, screen.y + 9 + i * 7, screen.width - 14, 1), new Color32(43, 37, 38, 255));
        for (int i = 0; i < 4; i++)
            Fill(new Rect(screen.x + 12, screen.y + 13 + i * 9, 65 - (i * 19 % 42), 2), i == 0 ? Gold : Mist);
        Fill(new Rect(shell.xMax - 17, shell.yMax - 10, 4, 3), Jade);
        Fill(new Rect(shell.center.x - 10, shell.yMax, 20, 12), Rule);
        CutPlate(new Rect(shell.center.x - 52, shell.yMax + 11, 104, 7), 3, Rule);
        Fill(new Rect(shell.center.x - 33, shell.yMax + 11, 66, 1), Mist);
    }

    void DrawTableArt(Rect r, string id, int mode)
    {
        Color felt;
        switch (id)
        {
            case "table.baccarat": felt = new Color32(70, 37, 52, 255); break;
            case "table.sicbo": felt = new Color32(38, 53, 76, 255); break;
            case "table.vip": felt = new Color32(61, 42, 71, 255); break;
            case "table.roulette": felt = new Color32(50, 44, 54, 255); break;
            default: felt = new Color32(32, 67, 51, 255); break;
        }
        Fill(r, felt);
        Border(new Rect(r.x + 5, r.y + 5, r.width - 10, r.height - 10), Color.Lerp(felt, Gold, 0.42f));
        if (id == "table.sicbo")
        {
            for (int i = 0; i < 3; i++) Dice(new Rect(r.x + 38 + i * 72, r.y + 49 + (i == 1 ? -8 : 0), 57, 57), mode == 2 ? 6 : 2 + i);
            return;
        }
        if (id == "table.roulette")
        {
            Vector2 c = r.center;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8;
                Fill(new Rect(c.x + Mathf.Cos(a) * 45 - 9, c.y + Mathf.Sin(a) * 45 - 9, 18, 18), i == 0 ? Jade : i % 2 == 0 ? Rose : Rule);
            }
            if (mode == 2)
                Text(new Rect(c.x - 26, c.y - 23, 52, 46), "17", 28, Paper, true, TextAnchor.MiddleCenter);
            else
            {
                Fill(new Rect(c.x - 3, c.y - 23, 6, 46), Gold);
                Fill(new Rect(c.x - 23, c.y - 3, 46, 6), Gold);
            }
            return;
        }
        var ranks = id == "table.baccarat" ? BaccaratRanks : PokerRanks;
        int count = ranks[0].Length;
        float step = count == 5 ? 45 : 50;
        bool baccarat = id == "table.baccarat";
        float x = r.center.x - (step * (count - 1) + 43 + (baccarat ? 15 : 0)) / 2;
        for (int i = 0; i < count; i++)
        {
            Rect card = new Rect(x + i * step + (baccarat && i >= 2 ? 15 : 0), r.y + 40 + (i % 2) * 4, 43, 63);
            bool royal = ranks == PokerRanks && mode == 2;
            bool diamond = royal ? id == "table.vip" : i % 2 == 0;
            PixelCasinoSkin.DrawCard(card, mode < 0 ? null : ranks[mode][i], diamond ? 1 : 3);
        }
        if (baccarat)
        {
            Text(new Rect(x, r.y + 110, 94, 19), "PLAYER", 11, Paper, true, TextAnchor.MiddleCenter);
            Text(new Rect(x + 115, r.y + 110, 94, 19), "BANKER", 11, Paper, true, TextAnchor.MiddleCenter);
        }
    }

    void Dice(Rect r, int number)
    {
        Fill(r, Paper);

        for (int i = 0; i < (number % 2 == 0 ? number : number - 1); i++)
            Fill(new Rect(r.x + 9 + 15 * DiePips[i].x, r.y + 9 + 15 * DiePips[i].y, 8, 8), Ink);
        if (number % 2 == 1) Fill(new Rect(r.center.x - 4, r.center.y - 4, 8, 8), Ink);
    }

    bool Button(Rect rect, string label, Color accent, bool primary = false)
    {
        DrawButton(rect, label, accent, primary);
        return GUI.Button(rect, GUIContent.none, hitArea);
    }

    void DrawButton(Rect rect, string label, Color accent, bool primary = false, bool enabled = true)
    {
        bool hover = enabled && rect.Contains(Event.current.mousePosition);
        Fill(rect, primary ? (hover ? Paper : accent) : (hover ? Rule : Slate));
        if (!primary) Border(rect, hover ? accent : Rule);
        Text(rect, label, primary ? 18 : 16, primary ? Ink : enabled ? Paper : Mist, true, TextAnchor.MiddleCenter);
    }

    void Text(Rect rect, string value, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
    {
        lettering.fontSize = size;
        lettering.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        lettering.normal.textColor = lettering.hover.textColor = color;
        lettering.alignment = align;
        lettering.wordWrap = wrap;
        lettering.clipping = TextClipping.Clip;
        GUI.Label(rect, T(value), lettering);
    }

    static void Border(Rect r, Color color)
    {
        Fill(new Rect(r.x, r.y, r.width, 1), color);
        Fill(new Rect(r.x, r.yMax - 1, r.width, 1), color);
        Fill(new Rect(r.x, r.y, 1, r.height), color);
        Fill(new Rect(r.xMax - 1, r.y, 1, r.height), color);
    }

    static void Fill(Rect r, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    static string Clock(float seconds)
    {
        int value = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
    }

    static string Signed(long value) { return value.ToString("+0;-0;0"); }

    static string ZoneName(string zone)
    {
        switch (zone)
        {
            case "restroom": return "Restroom";
            case "office": return "Executive office";
            case CasinoNetwork.MarketZone: return "Black Market";
            default: return "Casino floor";
        }
    }
}
