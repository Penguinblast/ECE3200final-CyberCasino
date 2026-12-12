using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;

internal sealed partial class PinballTable
{
    internal const string PanelId = "pinball";
    const int DecisionUnitsPerTick = 7;
    const int UnitsPerPhysicsStep = 10;

    static readonly BetOption[] Options =
    {
        new BetOption("left", BetRisk.Standard),
        new BetOption("center", BetRisk.Standard),
        new BetOption("right", BetRisk.Standard)
    };

    readonly System.Random random = new System.Random();
    readonly decimal[] alertnessChanges = new decimal[PinballGame.SeatCount];
    CasinoSession session;
    GuestTableSession guests;
    GuestTableSnapshot snapshot;
    PinballGame game;
    PinballBoard board;
    string roundId;
    int roundNumber;
    int decisionUnits;
    double lastDecisionTick;
    Vector2 previousDecisionPosition;
    bool launchRequested, recorded;
    (PinballSkill Skill, PinballSide Side)? skillRequest;

    internal bool IsShowingResult { get; private set; }
    internal bool SkillUsed { get; private set; }
    internal bool HighAlert => HasInspection || snapshot?.Guests.Any(g => g.Alertness >= 75) == true;
    internal bool HasInspection => snapshot?.PendingInspection != null;
    int PurgeCost => session.Run.Value(UpgradeId.EmergencyPurge);
    internal bool CanLeave => !launchRequested && (game == null || game.Phase == PinballPhase.Betting ||
        game.Phase == PinballPhase.BetsLocked || game.Phase == PinballPhase.Voided || recorded);

    Sprite entranceCabinet;

    internal void Open(CasinoSession ledger, Sprite cabinet = null)
    {
        Close();
        entranceCabinet = cabinet;
        session = ledger;
        try
        {
            OpenBetting();
            board = new PinballBoard(PlayBallImpact);
        }
        catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
        {
            Close();
            Debug.LogException(error);
        }
    }

    readonly DealerQte technique = new DealerQte();
    float nextImpactTime;

