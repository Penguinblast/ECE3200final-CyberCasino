using System;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using static CasinoLanguage;

internal sealed class RouletteTable
{
    static GuestCatalog catalog;
    readonly RouletteWheelMotion motion = new RouletteWheelMotion();
    readonly RouletteWheelDisplay dial = new RouletteWheelDisplay();
    RouletteGame game;
    CasinoSession session;
    string visitId;
    string loadError;
    Vector2 scroll;
    float resultVisibleUntil;
    bool spinPressed, showDetails;
    GUIStyle title, body, accent, button;

    internal bool IsShowingResult => game != null && Time.unscaledTime < resultVisibleUntil;
    internal bool HasInspection => game != null && game.Snapshot.PendingInspection != null;
    internal bool IsSpinning => game != null && game.WheelMoving;

    internal static GuestCatalog Catalog
    {
        get
        {
            if (catalog != null) return catalog;
            var asset = Resources.Load<TextAsset>("GuestCatalog");
            if (!asset) throw new InvalidOperationException("GuestCatalog.json is missing from Resources.");
            return catalog = new GuestCatalog(JsonUtility.FromJson<GuestCatalogData>(asset.text));
        }
    }

    internal void Open(CasinoSession ledger)
    {
        Close();
        session = ledger;
        visitId = "roulette-" + Guid.NewGuid().ToString("N");
        scroll = Vector2.zero;
        showDetails = false;
        try
        {
            game = new RouletteGame(Catalog, previouslySettled: ledger.RouletteSpinsCompleted,
                reservedName: ledger.SeatName(RouletteGame.AnchorId));
            motion.ParkBall();
            dial.UpdateRotor(motion.WheelAngle);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Debug.LogException(exception);
            loadError = "Guest catalog unavailable. Check the Console.";
        }
    }

    internal void Close()
    {
        motion.ClearBall();
        CancelSpinPress();
        game = null;
        session = null;
        loadError = null;
        resultVisibleUntil = 0f;
    }

    internal void Dispose()
    {
        Close();
        motion.Dispose();
        dial.Dispose();
    }

    internal bool TryLeave(bool authorizeFee) => !IsSpinning && !HasInspection &&
        (session == null || session.LeaveRoulette(authorizeFee));

    internal void ContinueAfterReward()
    {
        if (game != null && game.SeriesComplete && !session.Run.HasOffer) OpenBetting();
    }

