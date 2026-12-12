using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using static CasinoFeedOverlay;
using static CasinoLanguage;

internal sealed partial class DuckRaceTable
{
    internal const string PanelId = "duckrace";
    internal const float CountdownSeconds = 1.5f;
    const int SeatCount = 2;
    const int MinimumBet = 10;

    static readonly BetOption[] Options = Enumerable.Range(1, DuckRaceGame.DuckCount)
        .Select(duck => new BetOption("duck-" + duck, BetRisk.Standard)).ToArray();
    static readonly Color Ink = PixelCasinoSkin.Ink;
    static readonly Color Slate = PixelCasinoSkin.Slate;
    static readonly Color Rule = PixelCasinoSkin.Rule;
    static readonly Color Paper = PixelCasinoSkin.Paper;
    static readonly Color Mint = PixelCasinoSkin.Mint;
    static readonly Color Gold = PixelCasinoSkin.Gold;

    readonly System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
    readonly decimal[] latestExposure = new decimal[SeatCount];
    CasinoSession session;
    GuestTableSession guests;
    GuestTableSnapshot snapshot;
    DuckRaceGame game;
    string roundId;
    int roundNumber, selectedDuck;
    float countdownRemaining, resultElapsed;
    double accumulatedSeconds;
    bool recorded, inspectionCleared;
    GUIStyle title, body, accent, button;

    internal bool IsShowingResult { get; private set; }
    internal bool CanLeave => game == null || game.Phase == DuckRacePhase.Betting ||
        (game.Phase == DuckRacePhase.BetsLocked && !IsLaunching) || game.Phase == DuckRacePhase.Voided || recorded;
    internal bool IsLaunching => countdownRemaining > 0f;
    internal bool HighAlert => HasInspection || snapshot?.Guests.Any(g => g.Alertness >= 75) == true;
    internal bool HasInspection => snapshot?.PendingInspection != null;
    int PurgeCost => session.Run.Value(UpgradeId.EmergencyPurge);

    internal void Open(CasinoSession ledger)
    {
        Close();
        session = ledger;
        try { OpenBetting(); }
        catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
        {
            Close();
            Debug.LogException(error);
        }
    }

    internal void Close()
    {
        CloseAudio();
        session = null;
        guests = null;
        snapshot = null;
        game = null;
        roundNumber = 0;
        countdownRemaining = 0f;
        IsShowingResult = false;
    }

    void OpenBetting()
    {
        StopRaceSound();
        if (effectsAudio) effectsAudio.Stop();
        if (snapshot == null || snapshot.Guests.All(guest => guest.HasLeft || guest.Chips < MinimumBet))
        {
            guests = new GuestTableSession(DuckRaceGame.AnchorId, RouletteTable.Catalog, SeatCount, Options,
                random.Next(), DuckRaceGame.InspectionThreshold, session.SeatName(DuckRaceGame.AnchorId));
            snapshot = guests.GetSnapshot();
        }

        game = new DuckRaceGame(random.Next());
        roundId = "duckrace-" + Guid.NewGuid().ToString("N");
        roundNumber++;
        accumulatedSeconds = 0;
        selectedDuck = 0;
        countdownRemaining = 0f;
        resultElapsed = 0f;
        recorded = false;
        inspectionCleared = false;
        IsShowingResult = false;
        Array.Clear(latestExposure, 0, latestExposure.Length);

        var publicBets = new List<PublicBet>(SeatCount);
        foreach (GuestState guest in snapshot.Guests)
        {
            int firstChoice = random.Next(Options.Length);
            var ordered = new BetOption[Options.Length];
            for (int i = 0; i < Options.Length; i++) ordered[i] = Options[(firstChoice + i) % Options.Length];

            BetDecision bet = guests.GetBetDecision(guest.Id, new BetContext(MinimumBet, ordered, publicBets));
            if (!bet.ShouldBet) continue;
            int duckIndex = Array.FindIndex(Options, option => option.Id == bet.OptionId);
            if (game.TryPlaceBet(guest.Id, duckIndex + 1, bet.Amount, guest.Chips))
                publicBets.Add(new PublicBet(guest.Id, bet.OptionId));
        }
    }

