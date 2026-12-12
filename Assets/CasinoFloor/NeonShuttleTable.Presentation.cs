using System;
using UnityEngine;
using static CasinoFeedOverlay;

internal sealed partial class NeonShuttleTable
{
    static readonly Color Midnight = PixelCasinoSkin.Ink;
    static readonly Color Panel = PixelCasinoSkin.Slate;
    static readonly Color Rail = PixelCasinoSkin.Rule;
    static readonly Color Paper = PixelCasinoSkin.Paper;
    static readonly Color Muted = PixelCasinoSkin.Muted;
    static readonly Color Mint = PixelCasinoSkin.Mint;
    static readonly Color Coral = PixelCasinoSkin.Alert;
    static readonly Color Amber = PixelCasinoSkin.Gold;
    GUIStyle title, heading, body, readout, gateHeading, gateBody, secondary;
    const float RiderTransitionSeconds = .28f;
    float riderFold;
    double citySeconds;

    internal readonly struct Layout
    {
        internal static readonly Rect Bounds = new Rect(0, 0, 1000, 654);
        internal static readonly Rect Cabinet = new Rect(28, 64, 944, 396);
        internal static readonly Rect Return = new Rect(764, 14, 208, 36);
        internal static readonly Rect PreviewInspection = new Rect(702, 69, 270, 33);
        internal static readonly Rect Status = new Rect(45, 588, 420, 28);
        internal static readonly Rect StatusDetail = new Rect(45, 616, 420, 23);
        internal static readonly Rect Purge = new Rect(482, 596, 225, 36);
        internal static readonly Rect Pause = new Rect(482, 596, 98, 36);
        internal static readonly Rect Delay = new Rect(590, 596, 177, 36);
        internal static readonly Rect ForceClose = new Rect(777, 596, 180, 36);
        internal static readonly Rect SkillHelp = new Rect(535, 468, 422, 116);
        internal static readonly Rect MainAction = new Rect(717, 596, 240, 36);

        internal float Scale { get; }
        internal Rect Panel { get; }
        internal Matrix4x4 ToConsole => Matrix4x4.TRS(Panel.position, Quaternion.identity, new Vector3(Scale, Scale, 1));

        internal Layout(Rect area)
        {
            Scale = Mathf.Min(area.width / Bounds.width, area.height / Bounds.height);
            Vector2 size = Bounds.size * Scale;
            Panel = new Rect(area.center - size * .5f, size);
        }

        internal Rect Project(Rect rect) => new Rect(Panel.position + rect.position * Scale, rect.size * Scale);
        internal static Rect Demo(int index) => new Rect(28 + 198 * index, 69, 188, 33);
        internal static Rect GateTitle(int gate) => new Rect(GateX(gate) + (gate == 0 ? 0 : 12) - 77, 150, 154, 28);
        internal static Rect GateInfo(int gate) => new Rect(GateX(gate) + (gate == 0 ? 0 : 12) - 77, 177, 154, 23);
        internal static Rect Gate(int gate) => new Rect(GateX(gate) - 12, 268, 72, 138);
        internal static Rect Car(float position) => new Rect(GateX(position) - 114, 339, 114, 60);
        internal static Rect Rider(int index) => new Rect(28 + 318 * index, 466, 308, 110);
        internal static Rect RiderStatus(int index) => new Rect(Rider(index).x + 13, 542, 280, 29);
        static float GateX(float gate) => TrackStart + GateSpacing * gate;
    }

    internal void Draw(Rect area, Action leave) => Draw(area, leave, default, false, null, null);

    internal void Draw(Rect area, NeonShuttleDemo demo, bool primeInspection,
        Action<NeonShuttleDemo> requestDemo, Action requestPrime) =>
        Draw(area, null, demo, primeInspection, requestDemo, requestPrime);

