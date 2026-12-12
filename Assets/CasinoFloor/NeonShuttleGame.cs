using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

public enum NeonShuttlePhase
{
    Betting,
    BetsLocked,
    Preparing,
    Running,
    Completed,
    Failed,
    Voided
}

internal enum NeonShuttleSkillBlock
{
    None,
    WrongPhase,
    WrongGate,
    Used,
    GateDelayed,
    GateForcedClosed,
    Paused,
    Inspection
}

public sealed class NeonShuttleBet
{
    public string GuestId { get; }
    public int Amount { get; }
    public int? TargetGateNumber { get; }
    public int? CashOutGateNumber { get; private set; }
    public int ReturnChips { get; private set; }

    readonly int openingChips;

    internal NeonShuttleBet(string guestId, int amount, int openingChips, int? targetGateNumber = null)
    {
        GuestId = guestId;
        Amount = amount;
        this.openingChips = openingChips;
        TargetGateNumber = targetGateNumber;
    }

    internal void LockReturn(int gateNumber, int payoutPercent)
    {
        int gross = Amount * payoutPercent / 100;
        CashOutGateNumber = gateNumber;
        // Keep the credited balance within the shared guest session's int range.
        ReturnChips = (int)Math.Min(gross, (long)Amount + int.MaxValue - openingChips);
    }

    internal void CancelReturn()
    {
        CashOutGateNumber = null;
        ReturnChips = 0;
    }
}

public sealed class NeonShuttleGuestResult
{
    public string GuestId { get; }
    public int BetChips { get; }
    public int? TargetGateNumber { get; }
    public int? CashOutGateNumber { get; }
    public int ReturnChips { get; }
    public int NetChips => ReturnChips - BetChips;
    public RoundSettlement Settlement { get; }

    internal NeonShuttleGuestResult(string guestId, NeonShuttleBet bet, bool voided)
    {
        GuestId = guestId;
        BetChips = bet?.Amount ?? 0;
        TargetGateNumber = bet?.TargetGateNumber;
        CashOutGateNumber = bet?.CashOutGateNumber;
        // Voiding releases the stake commitment and cancels any locked return.
        ReturnChips = voided ? BetChips : bet?.ReturnChips ?? 0;
        if (voided) return;

        GuestRoundOutcome outcome = bet == null ? GuestRoundOutcome.DidNotPlay :
            CashOutGateNumber.HasValue ? GuestRoundOutcome.Win : GuestRoundOutcome.Loss;
        Settlement = new RoundSettlement(guestId, outcome, NetChips);
    }
}

public sealed class NeonShuttleGame
{
    public const string AnchorId = "table.neonshuttle";
    public const int GuestCount = 3;
    public const int MinimumBet = 10;
    public const int MaximumBet = 100;
    public const string BetOptionId = "shuttle";
    public const int GateCount = 4;
    public const int StepsPerSecond = 50;
    public const double StepSeconds = 1.0 / StepsPerSecond;
    public const int PreparationTicks = 150;
    public const int CrossingTicks = 165;
    internal const int NaturalPassTick = CrossingTicks + 6;
    internal const int RecoverableCloseTick = CrossingTicks - 6;
    internal const int HardCloseTick = CrossingTicks - DelayTicks;
    public const int DelayTicks = 15;

    static readonly int[] CashOutPercents = { 125, 180, 300, 500 };
    static readonly int[] NaturalPassPercents = { 76, 70, 60, 59 };
    static readonly int[] RecoverablePercents = { 7, 8, 9, 10 };
    static readonly BetContext ShuttleBetContext =
        new BetContext(MinimumBet, new[] { new BetOption(BetOptionId, BetRisk.Standard) });
    const WagerTraits ConservativeTraits = WagerTraits.Cautious | WagerTraits.Miser | WagerTraits.Content;
    const WagerTraits AggressiveTraits = WagerTraits.Gambler | WagerTraits.Greedy | WagerTraits.Bold;