    internal void Tick(float dt)
    {
        if (!IsSpinning || HasInspection) return;
        int? pocket = motion.Update(dt);
        dial.UpdateRotor(motion.WheelAngle);
        if (!pocket.HasValue) return;

        int spinId = game.RoundNumber;
        if (!game.SettleSpin(pocket.Value)) return;
        long net = -game.LastSettlements.Sum(result => (long)result.ChipDelta);
        int houseNet = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, net));
        var patron = session.Tracks(RouletteGame.AnchorId)
            ? game.Snapshot.Guests.FirstOrDefault(g => g.Name == session.VisitorName) : null;
        var patronResult = game.LastSettlements.FirstOrDefault(r => patron != null && r.GuestId == patron.Id);
        session.RecordRouletteSpin(visitId + "-" + spinId, houseNet,
            game.LastSettlements.Any(result => result.Outcome == GuestRoundOutcome.Win), pocket.Value,
            patronResult != null, patronResult != null && patronResult.Outcome == GuestRoundOutcome.Win);
        if (session.Run.HasOffer) resultVisibleUntil = Time.unscaledTime + 1.35f;
    }

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        GUI.Box(area, GUIContent.none);
        GUI.BeginGroup(area);
        try
        {
            GUI.Label(new Rect(24, 12, 540, 38), T("Live roulette"), title);
            if (game == null)
            {
                GUI.Label(new Rect(24, 65, 650, 30), T(loadError), body);
                if (GUI.Button(new Rect(774, 15, 202, 35), T("Return to lobby"), button)) leave();
                return;
            }

            if (DrawExit()) { leave(); return; }
            float diameter = Mathf.Min(470f, area.height - 128f);
            var wheel = new Rect((520f - diameter) * .5f, 58f, diameter, diameter);
            int? target = dial.Draw(wheel, motion, game.LastNumber, motion.CanSteer && !HasInspection);
            if (target.HasValue) Nudge(target.Value);
            GUI.Label(new Rect(23, wheel.yMax + 5f, 480f, 43f), WheelMessage(), accent);

            var primary = new Rect(532, area.height - 55, 443, 37);
            if (SpinReady) DrawSpinButton(primary);
            else DrawControls(primary)?.Invoke();

            GUILayout.BeginArea(new Rect(532, 56, 443, area.height - 119), GUI.skin.box);
            try
            {
                GUILayout.Label(F("Spin {0} / {1}", CurrentSpin(), RouletteGame.SpinsPerRound), title);
                if (GUILayout.Button(showDetails ? (Chinese ? "收起赌客资料" : "Hide guest details") :
                    (Chinese ? "查看赌客资料" : "Guest details"), button)) showDetails = !showDetails;
                if (game.LastNumber.HasValue)
                    GUILayout.Label(F("Landed on {0} · {1}", game.LastNumber, OptionName(RouletteGame.PocketColor(game.LastNumber.Value))), title);

                scroll = GUILayout.BeginScrollView(scroll);
                DrawGuests();
                GUILayout.EndScrollView();

            }
            finally { GUILayout.EndArea(); }

        }
        finally { GUI.EndGroup(); }
    }

    bool DrawExit()
    {
        int fee = session.RouletteExitFee;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !IsSpinning && !HasInspection && !session.Run.HasOffer && session.Credits >= fee;
        bool clicked = GUI.Button(new Rect(754, 15, 222, 35), fee == 0 ? T("Return to lobby") : F("Pay {0} cr and leave", fee), button);
        GUI.enabled = enabled;
        return clicked;
    }

    int CurrentSpin() => game.BetweenSpins ? game.CompletedSpins : game.CompletedSpins + 1;

    string WheelMessage()
    {
        if (HasInspection) return T("Inspection pending. The wheel is paused.");
        if (game.Snapshot.Failure != null) return T("Tampering confirmed. This table session has ended.");
        if (IsSpinning && motion.UntilSteer > 0f)
            return (Chinese ? "干预窗口即将开启 " : "Steering opens in ") + motion.UntilSteer.ToString("0.0") + " s";
        if (motion.CanSteer) return T("Intervention window: click a pocket to steer the ball.") + "  " + motion.SteerRemaining.ToString("0.0") + " s";
        if (motion.Target.HasValue && IsSpinning) return F("Ball steered toward pocket {0}", motion.Target.Value);
        if (IsSpinning) return F("Wheel spinning · {0:0.0} s", motion.SecondsRemaining);
        if (game.BetweenSpins) return game.SeriesComplete ? T("Three spins settled") : T("Continue betting for the next spin, or pay to leave.");
        if (game.CanSpin) return T("Wagers locked. Click Spin the wheel to release the ball.");
        return T("Guests place wagers before the wheel spins.");
    }

    void DrawGuests()
    {
        foreach (GuestState guest in game.Snapshot.Guests)
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            var portrait = GUILayoutUtility.GetRect(46, 54, GUILayout.Width(46));
            bool tracked = session.Tracks(RouletteGame.AnchorId) && guest.Name == session.VisitorName;
            if (guest.Name == session.SeatName(RouletteGame.AnchorId)) CasinoCharacterArt.DrawPortrait(portrait, CasinoCharacterArt.SpriteFor(session.SeatLook), true);
            else CasinoCharacterArt.DrawGuestPortrait(portrait, guest.IdentityId);
            GUILayout.BeginVertical();
            GUILayout.Label(guest.Seat + "   " + (tracked ? session.TrackedLabel : T(guest.Name)), accent);
            if (showDetails)
            {
                GUILayout.Label(GuestIdentity(guest.Identity) + " · " + GuestTraits(guest.Personality), body);
                if (Chinese) GUILayout.Label(guest.Introduction, body);
            }
            string status = guest.HasLeft ? "Left table" : guest.Chips < RouletteGame.MinimumBet ? "Insufficient chips" : "Seated";
            if (showDetails || guest.HasLeft) GUILayout.Label(F("{0}   |   Chips {1}   |   Alertness {2:0.#}", T(status), guest.Chips, guest.Alertness), body);
            foreach (BetDecision bet in game.BetweenSpins ? game.SettledBets : game.ConfirmedBets)
                if (bet.Guest.Id == guest.Id)
                    GUILayout.Label(F("Public bet: {0} {1}", OptionName(bet.OptionId), bet.Amount), accent);
            foreach (RoundSettlement result in game.LastSettlements)
                if (result.GuestId == guest.Id)
                    GUILayout.Label(result.Outcome == GuestRoundOutcome.Win ? F("Won {0}", result.ChipDelta) :
                        F("Lost {0}", -result.ChipDelta), result.Outcome == GuestRoundOutcome.Win ? accent : body);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }
        if (!showDetails) return;
        foreach (GuestReaction reaction in game.Reactions)
            GUILayout.Label(Chinese ? reaction.Guest.Name + "：" + reaction.Line :
                reaction.Guest.Name + ": " + GuestReactionLabel(reaction.Type), body);
    }

    Action DrawControls(Rect primary)
    {
        if (HasInspection)
            return GUI.Button(primary, T("Review last dealer action"), CasinoControls.Button(16, CasinoControls.Kind.Primary)) ? (Action)ResolveInspection : null;
        if (session.Run.HasOffer || game.Snapshot.Failure != null || IsSpinning) return null;
        if (game.BetweenSpins && !game.SeriesComplete)
            return GUI.Button(primary, T("Continue betting"), CasinoControls.Button(16, CasinoControls.Kind.Primary)) ? (Action)OpenBetting : null;
        if (game.NeedsGuests)
            return GUI.Button(primary, T("Seat new guests"), CasinoControls.Button(16, CasinoControls.Kind.Primary)) ? (Action)game.RefillSeats : null;
        if (game.CanConfirmBet)
            return GUI.Button(primary, T("Confirm next guest bet"), CasinoControls.Button(16, CasinoControls.Kind.Primary)) ? (Action)game.ConfirmNextBet : null;
        return null;
    }

    void DrawSpinButton(Rect bounds)
    {
        var current = Event.current;
        bool inside = bounds.Contains(current.mousePosition);
        if (GUI.enabled && current.button == 0)
        {
            bool handled = HandleSpinPointer(current.type, inside);
            if (current.rawType == EventType.MouseUp) CancelSpinPress();
            if (handled) current.Use();
        }

        if (current.type != EventType.Repaint) return;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && SpinReady;
        CasinoControls.Button(16, CasinoControls.Kind.Primary).Draw(bounds, new GUIContent(T("Spin the wheel")), inside, spinPressed && inside, false, false);
        GUI.enabled = enabled;
    }

    bool SpinReady => game != null && game.CanSpin && !session.Run.HasOffer && !motion.Running;

    internal bool HandleSpinPointer(EventType type, bool inside)
    {
        if (type == EventType.MouseDown)
        {
            spinPressed = inside && SpinReady;
            return spinPressed;
        }
        if (type != EventType.MouseUp || !spinPressed) return false;
        spinPressed = false;
        if (inside && SpinReady && game.BeginSpin()) motion.Launch();
        return true;
    }

    internal void CancelSpinPress() => spinPressed = false;

    void OpenBetting()
    {
        CancelSpinPress();
        if (game.OpenBetting()) motion.ParkBall();
    }

    void Nudge(int pocket)
    {
        if (!game.WheelMoving || !game.CanAct || !motion.SteerTo(pocket)) return;
        game.ObserveAction(cheating: true, firstSeatOnly: false,
            exposure: Mathf.RoundToInt(46 * session.Run.ExposureMultiplier(skill: true)));
        if (HasInspection) session.NoteInspection();
    }

    void ResolveInspection()
    {
        if (!HasInspection) return;
        game.ResolveInspection();
        if (game.Snapshot.Failure == null) return;
        motion.ClearBall();
        session.RecordRunStrike(forfeitRoulette: true);
    }

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle(GUI.skin.label) { font = UiFont, wordWrap = true, fontSize = 15, richText = false };
        body.normal.textColor = new Color32(221, 225, 221, 255);
        title = new GUIStyle(body) { fontSize = 23, fontStyle = FontStyle.Bold };
        accent = new GUIStyle(body) { fontStyle = FontStyle.Bold };
        accent.normal.textColor = new Color32(117, 231, 209, 255);
        button = CasinoControls.Button(15);
    }

    static string OptionName(string option)
    {
        if (RouletteGame.TryGetNumber(option, out int number)) return F("Pocket {0}", number);
        switch (option)
        {
            case RouletteGame.Red: return T("Red");
            case RouletteGame.Black: return T("Black");
            case RouletteGame.Gray: return T("Gray");
            default: return T("Green zero");
        }
    }

    static string GuestReactionLabel(GuestReactionType type)
    {
        switch (type)
        {
            case GuestReactionType.Suspicious: return "noticed unusual activity";
            case GuestReactionType.InspectionRequested: return "requested an inspection";
            case GuestReactionType.InspectionCleared: return "cleared the inspection";
            case GuestReactionType.InspectionConfirmed: return "confirmed tampering";
            case GuestReactionType.LeftTable: return "left the table";
            default: return "continues betting";
        }
    }
}