    void Draw(Rect area, Action leave, NeonShuttleDemo demo, bool primeInspection,
        Action<NeonShuttleDemo> requestDemo, Action requestPrime)
    {
        EnsureStyles();
        ViewState state = State;
        var layout = new Layout(area);
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * layout.ToConsole;
        try
        {
            Fill(Layout.Bounds, Midnight);
            Fill(new Rect(28, 12, 4, 40), Amber);
            Label(new Rect(42, 9, 204, 46), L("霓虹穿梭", "Neon Shuttle"), title, Paper);
            if (leave != null && Button(Layout.Return, L("返回大厅", "Return to lobby"),
                CanLeave && session?.Run.HasOffer != true, CasinoControls.Kind.Back))
            {
                leave();
                return;
            }
            if (state == null)
            {
                Label(new Rect(28, 90, 740, 23), L("无法读取赌客名册", "Guest catalog unavailable"), body, Muted);
                return;
            }
            var display = ShowingCrash ? feedback.ContactState : state;
            DrawTrack(display);
            bool preview = requestDemo != null;
            if (preview)
            {
                Label(new Rect(766, 20, 206, 23), L("练习点数 ", "Practice credits ") + display.Credits, body, Muted);
                DrawScenarioButtons(state, demo, primeInspection, requestDemo, requestPrime);
            }
            else if (session.Tracks(NeonShuttleGame.AnchorId))
            {
                Label(new Rect(40, 69, 920, 33), CasinoLanguage.F("{0} requests {1}",
                    CasinoLanguage.T(session.VisitorName), CasinoLanguage.T(session.WishAction)), heading, Amber);
            }
            DrawRiders(display);
            DrawActions(state, preview);
        }
        finally { GUI.matrix = previous; }
    }

    void DrawScenarioButtons(ViewState state, NeonShuttleDemo demo, bool primeInspection,
        Action<NeonShuttleDemo> requestDemo, Action requestPrime)
    {
        bool canChoose = !state.Active && !ShowingCrash && !state.HasInspection;
        DrawScenario(Layout.Demo(0), L("自然通过", "Natural pass"), NeonShuttleDemo.NaturalPass,
            demo, canChoose, requestDemo);
        DrawScenario(Layout.Demo(1), L("可延迟救回", "Delay can save"), NeonShuttleDemo.Recoverable,
            demo, canChoose, requestDemo);
        DrawScenario(Layout.Demo(2), L("延迟也失败", "Delay still fails"), NeonShuttleDemo.TooLate,
            demo, canChoose, requestDemo);
        string primeLabel = primeInspection ? L("预置核查警觉 · 开", "Inspection setup · On")
            : L("预置核查警觉 · 关", "Inspection setup · Off");
        if (Button(Layout.PreviewInspection, primeLabel, canChoose)) requestPrime();
    }

    static void DrawScenario(Rect area, string label, NeonShuttleDemo choice, NeonShuttleDemo current, bool enabled,
        Action<NeonShuttleDemo> request)
    {
        if (Button(area, label, enabled, choice == current ? CasinoControls.Kind.Primary : CasinoControls.Kind.Normal))
            request(choice);
    }

    void DrawTrack(ViewState state)
    {
        DrawMetric(246, 174, L("当前倍率", "Current multiplier"), state.Multiplier.ToString("0.00") + "×", Amber);
        string rate = state.NaturalPassPercent is int chance ? chance + "%" : "–";
        string passLabel = state.ForcedCloseGate.HasValue ? L("目标关自然通过率", "Target gate natural pass")
            : L("下一关自然通过率", "Next gate natural pass");
        DrawMetric(424, 200, passLabel, rate, Mint);
        string time = state.Phase == NeonShuttlePhase.BetsLocked ? "3.00 s" :
            state.Phase == NeonShuttlePhase.Preparing ? state.PreparationSeconds.ToString("0.00") + " s" : "–";
        DrawMetric(628, 130, L("发车倒计时", "Launch in"), time, Paper);

        if (Event.current.type != EventType.Repaint) return;
        DrawViewport(state);
    }