    readonly int[] gateCloseTicks = new int[GateCount];
    readonly List<NeonShuttleBet> bets = new List<NeonShuttleBet>(GuestCount);
    readonly List<string> seatedGuestIds = new List<string>(GuestCount);
    int forcedCloseTick;

    public NeonShuttlePhase Phase { get; private set; } = NeonShuttlePhase.Betting;
    public int CurrentGateNumber { get; private set; }
    public int ClearedGateCount { get; private set; }
    public int PhaseTicks { get; private set; }
    public int? DelayedGateNumber { get; private set; }
    public int? ForcedCloseGateNumber { get; private set; }
    public bool HasUsedForceClose => ForcedCloseGateNumber.HasValue;
    public bool CanForceClose => ForceCloseBlock(CurrentGateNumber) == NeonShuttleSkillBlock.None;
    public IReadOnlyList<NeonShuttleBet> Bets { get; }
    public IReadOnlyList<NeonShuttleGuestResult> Results { get; private set; } = Array.Empty<NeonShuttleGuestResult>();
    public IReadOnlyList<RoundSettlement> Settlements { get; private set; } = Array.Empty<RoundSettlement>();
    public long HouseNetChips { get; private set; }

    public NeonShuttleGame(int seed) : this(SampleGateCloseTicks(seed)) { }

    public NeonShuttleGame(IReadOnlyList<int> gateCloseTicks)
    {
        if (gateCloseTicks == null) throw new ArgumentNullException(nameof(gateCloseTicks));
        if (gateCloseTicks.Count != GateCount)
            throw new ArgumentException("Provide one closing tick per gate.", nameof(gateCloseTicks));

        for (int i = 0; i < GateCount; i++)
        {
            int tick = gateCloseTicks[i];
            if (tick < 0 || tick > int.MaxValue - DelayTicks)
                throw new ArgumentOutOfRangeException(nameof(gateCloseTicks));
            this.gateCloseTicks[i] = tick;
        }

        Bets = bets.AsReadOnly();
    }

    public static decimal GetCashOutMultiplier(int gateNumber)
    {
        if (gateNumber < 1 || gateNumber > GateCount)
            throw new ArgumentOutOfRangeException(nameof(gateNumber));

        return CashOutPercents[gateNumber - 1] / 100m;
    }

    public bool TryPlaceBet(string guestId, int amount, int currentChips)
    {
        if (Phase != NeonShuttlePhase.Betting || bets.Count == GuestCount ||
            string.IsNullOrWhiteSpace(guestId) || amount < MinimumBet || amount > MaximumBet ||
            amount > currentChips || seatedGuestIds.Contains(guestId)) return false;

        bets.Add(new NeonShuttleBet(guestId, amount, currentChips));
        seatedGuestIds.Add(guestId);
        return true;
    }

    public bool TryLockBets()
    {
        if (Phase != NeonShuttlePhase.Betting || bets.Count != GuestCount) return false;
        Phase = NeonShuttlePhase.BetsLocked;
        return true;
    }

    // The caller supplies the guest ID only when that guest has an active rare wish for this table.
    public bool TryLockBets(GuestTableSession table, string rareWishGuestId = null) =>
        table != null && Phase == NeonShuttlePhase.Betting && bets.Count == 0 &&
        TryLockBets(table.GetBetDecisions(ShuttleBetContext), rareWishGuestId);

