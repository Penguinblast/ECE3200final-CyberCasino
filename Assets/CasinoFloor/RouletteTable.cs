using System;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using static CasinoLanguage;

internal sealed partial class RouletteTable
{
    static GuestCatalog catalog;
    readonly RouletteWheelMotion motion = new RouletteWheelMotion();
    readonly RouletteWheelDisplay dial = new RouletteWheelDisplay();
    RouletteGame game;
    CasinoSession session;
    string visitId;
    string loadError;
    float resultVisibleUntil;
    bool spinPressed, trimUsed;
    readonly DealerQte technique = new DealerQte();
    GUIStyle title, body, accent, button;

    internal bool IsShowingResult => game != null && (menu || Time.unscaledTime < resultVisibleUntil);
    internal bool HighAlert => HasInspection || game?.Snapshot?.Guests.Any(g => g.Alertness >= 75) == true;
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
        ResetTablePresentation();
        technique.Reset();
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
        technique.Reset();
        CloseTableAudio();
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
        if (game != null && game.BetweenSpins && !session.Run.HasOffer){game.NewReception();ResetTablePresentation();motion.ParkBall();}
    }

    internal void Tick(float dt)
    {
        if(IsPaused||game==null)return;
        technique.Tick(dt);
        TickTablePresentation(dt);
        if (!IsSpinning || HasInspection) return;
        int? pocket = motion.Update(dt);
        dial.UpdateRotor(motion.WheelAngle);
        if (!pocket.HasValue) return;
        CasinoSfx.Play(CasinoCue.MarblePin, .61f);

        int spinId = game.RoundNumber;
        int previousLeft=game.Snapshot.Guests.Count(g=>g.HasLeft);
        if (!game.SettleSpin(pocket.Value)) return;
        long net = -game.LastSettlements.Sum(result => (long)result.ChipDelta);
        int houseNet = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, net));
        var patron = session.Tracks(RouletteGame.AnchorId)
            ? game.Snapshot.Guests.FirstOrDefault(g => g.Name == session.VisitorName) : null;
        var patronResult = game.LastSettlements.FirstOrDefault(r => patron != null && r.GuestId == patron.Id);
        session.RecordRouletteSpin(visitId + "-" + spinId, houseNet,
            game.LastSettlements.Any(result => result.Outcome == GuestRoundOutcome.Win), pocket.Value,
            guestLeft: game.Snapshot.Guests.Count(g => g.HasLeft) > previousLeft,
            targetPlayed: patronResult != null, targetWon: patronResult?.Outcome == GuestRoundOutcome.Win);
        BeginTablePayout(houseNet);
        resultVisibleUntil = Time.unscaledTime + 3.5f;
    }

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        GUI.BeginGroup(area);
        try {
            if(game==null){GUI.Label(new Rect(25,65,700,50),T(loadError),body);if(GUI.Button(new Rect(780,15,190,35),T("Return to lobby"),button))leave();return;}
            float diameter = Mathf.Min(285f, area.height - 255);
            var wheel = new Rect(270 - diameter * .5f, 198, diameter, diameter);
            var felt = new Rect(14, 151, area.width - 28, area.height - 202);
            if (!PixelCasinoSkin.DrawTableFelt(felt)) DrawSprite(tableFelt, felt);
            dial.Draw(wheel,motion,game.LastNumber,false);
            DrawWheelCues(wheel);
            DrawTableScene();
            var input=Event.current;
            if(!technique.Active&&!menu&&!HasInspection&&!session.Run.HasOffer&&HandleTableGesture(input.type,input.mousePosition,input.button,input.keyCode,wheel))input.Use();
            DrawTrickPanel();
            GUI.Label(new Rect(25,area.height-43,940,26),TableHint(),accent);
            if(HasInspection)DrawInspectionPrompt(leave);
            else if(game.Snapshot.Failure!=null){GUI.Box(new Rect(260,150,480,170),"");GUI.Label(new Rect(290,177,420,45),L("手法被发现，接待结束","Tampering exposed — reception ended"),title);if(GUI.Button(new Rect(330,245,340,38),T("Return to lobby"),button))leave();}
            else if(receptionEnded && Time.unscaledTime>=payoutUntil && !session.Run.HasOffer)DrawReceptionPrompt(leave);
            if(menu)DrawTableMenu(leave);
            else DealerQteArt.Draw(new Rect(300, 165, 390, 145), technique);
        } finally {GUI.EndGroup();}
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
        if (inside && SpinReady && game.BeginSpin())
        {
            motion.ConfigureBias(ballKind, sector, tilted);
            motion.SelectColor(favoredColor, selectedRegion);
            motion.Launch();
            if (Guiding) ApplyTrickRisk(3, CasinoCue.Mechanism);
            CasinoSfx.Play(CasinoCue.MarbleRail, .42f);
        }
        return true;
    }

    internal void CancelSpinPress() => spinPressed = false;

    void OpenBetting()
    {
        CancelSpinPress();
        if (game.OpenBetting()){motion.ParkBall();ResetSpinPresentation();}
    }

    void ResolveInspection()
    {
        if (!HasInspection) return;
        game.ResolveInspection();
        if (game.Snapshot.Failure == null) return;
        motion.ClearBall();
        RefundInspectionBets();
        session.RecordRunStrike(forfeitRoulette: true);
    }

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle(GUI.skin.label) { font = UiFont, wordWrap = true, fontSize = 15, richText = false };
        body.normal.textColor = PixelCasinoSkin.Paper;
        title = new GUIStyle(body) { fontSize = 23, fontStyle = FontStyle.Bold };
        accent = new GUIStyle(body) { fontStyle = FontStyle.Bold };
        accent.normal.textColor = PixelCasinoSkin.Mint;
        button = PixelCasinoSkin.Button(15);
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
