using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

public enum DuckRacePhase
{
    Betting,
    BetsLocked,
    Racing,
    AwaitingSettlement,
    Settled,
    Voided
}

internal enum DuckRaceSkill { MotorLimiter, SpareCapacitor }

internal sealed class DuckRaceIntervention
{
    internal int DuckNumber { get; }
    internal int EndStep { get; }

    internal DuckRaceIntervention(int duckNumber, int endStep)
    {
        DuckNumber = duckNumber;
        EndStep = endStep;
    }
}

public sealed class DuckRaceBet
{
    public string GuestId { get; }
    public int DuckNumber { get; }
    public int Amount { get; }
    internal int StartingChips { get; }

    internal DuckRaceBet(string guestId, int duckNumber, int amount, int startingChips)
    {
        GuestId = guestId;
        DuckNumber = duckNumber;
        Amount = amount;
        StartingChips = startingChips;
    }

    internal int ChipDeltaFor(int winningDuckNumber)
    {
        // Wagers are held as commitments. A winning balance changes only by the profit.
        return DuckNumber == winningDuckNumber
            ? (int)Math.Min((long)Amount * 5 / 2, int.MaxValue - StartingChips)
            : -Amount;
    }
}

public sealed class DuckRaceGame
{
    public const string AnchorId = "table.duckrace";
    public const int DuckCount = 4;
    public const int StepsPerSecond = 60;
    public const double StepSeconds = 1.0 / StepsPerSecond;
    internal const int MotorLimiterExposure = 36;
    internal const int SpareCapacitorExposure = 28;
    internal const int InspectionThreshold = 65;

    const int BaseSpeedPercent = 100;
    const int NominalStepDistance = 100 * BaseSpeedPercent;
    internal const int FinishDistance = (7 * StepsPerSecond + 5) * NominalStepDistance;
    const int StepsPerPace = StepsPerSecond / 2;
    const int InterventionSteps = 2 * StepsPerSecond;

    readonly Random random;
    readonly int[] tieOrder;
    readonly int[] positions = new int[DuckCount];
    readonly int[] pace = new int[DuckCount];
    readonly int[] stepDistances = new int[DuckCount];
    readonly List<DuckRaceBet> bets = new List<DuckRaceBet>();
    int completedSteps;
    double finalStepFraction;
    DuckRaceIntervention motorLimiter, spareCapacitor;

    public DuckRacePhase Phase { get; private set; } = DuckRacePhase.Betting;
    public double ElapsedSeconds => (completedSteps + finalStepFraction) * StepSeconds;
    public int? WinningDuckNumber { get; private set; }
    public IReadOnlyList<DuckRaceBet> Bets { get; }
    public IReadOnlyList<RoundSettlement> Settlements { get; private set; } = Array.Empty<RoundSettlement>();
    public long HouseNetChips { get; private set; }
    internal int InterventionsLeft => (motorLimiter == null ? 1 : 0) + (spareCapacitor == null ? 1 : 0);

    public DuckRaceGame(int seed)
    {
        random = new Random(seed);
        tieOrder = CreateTieOrder(random);
        Bets = bets.AsReadOnly();
    }

    public bool TryPlaceBet(string guestId, int duckNumber, int amount, int currentChips)
    {
        if (Phase != DuckRacePhase.Betting || string.IsNullOrWhiteSpace(guestId) ||
            duckNumber < 1 || duckNumber > DuckCount || amount <= 0 || amount > currentChips ||
            bets.Exists(bet => string.Equals(bet.GuestId, guestId, StringComparison.Ordinal))) return false;

        bets.Add(new DuckRaceBet(guestId, duckNumber, amount, currentChips));
        return true;
    }

    public bool TryLockBets()
    {
        if (Phase != DuckRacePhase.Betting) return false;
        Phase = DuckRacePhase.BetsLocked;
        return true;
    }

    public bool TryStart()
    {
        if (Phase != DuckRacePhase.BetsLocked) return false;
        Phase = DuckRacePhase.Racing;
        return true;
    }

    internal DuckRaceIntervention GetIntervention(DuckRaceSkill skill) =>
        skill == DuckRaceSkill.MotorLimiter ? motorLimiter : spareCapacitor;

