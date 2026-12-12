using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;

internal sealed partial class NeonShuttleTable
{
    internal const string PanelId = "neonshuttle";
    internal const int DelayExposure = 6;
    internal const int ForceCloseExposure = 9;
    const float ForceCloseResultHold = .24f;
    static readonly BetOption[] Options = { new BetOption(NeonShuttleGame.BetOptionId, BetRisk.Standard) };

    internal enum GateState { Waiting, Open, Closed, Cleared }

    internal sealed class Rider
    {
        internal string Name { get; }
        internal bool IsWishGuest { get; }
        internal int Chips { get; }
        internal decimal Alertness { get; }
        internal int BetChips { get; }
        internal int? TargetGate { get; }
        internal int? CashOutGate { get; }
        internal int ReturnChips { get; }

        internal Rider(GuestState guest, NeonShuttleBet bet, bool isWishGuest)
        {
            Name = guest.Name;
            IsWishGuest = isWishGuest;
            Chips = guest.Chips;
            Alertness = guest.Alertness;
            BetChips = bet?.Amount ?? 0;
            TargetGate = bet?.TargetGateNumber;
            CashOutGate = bet?.CashOutGateNumber;
            ReturnChips = bet?.ReturnChips ?? 0;
        }
    }

    internal sealed class ViewState
    {
        internal NeonShuttlePhase Phase { get; }
        internal int GateNumber { get; }
        internal int ClearedGates { get; }
        internal int PhaseTicks { get; }
        internal int? DelayedGate { get; }
        internal int? ForcedCloseGate { get; }
        internal float CarPosition { get; }
        internal IReadOnlyList<GateState> Gates { get; }
        internal IReadOnlyList<Rider> Riders { get; }
        internal bool Paused { get; }
        internal bool HasInspection { get; }
        internal int PurgeCost { get; }
        internal int Credits { get; }
        internal int Exposure { get; }
        internal int ForceExposure { get; }
        internal long HouseNetChips { get; }
        internal bool Active => Phase == NeonShuttlePhase.Preparing || Phase == NeonShuttlePhase.Running;
        internal double PreparationSeconds => Phase == NeonShuttlePhase.Preparing
            ? (NeonShuttleGame.PreparationTicks - PhaseTicks) * NeonShuttleGame.StepSeconds : 0;
        internal decimal Multiplier => ClearedGates == 0 ? 1m : NeonShuttleGame.GetCashOutMultiplier(ClearedGates);
        internal int? NaturalPassPercent => Active || Phase == NeonShuttlePhase.BetsLocked || ForcedCloseGate.HasValue
            ? NeonShuttleGame.GetNaturalPassPercent(Math.Max(1, GateNumber)) : (int?)null;

        internal ViewState(NeonShuttleTable table)
        {
            var game = table.game;
            Phase = game.Phase;
            GateNumber = game.CurrentGateNumber;
            ClearedGates = game.ClearedGateCount;
            PhaseTicks = game.PhaseTicks;
            DelayedGate = game.DelayedGateNumber;
            ForcedCloseGate = game.ForcedCloseGateNumber;
            HasInspection = table.guestSnapshot.PendingInspection != null;
            Paused = table.paused;
            Credits = table.session.Credits;
            PurgeCost = table.session.Run.Value(UpgradeId.EmergencyPurge);
            Exposure = table.SkillExposure(DelayExposure);
            ForceExposure = table.SkillExposure(ForceCloseExposure);
            HouseNetChips = game.HouseNetChips;
            Riders = Array.AsReadOnly(table.guestSnapshot.Guests.Select(guest =>
                new Rider(guest, game.Bets.FirstOrDefault(bet => bet.GuestId == guest.Id),
                    guest.Id == table.wishGuestId)).ToArray());

            if (Phase == NeonShuttlePhase.Voided)
            {
                CarPosition = table.State.CarPosition;
                Gates = table.State.Gates;
                return;
            }

            var gates = new GateState[NeonShuttleGame.GateCount];
            for (int i = 0; i < gates.Length; i++) gates[i] = table.GateAt(i + 1);
            CarPosition = ClearedGates;
            if (Phase == NeonShuttlePhase.Running || Phase == NeonShuttlePhase.Failed)
            {
                float progress = (float)PhaseTicks / NeonShuttleGame.CrossingTicks;
                // Never brake on a future close. Stop no earlier than the last visible approach tick.
                if (gates[GateNumber - 1] == GateState.Closed)
                {
                    float lastOpen = (game.GetEffectiveGateCloseTick(GateNumber) - 1f) / NeonShuttleGame.CrossingTicks;
                    progress = Mathf.Min(progress, Mathf.Max(.82f, lastOpen));
                }
                CarPosition += progress;
            }
            Gates = Array.AsReadOnly(gates);
        }
    }