    void DrawRoad(ViewState state, TrackView view)
    {
        for (int i = 1; i <= state.Gates.Count; i++)
        {
            Rect gate = Layout.Gate(i);
            float anchor = gate.x + 12;
            gate.x += view.SceneX(anchor) - anchor;
            if (feedback.Hit && i == feedback.Closing)
                gate.x += Mathf.Round(3 * Mathf.Sin(Released * 155) * Mathf.Clamp01(1 - Released / .19f));
            DrawGate(gate, Motion(i));
        }

        Rect car = DrawnCar(state);
        float travel = car.xMax - TrackStart;
        float anchorX = feedback.Hit ? Contact(feedback.Closing).x : car.xMax;
        car.x += view.SceneX(anchorX) - anchorX;
        DrawVehicle(car, travel);

        Matrix4x4 parent = GUI.matrix;
        if (feedback.Hit)
        {
            float contact = Contact(feedback.Closing).x;
            GUI.matrix = parent * Matrix4x4.Translate(new Vector3(view.SceneX(contact) - contact, 0, 0));
            DrawCrash();
        }
        if (feedback.Passed != 0)
        {
            float contact = Contact(feedback.Passed).x;
            GUI.matrix = parent * Matrix4x4.Translate(new Vector3(view.SceneX(contact) - contact, 0, 0));
            DrawClear();
        }
        GUI.matrix = parent;
    }

    void DrawCity(Rect world)
    {
        Texture2D atlas = PixelCasinoSkin.Texture("NeonShuttleCity");
        if (!atlas) return;
        float pan = world.x - Layout.Cabinet.x;
        float buildings = pan * BuildingParallax;
        float rail = pan * RailParallax;
        int sign = (int)(citySeconds * 2) % 3;
        int strip = (int)(citySeconds * 6) % 4;

        CityBand(atlas, world, 0, 0, 246, pan * FarParallax);
        CityBand(atlas, world, 82, 0, 246, pan * SkylineParallax);
        CityBand(atlas, world, 164, 0, 246, buildings);
        CityBand(atlas, world, 411 + sign * 16, 44, 48, buildings);
        CityBand(atlas, world, 246, 0, 279, rail);
        CityBand(atlas, world, 459 + strip, 86, 3, rail);
        CityBand(atlas, world, 346, 93, Layout.Cabinet.height + 44 - 279, pan);

        for (float x = Mathf.Ceil(world.x / RoadMarkerSpacing) * RoadMarkerSpacing;
            x < world.xMax; x += RoadMarkerSpacing)
        {
            Fill(new Rect(x, 422, 27, 3), new Color32(105, 134, 172, 160));
            Fill(new Rect(x + 2, 430, 2, 12), new Color32(42, 56, 87, 160));
            Fill(new Rect(x, 328, 8, 3), new Color32(80, 232, 248, 180));
        }
    }

    // Top-origin atlas rows. Repeat U in one draw, including the partial right pixel.
    static void CityBand(Texture2D atlas, Rect world, int row, int top, float height, float offset)
    {
        Rect bounds = Layout.Cabinet;
        float width = atlas.width * 3f;
        GUI.DrawTextureWithTexCoords(new Rect(world.x, bounds.y + top * 3, world.width, height), atlas,
            new Rect(offset / width, 1f - (row + height / 3f) / atlas.height,
                world.width / width, height / (3f * atlas.height)));
    }

    void DrawMetric(float x, float width, string label, string value, Color accent)
    {
        Fill(new Rect(x, 12, 1, 40), Rail);
        Label(new Rect(x + 10, 1, width - 12, 22), label, body, Muted);
        Rect area = new Rect(x + 10, 20, width - 12, 42);
        float pulse = accent == Amber ? PassPulse : 0;
        Matrix4x4 previous = GUI.matrix;
        if (pulse > 0)
        {
            float size = 1 + pulse * (.09f + .018f * feedback.Passed);
            Vector3 pivot = new Vector3(area.x, area.center.y, 0);
            GUI.matrix = previous * Matrix4x4.Translate(pivot) * Matrix4x4.Scale(new Vector3(size, size, 1))
                * Matrix4x4.Translate(-pivot);
        }
        try { Label(area, value, accent == Amber ? readout : secondary, Color.Lerp(accent, Color.white, pulse)); }
        finally { GUI.matrix = previous; }
    }