    internal double RemainingSeconds(DuckRaceIntervention intervention) => Phase == DuckRacePhase.Racing
        ? Math.Max(0, intervention.EndStep - completedSteps) * StepSeconds : 0;

    internal bool TryUseSkill(DuckRaceSkill skill, int duckNumber)
    {
        if (Phase != DuckRacePhase.Racing || duckNumber < 1 || duckNumber > DuckCount) return false;

        var intervention = new DuckRaceIntervention(duckNumber, completedSteps + InterventionSteps);
        if (skill == DuckRaceSkill.MotorLimiter && motorLimiter == null) motorLimiter = intervention;
        else if (skill == DuckRaceSkill.SpareCapacitor && spareCapacitor == null) spareCapacitor = intervention;
        else return false;
        return true;
    }

    internal bool TryVoid()
    {
        if (Phase != DuckRacePhase.Racing) return false;
        Phase = DuckRacePhase.Voided;
        return true;
    }

    public double GetProgress(int duckNumber)
    {
        if (duckNumber < 1 || duckNumber > DuckCount)
            throw new ArgumentOutOfRangeException(nameof(duckNumber));

        if (duckNumber == WinningDuckNumber) return 1.0;
        int duck = duckNumber - 1;
        return Math.Min(1.0, (positions[duck] + stepDistances[duck] * finalStepFraction) / FinishDistance);
    }

    public void AdvanceStep()
    {
        if (Phase != DuckRacePhase.Racing) return;

        if (completedSteps % StepsPerPace == 0)
        {
            for (int duck = 0; duck < DuckCount; duck++)
                pace[duck] = random.Next(75, 121);
        }

        for (int duck = 0; duck < DuckCount; duck++)
        {
            int speed = AppliesTo(motorLimiter, duck + 1) ? 80 : BaseSpeedPercent;
            if (AppliesTo(spareCapacitor, duck + 1)) speed = speed * 115 / BaseSpeedPercent;
            stepDistances[duck] = pace[duck] * speed;
        }

        int winner = FindFirstCrossing(positions, stepDistances, tieOrder, out double fraction);
        if (winner >= 0)
        {
            WinningDuckNumber = winner + 1;
            finalStepFraction = fraction;
            Phase = DuckRacePhase.AwaitingSettlement;
            return;
        }

        for (int duck = 0; duck < DuckCount; duck++)
            positions[duck] += stepDistances[duck];
        completedSteps++;
    }

    bool AppliesTo(DuckRaceIntervention intervention, int duckNumber) =>
        intervention != null && intervention.DuckNumber == duckNumber && completedSteps < intervention.EndStep;

    public bool TrySettle()
    {
        if (Phase != DuckRacePhase.AwaitingSettlement) return false;

        var settlements = new List<RoundSettlement>(bets.Count);
        long houseNet = 0;
        foreach (DuckRaceBet bet in bets)
        {
            bool won = bet.DuckNumber == WinningDuckNumber;
            int delta = bet.ChipDeltaFor(WinningDuckNumber.Value);
            settlements.Add(new RoundSettlement(bet.GuestId, won ? GuestRoundOutcome.Win : GuestRoundOutcome.Loss, delta));
            houseNet -= delta;
        }

        Settlements = settlements.AsReadOnly();
        HouseNetChips = houseNet;
        Phase = DuckRacePhase.Settled;
        return true;
    }

    internal static int[] CreateTieOrder(Random random)
    {
        var order = new int[DuckCount];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        for (int i = order.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            int duck = order[i];
            order[i] = order[other];
            order[other] = duck;
        }
        return order;
    }

    internal static int FindFirstCrossing(int[] positions, int[] stepDistances, int[] tieOrder, out double fraction)
    {
        int winner = -1;
        int bestRemaining = 0;
        foreach (int duck in tieOrder)
        {
            int remaining = FinishDistance - positions[duck];
            if (remaining > stepDistances[duck]) continue;

            // Compare crossing fractions exactly. Equal fractions keep the seeded tie order.
            if (winner >= 0 && (long)remaining * stepDistances[winner] >= (long)bestRemaining * stepDistances[duck]) continue;
            winner = duck;
            bestRemaining = remaining;
        }

        fraction = winner < 0 ? 0.0 : (double)bestRemaining / stepDistances[winner];
        return winner;
    }
}