    internal bool TryLockBets(IReadOnlyList<BetDecision> decisions, string rareWishGuestId = null)
    {
        if (Phase != NeonShuttlePhase.Betting || bets.Count != 0 ||
            decisions.Count == 0 || decisions.Count > GuestCount) return false;

        var roundGuestIds = new List<string>(decisions.Count);
        var roundBets = new List<NeonShuttleBet>(decisions.Count);
        foreach (BetDecision decision in decisions)
        {
            GuestState guest = decision.Guest;
            if (roundGuestIds.Contains(guest.Id)) return false;
            roundGuestIds.Add(guest.Id);
            if (!decision.ShouldBet || guest.HasLeft || guest.Chips < MinimumBet) continue;

            int amount = Math.Min(Math.Min(guest.Chips, MaximumBet), Math.Max(MinimumBet, decision.Amount));
            int target = ChooseTargetGate(guest, amount, rareWishGuestId);
            roundBets.Add(new NeonShuttleBet(guest.Id, amount, guest.Chips, target));
        }

        if (roundBets.Count == 0) return false;
        seatedGuestIds.AddRange(roundGuestIds);
        bets.AddRange(roundBets);
        Phase = NeonShuttlePhase.BetsLocked;
        return true;
    }

    static int ChooseTargetGate(GuestState guest, int amount, string rareWishGuestId)
    {
        if (string.Equals(guest.Id, rareWishGuestId, StringComparison.Ordinal)) return 3;
        if ((guest.WagerTraits & ConservativeTraits) != 0 ||
            guest.BettingWillingness <= 35 || guest.ConsecutiveLosses >= 2) return 1;
        if ((guest.WagerTraits & AggressiveTraits) == 0) return 2;
        return guest.BettingWillingness >= 85 && guest.ConsecutiveLosses == 0 && 4L * amount <= guest.Chips
            ? 4 : 3;
    }

    public bool TryStart()
    {
        if (Phase != NeonShuttlePhase.BetsLocked) return false;
        BeginPreparation();
        return true;
    }

    public bool TryDelayGate(int gateNumber)
    {
        if (DelayBlock(gateNumber) != NeonShuttleSkillBlock.None) return false;

        DelayedGateNumber = gateNumber;
        return true;
    }

    internal NeonShuttleSkillBlock DelayBlock(int gateNumber)
    {
        if (IsGateForcedClosed(gateNumber)) return NeonShuttleSkillBlock.GateForcedClosed;
        if (DelayedGateNumber.HasValue) return NeonShuttleSkillBlock.Used;
        return TargetBlock(gateNumber, NeonShuttlePhase.Preparing);
    }

    internal NeonShuttleSkillBlock ForceCloseBlock(int gateNumber)
    {
        if (HasUsedForceClose) return NeonShuttleSkillBlock.Used;
        if (DelayedGateNumber == gateNumber) return NeonShuttleSkillBlock.GateDelayed;
        return TargetBlock(gateNumber, NeonShuttlePhase.Running);
    }

    NeonShuttleSkillBlock TargetBlock(int gateNumber, NeonShuttlePhase phase)
    {
        if (Phase != phase) return NeonShuttleSkillBlock.WrongPhase;
        return gateNumber == CurrentGateNumber && gateNumber > ClearedGateCount && gateNumber <= GateCount
            ? NeonShuttleSkillBlock.None : NeonShuttleSkillBlock.WrongGate;
    }

    public bool IsGateForcedClosed(int gateNumber) => ForcedCloseGateNumber == gateNumber;

    public bool TryForceClose(int gateNumber)
    {
        if (ForceCloseBlock(gateNumber) != NeonShuttleSkillBlock.None) return false;

        int closeTick = GetEffectiveGateCloseTick(gateNumber);
        // A natural drop may already be visible before the crossing is resolved. Keep it in motion.
        forcedCloseTick = closeTick <= PhaseTicks ? closeTick : CrossingTicks;
        ForcedCloseGateNumber = gateNumber;
        return true;
    }

    public bool TryCashOut(string guestId, int gateNumber)
    {
        // The next gate's preparation is the decision window for the gate just cleared.
        if (Phase != NeonShuttlePhase.Preparing || ClearedGateCount == 0 ||
            gateNumber != ClearedGateCount) return false;

        NeonShuttleBet bet = bets.Find(entry => string.Equals(entry.GuestId, guestId, StringComparison.Ordinal));
        if (bet == null || bet.TargetGateNumber.HasValue || bet.CashOutGateNumber.HasValue) return false;

        bet.LockReturn(gateNumber, CashOutPercents[gateNumber - 1]);
        if (bets.TrueForAll(entry => entry.CashOutGateNumber.HasValue))
            FinishRound(NeonShuttlePhase.Completed);
        return true;
    }