    readonly System.Random random = new System.Random();
    CasinoSession session;
    GuestTableSession guests;
    NeonShuttleGame game;
    string roundId, wishGuestId;
    GuestTableSnapshot guestSnapshot;
    double accumulatedSeconds;
    bool lockRequested, startRequested, pauseRequested, paused, recorded, upgradesRequested;
    int? delayRequest;
    (Guid Id, bool Confirmed)? inspectionRequest;

    internal ViewState State { get; private set; }
    internal bool IsShowingResult { get; private set; }
    internal bool HighAlert => HasInspection || State?.Riders.Any(g => g.Alertness >= 75) == true;
    internal bool HasInspection => State?.HasInspection == true;
    internal bool CanLeave => State == null || State.Phase == NeonShuttlePhase.Voided || recorded ||
        (State.Phase == NeonShuttlePhase.Betting && !lockRequested);
    int SkillExposure(int baseExposure) => Mathf.RoundToInt(baseExposure * session.Run.ExposureMultiplier(skill: true));

    internal NeonShuttleTable() { }

    internal NeonShuttleTable(CasinoSession session, GuestTableSession guests, NeonShuttleGame game,
        string rareWishGuestId = null)
    {
        this.session = session;
        this.guests = guests;
        PrepareRound(game);
        wishGuestId = rareWishGuestId;
        game.TryLockBets(guests, rareWishGuestId);
        Publish();
    }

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
        foreach (var motion in motions) motion.ClearForceClose();
        session = null;
        guests = null;
        game = null;
        guestSnapshot = null;
        State = null;
        IsShowingResult = false;
    }

    void OpenBetting()
    {
        bool hasWish = session.Tracks(NeonShuttleGame.AnchorId);
        string seatName = session.SeatName(NeonShuttleGame.AnchorId);
        if (guestSnapshot == null || guestSnapshot.Failure != null ||
            guestSnapshot.Guests.All(guest => !CanWager(guest)) ||
            (hasWish && !guestSnapshot.Guests.Any(guest => guest.Name == seatName && CanWager(guest))))
        {
            guests = new GuestTableSession(NeonShuttleGame.AnchorId, RouletteTable.Catalog, NeonShuttleGame.GuestCount,
                Options, random.Next(), seatName);
        }
        PrepareRound(new NeonShuttleGame(random.Next()));
        if (hasWish) wishGuestId = guestSnapshot.Guests.FirstOrDefault(guest => guest.Name == seatName)?.Id;
        Publish();
    }

    static bool CanWager(GuestState guest) => !guest.HasLeft && guest.Chips >= NeonShuttleGame.MinimumBet;

    void PrepareRound(NeonShuttleGame round)
    {
        StopRoundAudio();
        foreach (var motion in motions) motion.Reset();
        feedback = default;
        riderFold = 0;
        citySeconds = 0;
        CameraView = Overview;
        game = round;
        roundId = NeonShuttleGame.AnchorId + "-" + Guid.NewGuid().ToString("N");
        wishGuestId = null;
        accumulatedSeconds = 0;
        lockRequested = startRequested = pauseRequested = paused = recorded = upgradesRequested = IsShowingResult = false;
        delayRequest = null;
        inspectionRequest = null;
        RefreshGuests();
    }

    internal bool RequestLockBets()
    {
        if (State?.Phase != NeonShuttlePhase.Betting || lockRequested || session.Run.HasOffer ||
            session.RouletteSpinsCompleted != 0) return false;

        lockRequested = true;
        return true;
    }

    internal bool RequestStart()
    {
        if (State?.Phase != NeonShuttlePhase.BetsLocked || startRequested ||
            session.Run.HasOffer || session.RouletteSpinsCompleted != 0) return false;
        startRequested = true;
        return true;
    }

    internal bool RequestDelay(int gateNumber)
    {
        if (delayRequest.HasValue || GetDelayBlock(gateNumber) != NeonShuttleSkillBlock.None) return false;

        delayRequest = gateNumber;
        return true;
    }

    internal NeonShuttleSkillBlock GetDelayBlock(int gateNumber) => SkillBlock(game?.DelayBlock(gateNumber));
    internal NeonShuttleSkillBlock GetForceCloseBlock(int gateNumber) => SkillBlock(game?.ForceCloseBlock(gateNumber));

    NeonShuttleSkillBlock SkillBlock(NeonShuttleSkillBlock? block)
    {
        if (guestSnapshot?.PendingInspection != null) return NeonShuttleSkillBlock.Inspection;
        if (paused || pauseRequested || audioSuspended) return NeonShuttleSkillBlock.Paused;
        return block ?? NeonShuttleSkillBlock.WrongPhase;
    }

    internal bool RequestForceClose(int gateNumber)
    {
        if (GetForceCloseBlock(gateNumber) != NeonShuttleSkillBlock.None || !game.TryForceClose(gateNumber)) return false;

        Motion(gateNumber).LockClose();
        bool inspection = ObserveIntervention("force-close", ForceCloseExposure);
        PlayCue(Cue.ForceActivate);
        PlayCue(Cue.ForceLock);
        if (inspection) accumulatedSeconds = 0;
        else PlayForceWarningIfDue();
        Publish();
        return true;
    }

    internal bool RequestPause()
    {
        if (pauseRequested || audioSuspended || State?.HasInspection != false || !State.Active) return false;
        pauseRequested = true;
        return true;
    }

    internal bool RequestInspectionResolution(bool confirmed)
    {
        var inspection = guestSnapshot.PendingInspection;
        if (inspection == null || inspectionRequest.HasValue ||
            (!confirmed && State.Credits < State.PurgeCost)) return false;

        inspectionRequest = (inspection.Id, confirmed);
        return true;
    }

    internal bool RequestUpgrades()
    {
        if (!IsShowingResult || !session.Run.HasOffer || upgradesRequested) return false;

        upgradesRequested = true;
        return true;
    }

    internal void ContinueAfterReward()
    {
        if (recorded && !session.Run.HasOffer) OpenBetting();
    }

    internal void Tick(double seconds)
    {
        if (game == null) return;
        TickRound(seconds);
        UpdateTrackView();
        UpdateMotor();
    }

    void TickRound(double seconds)
    {
        if (upgradesRequested)
        {
            upgradesRequested = false;
            IsShowingResult = false;
            return;
        }
        if (lockRequested)
        {
            lockRequested = false;
            LockBets();
            Publish();
            return;
        }
        if (inspectionRequest is { } resolution)
        {
            inspectionRequest = null;
            ResolveInspection(resolution.Id, resolution.Confirmed);
            Publish();
            return;
        }
        if (pauseRequested)
        {
            pauseRequested = false;
            paused = !paused;
            ApplyAudioPause();
            Publish();
            return;
        }
        if (paused || State.HasInspection) return;
        if (startRequested)
        {
            startRequested = false;
            game.TryStart();
            Publish();
            return;
        }
        // Presentation follows the same pause and inspection guards as simulation.
        riderFold = Mathf.MoveTowards(riderFold, State.Phase == NeonShuttlePhase.Running ? 1f : 0f,
            Mathf.Max(0f, (float)seconds) / RiderTransitionSeconds);
        if (!State.Active)
        {
            citySeconds += Math.Max(0, seconds);
            AdvanceGates(Mathf.Max(0, (float)seconds));
            if (TryPostResult()) Publish();
            return;
        }

        accumulatedSeconds += seconds;
        if (accumulatedSeconds + 1e-9 < NeonShuttleGame.StepSeconds) return;
        while (accumulatedSeconds + 1e-9 >= NeonShuttleGame.StepSeconds)
        {
            accumulatedSeconds = Math.Max(0, accumulatedSeconds - NeonShuttleGame.StepSeconds);
            ApplyDelay();
            if (guestSnapshot.PendingInspection != null)
            {
                // The interrupted frame cannot advance any more of the simulation clock.
                accumulatedSeconds = 0;
                break;
            }

            NeonShuttlePhase previousPhase = game.Phase;
            int clearedGates = game.ClearedGateCount;
            citySeconds += NeonShuttleGame.StepSeconds;
            AdvanceGates((float)NeonShuttleGame.StepSeconds);
            game.AdvanceStep();
            SyncGates();
            if (game.ClearedGateCount > clearedGates)
            {
                feedback.Passed = game.ClearedGateCount;
                feedback.PassAge = 0;
            }
            PlayStepAudio(previousPhase, clearedGates);
            if (game.Phase == NeonShuttlePhase.Failed) TryCrash();
            if (game.Phase == NeonShuttlePhase.Completed || game.Phase == NeonShuttlePhase.Failed)
            {
                TryPostResult();
                break;
            }
        }
        Publish();
    }

    void LockBets()
    {
        game.TryLockBets(guests, session.HasRareWishAt(NeonShuttleGame.AnchorId) ? wishGuestId : null);
        RefreshGuests();
    }

    bool TryPostResult()
    {
        if (recorded || (game.Phase != NeonShuttlePhase.Completed && game.Phase != NeonShuttlePhase.Failed)) return false;
        // A reward overlay can suspend this table. Let the forced drop and impact play first.
        if (game.IsGateForcedClosed(game.CurrentGateNumber) &&
            (!feedback.Hit || feedback.CrashAge < ForceCloseResultHold)) return false;
        if (!session.IsPractice && !session.HasRecordedRound(roundId) &&
            !session.RecordNeonShuttle(roundId, game, wishGuestId)) return false;

        guests.SettleRound(roundId, game.Settlements);
        recorded = true;
        IsShowingResult = !session.IsPractice;
        RefreshGuests();
        return true;
    }

    void ApplyDelay()
    {
        if (!delayRequest.HasValue) return;
        int gate = delayRequest.Value;
        delayRequest = null;
        if (!game.TryDelayGate(gate)) return;
        Motion(gate).Delay();

        if (!ObserveIntervention("delay", DelayExposure))
        {
            PlayCue(Cue.Delay);
            PlayCue(Cue.Interference);
        }
    }

    bool ObserveIntervention(string action, int baseExposure)
    {
        var observers = guestSnapshot.Guests.Where(guest => !guest.HasLeft).Select(guest => guest.Id).ToArray();
        var observation = guests.ObserveAction(roundId + "-" + action, observers, SkillExposure(baseExposure));
        if (observation.NewInspection != null)
        {
            session.NoteInspection();
            PlayCue(Cue.Inspection);
        }
        RefreshGuests();
        return observation.NewInspection != null;
    }

    void ResolveInspection(Guid id, bool confirmed)
    {
        if (guestSnapshot.PendingInspection?.Id != id) return;
        if (confirmed ? !game.TryVoid() : !session.SpendCredits(State.PurgeCost)) return;

        guests.ResolveInspection(id, confirmed);
        if (confirmed)
        {
            foreach (var motion in motions) motion.ClearForceClose();
            StopMotor();
            session.RecordRunStrike();
            PlayCue(Cue.Void);
        }
        else
        {
            PlayCue(Cue.Purge);
            if (game.IsGateForcedClosed(game.CurrentGateNumber)) PlayForceWarningIfDue();
        }
        RefreshGuests();
    }

    void RefreshGuests() => guestSnapshot = guests.GetSnapshot();
    GateState GateAt(int number)
    {
        if (number <= game.ClearedGateCount) return GateState.Cleared;
        if (number != game.CurrentGateNumber) return GateState.Waiting;
        if (game.Phase == NeonShuttlePhase.Preparing) return GateState.Open;
        if (game.Phase != NeonShuttlePhase.Running && game.Phase != NeonShuttlePhase.Failed)
            return GateState.Waiting;
        return game.PhaseTicks >= game.GetEffectiveGateCloseTick(number) ? GateState.Closed : GateState.Open;
    }

    // Deliver only revealed states, including transitions inside a multi-step frame.
    void SyncGates()
    {
        if (game.Phase == NeonShuttlePhase.Voided) return;
        for (int i = 0; i < motions.Length; i++)
        {
            bool approaching = game.Phase == NeonShuttlePhase.Running && game.CurrentGateNumber == i + 1;
            var next = GateAt(i + 1);
            if (next == GateState.Closed && motions[i].State != next) BeginSlide(i + 1);
            motions[i].Set(next, approaching);
        }
    }

    void Publish()
    {
        SyncGates();
        State = new ViewState(this);
    }
}