    void DrawRiders(ViewState state)
    {
        float fold = Mathf.SmoothStep(0, 1, riderFold);
        for (int i = 0; i < state.Riders.Count; i++)
        {
            Rider rider = state.Riders[i];
            Rect card = Layout.Rider(i);
            card.yMin += Mathf.Round(44 * fold);
            float x = card.x;
            float inset = Mathf.Round(24 * fold); // Space for a future portrait.
            bool locked = rider.CashOutGate.HasValue;
            Color accent = locked ? Mint : Amber;
            Fill(card, Panel);
            Fill(new Rect(x, card.y, card.width, 2), locked ? Mint : Rail);
            string name = CasinoLanguage.T(rider.Name);
            if (rider.IsWishGuest) name += L(" · 委托", " · Wish");
            bool betting = state.Phase == NeonShuttlePhase.Betting;
            Label(new Rect(x + 10 + inset, card.y + 4, 200 - inset, 28), name, rider.IsWishGuest || fold > 0 ? body : heading, rider.IsWishGuest ? Amber : Paper);
            Label(new Rect(x + 212, card.y + 4, 93, 28), L("下注 {0}", "Bet {0}"), body, Paper, rider.BetChips);
            float detailAlpha = 1 - Mathf.Clamp01(fold * 2.5f);
            if (detailAlpha > 0)
                Label(new Rect(x + 10, card.y + 36, 175, 23), L("余额 {0}", "Balance {0}"),
                    body, new Color(Muted.r, Muted.g, Muted.b, detailAlpha), rider.Chips);
            Label(new Rect(x + 186, Mathf.Lerp(card.y + 36, 544, fold), 118, 24),
                L("警觉 {0}", "Alert {0}"), body, rider.Alertness > 0 ? Coral : Muted, rider.Alertness.ToString("0.#"));
            string status;
            if (betting) status = L("等待锁注", "Awaiting wagers");
            else if (rider.BetChips == 0) status = L("未下注", "No wager");
            else if (state.Phase == NeonShuttlePhase.Voided) status = L("作废 · 解除下注", "Void · Stake released");
            else if (fold > 0)
                status = locked ? Format(L("兑现 {0}", "Paid {0}"), rider.ReturnChips)
                    : state.Phase == NeonShuttlePhase.Failed && !ShowingCrash ? L("未兑现", "Lost")
                    : Format(L("目标第 {0} 关", "Target {0}"), rider.TargetGate);
            else if (locked) status = Format(L("已兑现 · 第 {0} 关 · 返还 {1}", "Gate {0} cash-out · {1} chips"),
                rider.CashOutGate.Value, rider.ReturnChips);
            else if (state.Phase == NeonShuttlePhase.Failed && !ShowingCrash) status = L("未兑现 · 返还 0", "Lost · Return 0");
            else status = Format(L("继续 · 目标第 {0} 关", "Continuing · Target gate {0}"), rider.TargetGate);
            Rect line = Layout.RiderStatus(i);
            if (fold > 0) line = new Rect(x + 10 + inset, line.y, 172 - inset, line.height);
            Label(line, status, fold > 0 ? body : heading, accent);
        }
    }