    void PlayBallImpact(Collision2D collision)
    {
        if (collision.contactCount == 0 || Time.unscaledTime < nextImpactTime) return;
        float speed = Mathf.Abs(Vector2.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
        if (speed < .65f) return;

        nextImpactTime = Time.unscaledTime + .055f;
        bool pin = collision.collider is CircleCollider2D;
        CasinoSfx.Play(pin ? CasinoCue.MarblePin : CasinoCue.MarbleRail,
            Mathf.Lerp(.26f, .73f, Mathf.InverseLerp(.65f, 7f, speed)));
    }
    internal void TickTechnique(float seconds) => technique.Tick(seconds);

    internal void Close()
    {
        technique.Reset();
        board?.Dispose();
        board = null;
        session = null;
        guests = null;
        snapshot = null;
        game = null;
        roundNumber = 0;
        launchRequested = recorded = IsShowingResult = false;
        skillRequest = null;
        SkillUsed = false;
    }

    void OpenBetting()
    {
        if (snapshot == null || snapshot.Failure != null ||
            snapshot.Guests.All(guest => guest.HasLeft || guest.Chips < PinballGame.MinimumBet))
        {
            guests = SeatGuests(random.Next(), session.SeatName(PinballGame.AnchorId));
            snapshot = guests.GetSnapshot();
        }

        selectedTool = null;
        game = TakeBets(guests, snapshot, random);
        roundId = "pinball-" + Guid.NewGuid().ToString("N");
        roundNumber++;
        launchRequested = recorded = IsShowingResult = false;
        skillRequest = null;
        SkillUsed = false;
        Array.Clear(alertnessChanges, 0, alertnessChanges.Length);
    }

    internal static GuestTableSession SeatGuests(int seed, string name = null) => new GuestTableSession(PinballGame.AnchorId,
        RouletteTable.Catalog, PinballGame.SeatCount, Options, seed, name);

    internal static PinballGame TakeBets(GuestTableSession guests, GuestTableSnapshot snapshot, System.Random random)
    {
        var game = new PinballGame();
        var publicBets = new List<PublicBet>(PinballGame.SeatCount);
        foreach (GuestState guest in snapshot.Guests)
        {
            int firstChoice = random.Next(Options.Length);
            var ordered = new BetOption[Options.Length];
            for (int i = 0; i < ordered.Length; i++) ordered[i] = Options[(firstChoice + i) % Options.Length];

            var decision = guests.GetBetDecision(guest.Id, new BetContext(PinballGame.MinimumBet, ordered, publicBets));
            if (!decision.ShouldBet) continue;
            int option = Array.FindIndex(Options, available => available.Id == decision.OptionId);
            if (game.TryPlaceBet(guest.Id, (PinballRegion)option, decision.Amount, guest.Chips))
                publicBets.Add(new PublicBet(guest.Id, decision.OptionId));
        }
        return game;
    }

    internal bool LockBets() => game != null && game.TryLockBets();

    internal bool RequestLaunch()
    {
        if (game?.Phase != PinballPhase.BetsLocked || launchRequested || session.Run.HasOffer ||
            session.RouletteSpinsCompleted != 0) return false;

        launchRequested = true;
        return true;
    }

    internal bool TryUseSkill(PinballSkill skill, PinballSide side)
    {
        if (game?.Phase != PinballPhase.BallInPlay || HasInspection || SkillUsed ||
            (skill != PinballSkill.Deflector && skill != PinballSkill.Magnet) ||
            (side != PinballSide.Left && side != PinballSide.Right)) return false;

        SkillUsed = true;
        skillRequest = (skill, side);
        return true;
    }

    internal static int SkillExposure(PinballSkill skill, CasinoRun run) =>
        Mathf.RoundToInt((skill == PinballSkill.Deflector ? 6 : 3) * run.ExposureMultiplier(skill: true));

    void ActivateSkill(PinballSkill skill, PinballSide side)
    {
        board.StartSkill(skill, side);
        CasinoSfx.Play(skill == PinballSkill.Magnet ? CasinoCue.Magnet : CasinoCue.Switch, .7f);
        guests.ObserveAction(roundId + "-skill", snapshot.Guests.Where(guest => !guest.HasLeft).Select(guest => guest.Id).ToArray(),
            SkillExposure(skill, session.Run));
        RefreshAlertness();
        if (HasInspection) session.NoteInspection();
    }

    void RefreshAlertness()
    {
        var before = snapshot.Guests;
        snapshot = guests.GetSnapshot();
        for (int i = 0; i < before.Count; i++) alertnessChanges[i] = snapshot.Guests[i].Alertness - before[i].Alertness;
    }

    internal bool TryPurgeInspection()
    {
        var inspection = snapshot?.PendingInspection;
        if (inspection == null || !session.SpendCredits(PurgeCost)) return false;

        guests.ResolveInspection(inspection.Id, confirmed: false);
        RefreshAlertness();
        return true;
    }

    internal bool TryConfirmTampering()
    {
        var inspection = snapshot?.PendingInspection;
        if (inspection == null || !game.TryVoid()) return false;

        board.StopBall();
        guests.ResolveInspection(inspection.Id, confirmed: true);
        RefreshAlertness();
        session.RecordRunStrike();
        return true;
    }

    internal void FixedTick(float seconds)
    {
        if (technique.Active) return;
        if (game == null || HasInspection) return;
        if (launchRequested)
        {
            launchRequested = false;
            if (game.TryLaunch())
            {
                board.Launch((float)random.NextDouble());
                nextImpactTime = 0;
                CasinoSfx.Play(CasinoCue.MarbleLaunch, .55f);
                decisionUnits = 0;
                previousDecisionPosition = board.BallPosition;
            }
        }

        if (skillRequest is { } request)
        {
            skillRequest = null;
            ActivateSkill(request.Skill, request.Side);
            // Exposure takes precedence over the slot sensor on this physics step. Keep the local
            // scene unstepped while an inspection is pending so all rigidbody state is preserved.
            if (HasInspection) return;
        }

        if (game.Phase == PinballPhase.BallInPlay) StepFlight(seconds);

        if (game.Phase == PinballPhase.AwaitingSettlement) game.TrySettle();
        if (recorded || game.Phase != PinballPhase.Settled || !session.RecordPinball(roundId, game)) return;

        guests.SettleRound(roundId, game.Settlements);
        snapshot = guests.GetSnapshot();
        recorded = IsShowingResult = true;
    }

    void StepFlight(float seconds)
    {
        // Keep the original physics timestep and run fewer steps while a decision is still available.
        if (!SkillUsed)
        {
            lastDecisionTick = Time.fixedTimeAsDouble;
            decisionUnits += DecisionUnitsPerTick;
            if (decisionUnits < UnitsPerPhysicsStep) return;
            decisionUnits -= UnitsPerPhysicsStep;
            previousDecisionPosition = board.BallPosition;
        }

        board.Step(seconds);
        if (board.LandedSlot is int slot)
        {
            if (game.TryRecordLanding(slot)) CasinoSfx.Play(CasinoCue.MarbleLand, .63f);
        }
        else if (board.Faulted) game.TryVoid();
    }

    Vector2 DisplayedBallPosition()
    {
        if (game.Phase != PinballPhase.BallInPlay || SkillUsed) return board.BallPosition;
        float tickProgress = Mathf.Clamp01((float)((Time.timeAsDouble - lastDecisionTick) / Time.fixedDeltaTime));
        float blend = (decisionUnits + DecisionUnitsPerTick * tickProgress) / UnitsPerPhysicsStep;
        return Vector2.Lerp(previousDecisionPosition, board.BallPosition, blend);
    }

    internal void ShowUpgrades() => IsShowingResult = false;

    internal void ContinueAfterReward()
    {
        if (recorded && !session.Run.HasOffer) OpenBetting();
    }

    internal void RetryVoidedRound()
    {
        if (game?.Phase == PinballPhase.Voided && session.Run.active) OpenBetting();
    }
}