    public bool TryVoid()
    {
        if (Phase != NeonShuttlePhase.BetsLocked && Phase != NeonShuttlePhase.Preparing &&
            Phase != NeonShuttlePhase.Running) return false;

        foreach (NeonShuttleBet bet in bets)
            bet.CancelReturn();
        ForcedCloseGateNumber = null;
        FinishRound(NeonShuttlePhase.Voided);
        return true;
    }

    public void AdvanceStep()
    {
        if (Phase == NeonShuttlePhase.Preparing)
        {
            if (++PhaseTicks == PreparationTicks)
            {
                Phase = NeonShuttlePhase.Running;
                PhaseTicks = 0;
            }
            return;
        }

        if (Phase != NeonShuttlePhase.Running) return;
        if (++PhaseTicks == CrossingTicks) ResolveGate();
    }

    void BeginPreparation()
    {
        CurrentGateNumber++;
        Phase = NeonShuttlePhase.Preparing;
        PhaseTicks = 0;
    }

    void ResolveGate()
    {
        if (CrossingTicks >= GetEffectiveGateCloseTick(CurrentGateNumber))
        {
            FinishRound(NeonShuttlePhase.Failed);
            return;
        }

        ClearedGateCount = CurrentGateNumber;
        int payoutPercent = CashOutPercents[ClearedGateCount - 1];
        foreach (NeonShuttleBet bet in bets)
        {
            if (!bet.CashOutGateNumber.HasValue &&
                (bet.TargetGateNumber == ClearedGateCount || ClearedGateCount == GateCount))
                bet.LockReturn(ClearedGateCount, payoutPercent);
        }

        if (bets.TrueForAll(bet => bet.CashOutGateNumber.HasValue))
            FinishRound(NeonShuttlePhase.Completed);
        else
            BeginPreparation();
    }

    void FinishRound(NeonShuttlePhase phase)
    {
        var results = new List<NeonShuttleGuestResult>(seatedGuestIds.Count);
        var settlements = new List<RoundSettlement>(seatedGuestIds.Count);
        bool voided = phase == NeonShuttlePhase.Voided;
        long houseNet = 0;
        foreach (string guestId in seatedGuestIds)
        {
            NeonShuttleBet bet = bets.Find(entry => string.Equals(entry.GuestId, guestId, StringComparison.Ordinal));
            var result = new NeonShuttleGuestResult(guestId, bet, voided);
            results.Add(result);
            if (result.Settlement != null) settlements.Add(result.Settlement);
            houseNet += result.BetChips - result.ReturnChips;
        }

        Results = results.AsReadOnly();
        Settlements = settlements.AsReadOnly();
        HouseNetChips = houseNet;
        Phase = phase;
    }

    internal int GetEffectiveGateCloseTick(int gateNumber) =>
        IsGateForcedClosed(gateNumber) ? forcedCloseTick :
            gateCloseTicks[gateNumber - 1] + (DelayedGateNumber == gateNumber ? DelayTicks : 0);

    internal static int GetNaturalPassPercent(int gateNumber) => NaturalPassPercents[gateNumber - 1];

    internal static int GetSampleCloseTick(int gateNumber, int roll)
    {
        int naturalPass = NaturalPassPercents[gateNumber - 1];
        return roll < naturalPass ? NaturalPassTick :
            roll < naturalPass + RecoverablePercents[gateNumber - 1] ? RecoverableCloseTick : HardCloseTick;
    }

    static int[] SampleGateCloseTicks(int seed)
    {
        var random = new Random(seed);
        var ticks = new int[GateCount];
        for (int i = 0; i < GateCount; i++)
            ticks[i] = GetSampleCloseTick(i + 1, random.Next(100));
        return ticks;
    }
}