    void DrawActions(ViewState state, bool preview)
    {
        string status;
        if (state.HasInspection) status = L("核查中 · 车和闸门已暂停", "Inspection · Track paused");
        else if (state.Paused) status = L("小车已暂停", "Shuttle paused");
        else
        {
            switch (state.Phase)
            {
                case NeonShuttlePhase.Betting: status = L("三位赌客准备下注", "Three guests ready to wager"); break;
                case NeonShuttlePhase.BetsLocked: status = L("已锁注 · 等待发车", "Bets locked · Ready to start"); break;
                case NeonShuttlePhase.Preparing: status = Format(L("第 {0} 关 · 准备发车", "Gate {0} · Preparing"), state.GateNumber); break;
                case NeonShuttlePhase.Running: status = Format(L("第 {0} 关 · 穿越中", "Gate {0} · Crossing"), state.GateNumber); break;
                case NeonShuttlePhase.Completed: status = L("全员兑现", "All riders cashed out"); break;
                case NeonShuttlePhase.Failed: status = ShowingCrash ? Format(L("第 {0} 关 · 撞击", "Gate {0} · Impact"), state.GateNumber) : state.ForcedCloseGate.HasValue && !HasCrashed
                    ? Format(L("第 {0} 关 · 闸门落下", "Gate {0} · Closing"), state.GateNumber)
                    : Format(L("第 {0} 关 · 闸门已关", "Gate {0} · Closed"), state.GateNumber); break;
                case NeonShuttlePhase.Voided: status = L("确认作弊 · 整局作废", "Tampering confirmed · Round void"); break;
                default: status = L("无有效下注", "No eligible bets"); break;
            }
        }

        Fill(new Rect(28, 582, 944, 64), Panel);
        Label(Layout.Status, status, heading, state.HasInspection ? Coral : Paper);
        if (state.ForcedCloseGate is int gate && !recorded)
            Label(Layout.StatusDetail, L("已锁定第 {0} 关 · 实际通过率 0%", "Gate {0} locked · 0% effective pass"),
                body, Red, gate);
        else if ((recorded && !ShowingCrash) || state.Phase == NeonShuttlePhase.Voided)
            Label(Layout.StatusDetail, L("赌场净额 {0}", "House net {0}"), body, Muted, state.HouseNetChips);
        else if (state.Phase == NeonShuttlePhase.Running && state.DelayedGate == state.GateNumber)
            Label(Layout.StatusDetail, L("本关已延迟，无法强制落闸", "Gate delayed · Force Close unavailable"), body, Muted);

        if (state.HasInspection)
        {
            if (Button(Layout.Purge, Format(L("清痕 · {0}", "Purge trace · {0}"), state.PurgeCost),
                state.Credits >= state.PurgeCost, CasinoControls.Kind.Primary)) RequestInspectionResolution(confirmed: false);
            if (Button(Layout.MainAction, L("确认作弊", "Confirm tampering"),
                true, CasinoControls.Kind.Danger)) RequestInspectionResolution(confirmed: true);
        }
        else if (state.Phase == NeonShuttlePhase.Betting)
        {
            if (Button(Layout.MainAction, L("锁定下注", "Lock wagers"), !lockRequested,
                CasinoControls.Kind.Primary)) RequestLockBets();
        }
        else if (state.Phase == NeonShuttlePhase.BetsLocked)
        {
            if (Button(Layout.MainAction, L("开始", "Start"), true, CasinoControls.Kind.Primary))
                RequestStart();
        }
        else if (state.Active || ShowingCrash)
        {
            if (Button(Layout.Pause, state.Paused ? L("继续", "Resume") : L("暂停", "Pause"),
                !pauseRequested && !audioSuspended))
                RequestPause();
            DrawSkillButtons(state);
        }
        else if (!preview && IsShowingResult && session.Run.HasOffer)
        {
            if (Button(Layout.MainAction, L("选择强化", "Choose an upgrade"), true, CasinoControls.Kind.Primary))
                RequestUpgrades();
        }
        else if (state.Phase == NeonShuttlePhase.Completed || state.Phase == NeonShuttlePhase.Failed)
            DrawSkillButtons(state);
    }

    void DrawSkillButtons(ViewState state)
    {
        var delayBlock = GetDelayBlock(state.GateNumber);
        var forceBlock = GetForceCloseBlock(state.GateNumber);
        string delay = L("延迟闸机", "Delay Gate");
        string force = L("强制落闸", "Force Close");
        string used = L(" · 已使用", " · Used");
        if (SkillButton(Layout.Delay, delay + (state.DelayedGate.HasValue ? used : ""),
            delayBlock == NeonShuttleSkillBlock.None && !delayRequest.HasValue, force: false)) RequestDelay(state.GateNumber);
        if (SkillButton(Layout.ForceClose, force + (state.ForcedCloseGate.HasValue ? used : ""),
            forceBlock == NeonShuttleSkillBlock.None, force: true)) RequestForceClose(state.GateNumber);

        if (Event.current.type != EventType.Repaint) return;
        if (Layout.ForceClose.Contains(Event.current.mousePosition))
            DrawSkillHelp(force, L("使下一道闸机必定关闭。", "Guarantees that the next gate will close."),
                state.ForceExposure, forceBlock, force: true);
        else if (Layout.Delay.Contains(Event.current.mousePosition))
            DrawSkillHelp(delay, Format(L("将下一道闸门的落下时机延后 {0} tick。", "Delays the next gate by {0} ticks."),
                NeonShuttleGame.DelayTicks), state.Exposure, delayBlock, force: false);
    }