    internal bool LockBets() => game != null && game.Bets.Count > 0 && game.TryLockBets();

    internal bool StartRace()
    {
        if (game == null || game.Phase != DuckRacePhase.BetsLocked || IsLaunching || session.Run.HasOffer ||
            session.RouletteSpinsCompleted != 0) return false;

        countdownRemaining = CountdownSeconds;
        PlayStartSound();
        return true;
    }

    internal bool TrySelectDuck(int number)
    {
        if (game == null || HasInspection || (!IsLaunching && game.Phase != DuckRacePhase.Racing) ||
            number < 1 || number > DuckRaceGame.DuckCount) return false;
        selectedDuck = number;
        return true;
    }

    internal bool TryUseSkill(DuckRaceSkill skill, int duckNumber)
    {
        if (game == null || HasInspection || !game.TryUseSkill(skill, duckNumber)) return false;

        CasinoSfx.Play(skill == DuckRaceSkill.MotorLimiter ? CasinoCue.Switch : CasinoCue.Mechanism, .62f);
        int baseExposure = skill == DuckRaceSkill.MotorLimiter ? DuckRaceGame.MotorLimiterExposure : DuckRaceGame.SpareCapacitorExposure;
        int exposure = Mathf.RoundToInt(baseExposure * session.Run.ExposureMultiplier(skill: true));
        var before = snapshot.Guests;
        guests.ObserveAction(roundId + "-" + skill, before.Where(guest => !guest.HasLeft).Select(guest => guest.Id).ToArray(), exposure);
        snapshot = guests.GetSnapshot();
        if (HasInspection) session.NoteInspection();
        for (int i = 0; i < before.Count; i++) latestExposure[i] = snapshot.Guests[i].Alertness - before[i].Alertness;
        inspectionCleared = false;
        return true;
    }

    internal bool TryPurgeInspection()
    {
        var inspection = snapshot?.PendingInspection;
        if (inspection == null || !session.SpendCredits(PurgeCost)) return false;

        guests.ResolveInspection(inspection.Id, confirmed: false);
        snapshot = guests.GetSnapshot();
        Array.Clear(latestExposure, 0, latestExposure.Length);
        inspectionCleared = true;
        return true;
    }

    internal bool TryVoidRace()
    {
        if (game == null || !game.TryVoid()) return false;
        StopRaceSound();

        if (HasInspection)
        {
            guests.ResolveInspection(snapshot.PendingInspection.Id, confirmed: true);
            snapshot = guests.GetSnapshot();
        }
        session.RecordRunStrike();
        return true;
    }

    internal void Tick(float seconds)
    {
        if (game == null) return;
        ApplyRaceAudioPause();
        if (HasInspection) return;
        if (recorded)
        {
            if (IsShowingResult) resultElapsed += seconds;
            return;
        }

        if (IsLaunching)
        {
            float countdownStep = Mathf.Min(seconds, countdownRemaining);
            countdownRemaining -= countdownStep;
            if (IsLaunching) return;
            if (game.TryStart())
            {
                CasinoSfx.Play(CasinoCue.RaceStart, .58f);
                StartRaceSound();
            }
            seconds -= countdownStep;
        }

        if (game.Phase == DuckRacePhase.Racing)
        {
            accumulatedSeconds += seconds;
            while (accumulatedSeconds >= DuckRaceGame.StepSeconds && game.Phase == DuckRacePhase.Racing)
            {
                game.AdvanceStep();
                accumulatedSeconds -= DuckRaceGame.StepSeconds;
            }
            if (game.Phase == DuckRacePhase.AwaitingSettlement) game.TrySettle();
        }

        if (game.Phase != DuckRacePhase.Settled || !session.RecordDuckRace(roundId, game)) return;

        guests.SettleRound(roundId, game.Settlements);
        snapshot = guests.GetSnapshot();
        recorded = true;
        IsShowingResult = true;
        PlayWinSound();
        if (!winSound) CasinoSfx.Play(CasinoCue.RaceCheer, .52f);
    }

    internal void ShowUpgrades() => IsShowingResult = false;