    bool SkillButton(Rect area, string label, bool enabled, bool force)
    {
        Color original = GUI.backgroundColor;
        GUI.backgroundColor = !enabled ? new Color(.48f, .49f, .52f) : force ? Color.white : new Color(.77f, .73f, 1f);
        bool clicked = Button(area, "", enabled, force ? CasinoControls.Kind.Danger : CasinoControls.Kind.Primary);
        GUI.backgroundColor = original;
        if (Event.current.type == EventType.Repaint)
        {
            bool hover = enabled && GUI.enabled && area.Contains(Event.current.mousePosition);
            float offset = hover && Input.GetMouseButton(0) ? 2f : 0f;
            Color tint = !enabled ? Muted : !force || hover ? Midnight : Red;
            PixelArrow(new Vector2(area.x + 17, area.center.y + offset), tint, force);
            Label(new Rect(area.x + 31, area.y + offset, area.width - 35, area.height), label, body, tint);
        }
        return clicked;
    }

    void DrawSkillHelp(string name, string effect, int exposure, NeonShuttleSkillBlock block, bool force)
    {
        Rect area = Layout.SkillHelp;
        Color accent = force ? Red : Cyan;
        Fill(area, Midnight);
        Fill(new Rect(area.x, area.y, area.width, 2), accent);
        Rect line = new Rect(area.x + 14, area.y + 7, area.width - 28, 25);
        Label(line, name, heading, accent);
        line.y += 26;
        Label(line, effect, body, Paper);
        line.y += 22;
        Label(line, L("每局限用一次 · 警觉代价 +{0}", "Once per round · Alertness cost +{0}"), body, Paper, exposure);
        line.y += 24;
        Label(line, SkillBlockText(block, force), body, Muted);
    }

    static string SkillBlockText(NeonShuttleSkillBlock block, bool force)
    {
        switch (block)
        {
            case NeonShuttleSkillBlock.None: return "";
            case NeonShuttleSkillBlock.Used: return L("本局已使用", "Already used this round");
            case NeonShuttleSkillBlock.GateDelayed: return L("本关已延迟", "This gate is already delayed");
            case NeonShuttleSkillBlock.GateForcedClosed: return L("本关已锁定关闭", "This gate is locked closed");
            case NeonShuttleSkillBlock.Paused: return L("暂停中", "Paused");
            case NeonShuttleSkillBlock.Inspection: return L("核查中", "Inspection in progress");
            default: return force ? L("仅在小车行驶时可用", "Available while crossing")
                : L("仅在发车倒计时可用", "Available during launch countdown");
        }
    }

    static string L(string chinese, string english) => CasinoLanguage.Chinese ? chinese : english;
    static string Format(string text, params object[] args) => string.Format(text, args);

    static void Label(Rect area, string text, GUIStyle style, Color color, params object[] args)
    {
        var previous = GUI.contentColor;
        GUI.contentColor = color;
        GUI.Label(area, args.Length == 0 ? text : Format(text, args), style);
        GUI.contentColor = previous;
    }

    static bool Button(Rect area, string text, bool enabled, CasinoControls.Kind kind = CasinoControls.Kind.Normal)
    {
        bool previous = GUI.enabled;
        GUI.enabled = previous && enabled;
        bool pressed = GUI.Button(area, text, CasinoControls.Button(16, kind));
        GUI.enabled = previous;
        return pressed;
    }

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle(GUI.skin.label)
        {
            font = CasinoLanguage.UiFont, padding = new RectOffset(), fontSize = 15, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft
        };
        body.normal.textColor = Color.white;
        heading = new GUIStyle(body) { fontSize = 18, fontStyle = FontStyle.Bold };
        gateHeading = new GUIStyle(heading) { alignment = TextAnchor.MiddleCenter };
        gateBody = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter };
        readout = new GUIStyle(heading) { fontSize = 29 };
        secondary = new GUIStyle(heading) { fontSize = 26 };
        title = new GUIStyle(heading) { fontSize = 25 };
    }
}