    internal void ContinueAfterReward()
    {
        if (recorded && !session.Run.HasOffer) OpenBetting();
    }

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        GUI.BeginGroup(area);
        try
        {
            Fill(new Rect(0, 0, area.width, 2), Gold);
            GUI.Label(new Rect(24, 16, 340, 38), T("Duck Race"), title);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && CanLeave && (session == null || !session.Run.HasOffer);
            bool exit = GUI.Button(new Rect(789, 19, 187, 34), T("Return to lobby"), button);
            GUI.enabled = enabled;
            if (exit) { leave(); return; }

            if (game == null)
            {
                GUI.Label(new Rect(24, 80, 740, 28), T("Guest catalog unavailable. Check the Console."), body);
                return;
            }

            GUI.Label(new Rect(24, 60, 620, 30), Status(), accent);
            DrawStartLights();
            GUI.Label(new Rect(672, 69, 302, 28), F("Round {0}", roundNumber), accent);
            GUI.Label(new Rect(672, 98, 302, 23), T("Win pays 5:2 plus stake"), body);
            for (int number = 1; number <= DuckRaceGame.DuckCount; number++) DrawLane(number, 102 + (number - 1) * 85);
            PixelCasinoSkin.Draw(new Rect(646, 222, 347, 146), "PokerFelt", ScaleMode.StretchToFill);
            DrawGuests();
            if (IsShowingResult) DrawRaceReceipt();
            DrawControls(area.height, leave);
        }
        finally { GUI.EndGroup(); }
    }

    string Status()
    {
        if (IsLaunching) return F("Starting in {0}", StartLightCount);
        if (HasInspection)
        {
            var initiator = snapshot.Guests.First(guest => guest.Id == snapshot.PendingInspection.InitiatorGuestId);
            return F("{0} requests an inspection · race paused", initiator.Name);
        }

        switch (game.Phase)
        {
            case DuckRacePhase.Betting: return T("Guests have placed their wagers");
            case DuckRacePhase.BetsLocked: return T("Wagers locked");
            case DuckRacePhase.Racing:
                if (ShowingGo) return T("Go!");
                return F(inspectionCleared ? "Trace cleared · race resumed · {0:0.0} s" :
                    "Race in progress · {0:0.0} s", game.ElapsedSeconds);
            case DuckRacePhase.Voided: return T(snapshot.Failure != null ?
                "Tampering confirmed · race voided" : "Race voided · one strike");
            default: return F("Duck #{0} wins · {1:0.00} s", game.WinningDuckNumber, game.ElapsedSeconds);
        }
    }

    void DrawLane(int number, float y)
    {
        bool winner = game.WinningDuckNumber == number;
        bool selected = (IsLaunching || game.Phase == DuckRacePhase.Racing) && number == selectedDuck;
        double progress = game.GetProgress(number);
        var lane = new Rect(24, y, 624, 77);
        Fill(lane, winner ? Color.Lerp(Slate, Gold, FinishPulse * .28f) : selected ? Color.Lerp(Slate, Mint, .16f) : Slate);
        Fill(new Rect(24, y, 3, 77), winner ? Gold : selected ? Mint : Rule);
        if (selected) Fill(new Rect(24, y + 76, 624, 1), Mint);
        GUI.Label(new Rect(37, y + 4, 102, 23), F("Lane {0}", number), accent);
        GUI.Label(new Rect(135, y + 4, 171, 23), F("Wagers: {0} chips", game.Bets.Where(bet => bet.DuckNumber == number).Sum(bet => (long)bet.Amount)), body);
        if (game.Phase == DuckRacePhase.Betting)
            GUI.Label(new Rect(544, y + 4, 90, 23), "5 : 2", accent);
        {
            long houseNet = -game.Bets.Sum(bet => (long)bet.ChipDeltaFor(number));
            GUI.Label(new Rect(304, y + 4, 218, 23), F("House if won: {0}", Signed(houseNet)), body);
        }
        if (game.Phase >= DuckRacePhase.Racing && game.Phase != DuckRacePhase.Voided)
        {
            int rank = 1;
            for (int other = 1; other <= DuckRaceGame.DuckCount; other++)
            {
                double otherProgress = game.GetProgress(other);
                if (otherProgress > progress || (other != number && game.WinningDuckNumber == other && otherProgress == progress)) rank++;
            }
            GUI.Label(new Rect(544, y + 4, 90, 23), F("Rank {0}", rank), accent);
        }

        const float trackStart = 58, finish = 609;
        Color checkpoint = winner ? Color.Lerp(Paper, Gold, .6f + FinishPulse * .4f) : Paper;
        var water = new Rect(40, y + 27, 592, 43);
        PixelCasinoSkin.Draw(water, number % 2 == 0 ? "RaceLaneAlternate" : "RaceLane", ScaleMode.StretchToFill);
        Fill(new Rect(trackStart, y + 62, finish - trackStart, 1), Rule);
        Fill(new Rect(trackStart, y + 32, 1, 31), Rule);
        for (int tile = 0; tile < 6; tile++)
            Fill(new Rect(finish + (tile % 2) * 4, y + 34 + tile * 5, 4, 5), checkpoint);

        float x = Mathf.Lerp(trackStart, finish, (float)progress);
        DrawDuck(number, x, y, trackStart, winner);
        GUI.Label(new Rect(x - 14, y + 53, 35, 20), "#" + number, accent);
        if ((IsLaunching || game.Phase == DuckRacePhase.Racing) && !HasInspection && GUI.Button(lane, GUIContent.none, GUIStyle.none))
            TrySelectDuck(number);
    }

    void DrawGuests()
    {
        foreach (GuestState guest in snapshot.Guests)
        {
            float center = 737 + (guest.Seat - 1) * 154;
            var portrait = new Rect(center - 33, 125, 66, 116);
            var actor = guest.Name == session.SeatName(DuckRaceGame.AnchorId)
                ? CasinoCharacterArt.SpriteFor(session.SeatLook) : CasinoCharacterArt.Guest(guest.IdentityId);
            CasinoCharacterArt.DrawPortrait(portrait, actor);
            float alert = Mathf.Clamp01((float)guest.Alertness / 100) * 57;
            Fill(new Rect(portrait.xMax + 5, 141, 5, 57), Rule);
            Fill(new Rect(portrait.xMax + 5, 198 - alert, 5, alert), PixelCasinoSkin.Alert);
            var cash = new Rect(center + 28, 222, 55, 33);
            CasinoChipStack.DrawWallet(new Vector2(cash.x, cash.yMax - 10), guest.Chips, .69f);
            if (cash.Contains(Event.current.mousePosition))
                GUI.Label(new Rect(cash.x, cash.y - 18, cash.width, 20), guest.Chips.ToString(), body);
            if (portrait.Contains(Event.current.mousePosition))
                GUI.Label(new Rect(center - 65, 125, 145, 20), guest.Name, accent);
            var bet = game.Bets.FirstOrDefault(wager => wager.GuestId == guest.Id);
            if (bet == null) continue;
            var wagerPosition = new Vector2(center - 16, 289);
            CasinoChipStack.Draw(wagerPosition, bet.Amount, .78f);
            GUI.Label(new Rect(center - 28, 303, 104, 22), F("Duck #{0}", bet.DuckNumber), accent);
            if (new Rect(wagerPosition.x - 5, wagerPosition.y - 32, 63, 44).Contains(Event.current.mousePosition))
                GUI.Label(new Rect(center - 28, 278, 110, 22), bet.Amount.ToString(), body);
            var settlement = game.Settlements.FirstOrDefault(result => result.GuestId == guest.Id);
            if (settlement != null)
                GUI.Label(new Rect(center - 38, 325, 130, 21), F("Net {0}", Signed(settlement.ChipDelta)), body);
        }

    }

    void DrawControls(float height, Action leave)
    {
        if (IsLaunching || game.Phase == DuckRacePhase.Racing)
        {
            DrawRaceControls(height, leave);
            return;
        }

        var action = new Rect(672, height - 59, 304, 38);
        if (game.Phase == DuckRacePhase.Betting && GUI.Button(action, T("Lock wagers"), CasinoControls.Button(15, CasinoControls.Kind.Primary))) LockBets();
        else if (game.Phase == DuckRacePhase.BetsLocked && GUI.Button(action, T("Start race"), CasinoControls.Button(15, CasinoControls.Kind.Primary))) StartRace();
        else if (IsShowingResult && GUI.Button(action, T("Choose an upgrade"), CasinoControls.Button(15, CasinoControls.Kind.Primary))) ShowUpgrades();
    }

    void DrawRaceControls(float height, Action leave)
    {
        string target = selectedDuck == 0 ? T("Select a lane") : F("Target: duck #{0}", selectedDuck);
        GUI.Label(new Rect(672, 383, 304, 28), target + "  ·  " + F("Interventions left: {0}", game.InterventionsLeft), accent);
        if (!HasInspection && game.Phase == DuckRacePhase.Racing)
        {
            float distance = (float)Enumerable.Range(1, DuckRaceGame.DuckCount).Max(number => game.GetProgress(number));
            GUI.Label(new Rect(300, height - 58, 355, 38), (Chinese ? "领先者距离终点 " : "Leader distance to finish ") +
                (1f - Mathf.Clamp01(distance)).ToString("0%"), accent);
        }
        if (!HasInspection && selectedDuck == 0)
            GUI.Label(new Rect(672, 415, 304, 70), Chinese ? "可直接观看比赛。点击一条赛道可进行干预。" :
                "Watch the race, or click a lane to intervene.", body);
        else if (!HasInspection && !IsLaunching)
        {
            DrawSkill(new Rect(672, 415, 304, 33), DuckRaceSkill.MotorLimiter, "Motor limiter", "−20%");
            DrawSkill(new Rect(672, 454, 304, 33), DuckRaceSkill.SpareCapacitor, "Spare capacitor", "+15%");
        }

        if (!HasInspection)
        {
            if (!IsLaunching && GUI.Button(new Rect(24, height - 59, 265, 38), T("Abort and leave · one strike"), CasinoControls.Button(15, CasinoControls.Kind.Danger)) && TryVoidRace()) leave();
            return;
        }

        bool enabled = GUI.enabled;
        GUI.enabled = enabled && session.Credits >= PurgeCost;
        bool purge = GUI.Button(new Rect(672, height - 59, 148, 38), F("Purge trace ({0} cr)", PurgeCost), button);
        GUI.enabled = enabled;
        if (session.Credits < PurgeCost)
            GUI.Label(new Rect(672, height - 87, 304, 25), T("Not enough credits to purge"), body);
        if (purge) TryPurgeInspection();
        else if (GUI.Button(new Rect(828, height - 59, 148, 38), T("Confirm tampering"), button)) TryVoidRace();
    }

    void DrawSkill(Rect rect, DuckRaceSkill skill, string name, string modifier)
    {
        var used = game.GetIntervention(skill);
        string label = T(name) + "  " + modifier + "  ·  " + F("{0} s", 2);
        int exposure = skill == DuckRaceSkill.MotorLimiter ? DuckRaceGame.MotorLimiterExposure : DuckRaceGame.SpareCapacitorExposure;
        label += (Chinese ? " · 暴露 +" : " · Exposure +") + Mathf.RoundToInt(exposure * session.Run.ExposureMultiplier(skill: true));
        if (used != null)
        {
            double remaining = game.RemainingSeconds(used);
            label = remaining > 0 ? F("{0} · Duck #{1} · {2:0.0} s", T(name), used.DuckNumber, remaining) : F("{0} · Used", T(name));
        }

        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !IsLaunching && !HasInspection && selectedDuck != 0 && used == null;
        bool clicked = GUI.Button(rect, label, button);
        GUI.enabled = enabled;
        if (clicked) TryUseSkill(skill, selectedDuck);
    }

    static string Signed(long value) => value.ToString("+0;-0;0");

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle(GUI.skin.label) { font = UiFont, fontSize = 15 };
        body.normal.textColor = Paper;
        title = new GUIStyle(body) { fontSize = 27, fontStyle = FontStyle.Bold };
        accent = new GUIStyle(body) { fontStyle = FontStyle.Bold };
        accent.normal.textColor = Mint;
        button = PixelCasinoSkin.Button(15);
    }
}
