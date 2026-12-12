using System;
using System.Collections.Generic;

internal enum SlotMachineSkill { None, PayoutSkim, PlantGuests }

[Serializable]
internal struct SlotMachineSkillTuning
{
    public int credits;
    public int exposure;
    public float cooldownSeconds;

    internal SlotMachineSkillTuning(int credits, int exposure, float cooldownSeconds)
    {
        this.credits = credits;
        this.exposure = exposure;
        this.cooldownSeconds = cooldownSeconds;
    }

    internal bool IsValid => credits >= 0 && exposure >= 0 && exposure <= SlotMachineGame.ExposureLimit &&
        cooldownSeconds >= 0 && !float.IsInfinity(cooldownSeconds);
}

[Serializable]
internal sealed class SlotMachineSkillSettings
{
    public SlotMachineSkillTuning payoutSkim = new SlotMachineSkillTuning(3, 40, 35);
    public SlotMachineSkillTuning plantGuests = new SlotMachineSkillTuning(2, 30, 30);

    internal SlotMachineSkillTuning For(SlotMachineSkill skill) =>
        skill == SlotMachineSkill.PayoutSkim ? payoutSkim : plantGuests;
}

public readonly struct SlotMachineSpin
{
    public int WagerChips => SlotMachineGame.WagerChips;
    public int PayoutMultiplier { get; }
    public int PayoutChips => WagerChips * PayoutMultiplier;
    public int HouseNetChips => WagerChips - PayoutChips;

    internal SlotMachineSpin(int payoutMultiplier)
    {
        PayoutMultiplier = payoutMultiplier;
    }
}

public sealed class SlotMachineGame
{
    public const string AnchorId = "table.slots";
    public const int MinHouseEdgePercent = 5;
    public const int MaxHouseEdgePercent = 30;
    public const int DefaultHouseEdgePercent = 10;
    public const int WagerChips = 2;
    internal const int ExposureLimit = 100;
    const int PayoutSkimPoints = 4;
    const double PlantedTrafficMultiplier = 1.25;
    const double EffectDuration = 20;
    const double InspectionDuration = 15;

    const double TrafficRecoveryPerSecond = 0.20;
    const double SpinThresholdTolerance = 1e-9;
    const double ProfitWindowSeconds = 30;
    const int RecentPayoutLimit = 5;

    static readonly int[] PayoutMultipliers = { 0, 1, 2, 5, 10 };
    readonly List<TimedSpin> history = new List<TimedSpin>();
    readonly int seed;
    readonly Random random;
    int spinsSettled;
    double operatingSeconds;
    double payoutSkimCooldown, plantGuestsCooldown;

    [Serializable]
    internal sealed class Snapshot
    {
        public int seed;
        public int spinsSettled;
        public int houseEdgePercent;
        public double traffic;
        public double betProgress;
        public double operatingSeconds;
        public TimedSpin[] history;
        public SlotMachineSkill activeSkill;
        public double effectSecondsRemaining;
        public double payoutSkimCooldown;
        public double plantGuestsCooldown;
        public int exposure;
        public double inspectionSecondsRemaining;
    }

    [Serializable]
    internal struct TimedSpin
    {
        public double time;
        public int multiplier;
    }

    public int HouseEdgePercent { get; private set; } = DefaultHouseEdgePercent;
    public int EffectiveHouseEdgePercent => ActiveSkill == SlotMachineSkill.PayoutSkim
        ? Math.Min(MaxHouseEdgePercent, HouseEdgePercent + PayoutSkimPoints) : HouseEdgePercent;
    public double ExpectedReturnRate => 1 - EffectiveHouseEdgePercent / 100.0;
    public double TargetTraffic => Math.Min(1, GetTargetTraffic(EffectiveHouseEdgePercent) *
        (ActiveSkill == SlotMachineSkill.PlantGuests ? PlantedTrafficMultiplier : 1));
    public double CurrentTraffic { get; private set; }
    public double BetProgress { get; private set; }
    public double ExpectedNetChipsPerSecond => IsInspecting ? 0 : WagerChips * CurrentTraffic * EffectiveHouseEdgePercent / 100.0;
    public int RecentNetChips { get; private set; }
    public int RecentPayoutCount => Math.Min(history.Count, RecentPayoutLimit);
    internal SlotMachineSkill ActiveSkill { get; private set; }
    internal double EffectSecondsRemaining { get; private set; }
    internal int Exposure { get; private set; }
    internal double InspectionSecondsRemaining { get; private set; }
    internal bool IsInspecting => InspectionSecondsRemaining > 0;

    public SlotMachineSpin GetRecentPayout(int index)
    {
        if (index < 0 || index >= RecentPayoutCount) throw new ArgumentOutOfRangeException(nameof(index));
        return new SlotMachineSpin(history[history.Count - 1 - index].multiplier);
    }

    public SlotMachineGame(int seed)
    {
        this.seed = seed;
        random = new Random(seed);
        CurrentTraffic = TargetTraffic;
    }

    internal SlotMachineGame(Snapshot saved) : this(saved?.seed ?? Guid.NewGuid().GetHashCode())
    {
        if (saved == null || !TrySetHouseEdge(saved.houseEdgePercent)) return;

        if (IsSkill(saved.activeSkill) && saved.effectSecondsRemaining > 0 && saved.effectSecondsRemaining <= EffectDuration)
        {
            ActiveSkill = saved.activeSkill;
            EffectSecondsRemaining = saved.effectSecondsRemaining;
        }
        payoutSkimCooldown = ValidTimer(saved.payoutSkimCooldown);
        plantGuestsCooldown = ValidTimer(saved.plantGuestsCooldown);
        InspectionSecondsRemaining = Math.Min(InspectionDuration, ValidTimer(saved.inspectionSecondsRemaining));
        Exposure = IsInspecting ? ExposureLimit : Math.Max(0, Math.Min(ExposureLimit - 1, saved.exposure));

        if (!(saved.traffic >= 0 && saved.traffic <= TargetTraffic &&
            saved.betProgress >= 0 && saved.betProgress < 1) || saved.spinsSettled < 0)
        {
            CurrentTraffic = TargetTraffic;
            return;
        }

        CurrentTraffic = saved.traffic;
        BetProgress = saved.betProgress;
        spinsSettled = saved.spinsSettled;
        if (saved.operatingSeconds >= 0 && !double.IsInfinity(saved.operatingSeconds))
        {
            operatingSeconds = saved.operatingSeconds;
            if (saved.history != null)
            {
                foreach (TimedSpin spin in saved.history)
                    if (spin.time >= 0 && spin.time <= operatingSeconds && Array.IndexOf(PayoutMultipliers, spin.multiplier) >= 0)
                        history.Add(spin);
                UpdateRecentNet();
            }
        }
        // Restore the RNG position without replaying or paying any settled bets.
        for (int i = 0; i < spinsSettled; i++) random.Next(100);
    }

    internal Snapshot Capture() => new Snapshot
    {
        seed = seed,
        spinsSettled = spinsSettled,
        houseEdgePercent = HouseEdgePercent,
        traffic = CurrentTraffic,
        betProgress = BetProgress,
        operatingSeconds = operatingSeconds,
        history = history.ToArray(),
        activeSkill = ActiveSkill,
        effectSecondsRemaining = EffectSecondsRemaining,
        payoutSkimCooldown = payoutSkimCooldown,
        plantGuestsCooldown = plantGuestsCooldown,
        exposure = Exposure,
        inspectionSecondsRemaining = InspectionSecondsRemaining
    };

    public bool TrySetHouseEdge(int percent)
    {
        if (percent < MinHouseEdgePercent || percent > MaxHouseEdgePercent) return false;

        HouseEdgePercent = percent;
        CurrentTraffic = Math.Min(CurrentTraffic, TargetTraffic);
        return true;
    }

    public int GetPayoutChancePercent(int multiplier)
    {
        switch (multiplier)
        {
            case 0: return 43 + EffectiveHouseEdgePercent;
            case 1: return 37 - EffectiveHouseEdgePercent;
            case 2: return 14;
            case 5: return 5;
            case 10: return 1;
            default: throw new ArgumentOutOfRangeException(nameof(multiplier));
        }
    }

    static bool IsSkill(SlotMachineSkill skill) => skill == SlotMachineSkill.PayoutSkim || skill == SlotMachineSkill.PlantGuests;

    static double ValidTimer(double seconds) => seconds >= 0 && !double.IsInfinity(seconds) ? seconds : 0;

    internal double Cooldown(SlotMachineSkill skill) => skill == SlotMachineSkill.PayoutSkim ? payoutSkimCooldown : plantGuestsCooldown;

    internal bool CanActivate(SlotMachineSkill skill, SlotMachineSkillTuning tuning) =>
        IsSkill(skill) && tuning.IsValid && !IsInspecting && ActiveSkill == SlotMachineSkill.None &&
        HouseEdgePercent < MaxHouseEdgePercent && Cooldown(skill) == 0;

    internal bool TryActivate(SlotMachineSkill skill, SlotMachineSkillTuning tuning)
    {
        if (!CanActivate(skill, tuning)) return false;

        ActiveSkill = skill;
        EffectSecondsRemaining = EffectDuration;
        if (skill == SlotMachineSkill.PayoutSkim) payoutSkimCooldown = tuning.cooldownSeconds;
        else plantGuestsCooldown = tuning.cooldownSeconds;
        CurrentTraffic = Math.Min(CurrentTraffic, TargetTraffic);
        Exposure = Math.Min(ExposureLimit, Exposure + tuning.exposure);
        if (Exposure == ExposureLimit) InspectionSecondsRemaining = InspectionDuration;
        return true;
    }

    public IReadOnlyList<SlotMachineSpin> Tick(double elapsedSeconds)
    {
        if (elapsedSeconds <= 0 || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds))
            return Array.Empty<SlotMachineSpin>();

        if (IsInspecting)
        {
            double stopped = Math.Min(elapsedSeconds, InspectionSecondsRemaining);
            InspectionSecondsRemaining -= stopped;
            elapsedSeconds -= stopped;
            if (!IsInspecting) Exposure = 0;
            if (elapsedSeconds == 0) return Array.Empty<SlotMachineSpin>();
        }

        if (ActiveSkill == SlotMachineSkill.None) return TickOperating(elapsedSeconds);

        double withSkill = Math.Min(EffectSecondsRemaining, elapsedSeconds);
        var activeSpins = TickOperating(withSkill);
        EffectSecondsRemaining -= withSkill;
        if (EffectSecondsRemaining > 0) return activeSpins;

        ActiveSkill = SlotMachineSkill.None;
        CurrentTraffic = Math.Min(CurrentTraffic, TargetTraffic);
        if (withSkill == elapsedSeconds) return activeSpins;
        var baselineSpins = TickOperating(elapsedSeconds - withSkill);
        if (activeSpins.Count == 0) return baselineSpins;
        if (baselineSpins.Count == 0) return activeSpins;

        var combined = new List<SlotMachineSpin>(activeSpins);
        combined.AddRange(baselineSpins);
        return combined;
    }

    IReadOnlyList<SlotMachineSpin> TickOperating(double elapsedSeconds)
    {
        payoutSkimCooldown = Math.Max(0, payoutSkimCooldown - elapsedSeconds);
        plantGuestsCooldown = Math.Max(0, plantGuestsCooldown - elapsedSeconds);
        double target = TargetTraffic;
        double startingTraffic = CurrentTraffic;
        double secondsRecovering = Math.Min(elapsedSeconds, (target - startingTraffic) / TrafficRecoveryPerSecond);
        double endingTraffic = Math.Min(target, startingTraffic + secondsRecovering * TrafficRecoveryPerSecond);

        // Integrate the linear recovery and the steady period. One full traffic-second earns one bet.
        double recoveryProgress = (startingTraffic + endingTraffic) * 0.5 * secondsRecovering;
        double startingProgress = BetProgress;
        double totalProgress = startingProgress + recoveryProgress + target * (elapsedSeconds - secondsRecovering);
        int spinCount = checked((int)Math.Floor(totalProgress + SpinThresholdTolerance));
        CurrentTraffic = endingTraffic;
        BetProgress = Math.Max(0, totalProgress - spinCount);

        var spins = spinCount == 0 ? Array.Empty<SlotMachineSpin>() : new SlotMachineSpin[spinCount];
        double endTime = operatingSeconds + elapsedSeconds;
        for (int i = 0; i < spins.Length; i++)
        {
            int multiplier = RollPayoutMultiplier();
            spins[i] = new SlotMachineSpin(multiplier);
            double needed = i + 1 - startingProgress;
            // Invert the integrated traffic to timestamp the spin within the frame.
            double offset = needed <= recoveryProgress
                ? 2 * needed / (startingTraffic + Math.Sqrt(startingTraffic * startingTraffic + 2 * TrafficRecoveryPerSecond * needed))
                : secondsRecovering + (needed - recoveryProgress) / target;
            double time = Math.Min(endTime, operatingSeconds + offset);
            if (time > endTime - ProfitWindowSeconds || spinCount - i <= RecentPayoutLimit)
                history.Add(new TimedSpin { time = time, multiplier = multiplier });
        }
        spinsSettled += spinCount;
        operatingSeconds = endTime;
        UpdateRecentNet();
        return spins;
    }

    void UpdateRecentNet()
    {
        double cutoff = operatingSeconds - ProfitWindowSeconds;
        int firstRecent = 0;
        while (firstRecent < history.Count && history[firstRecent].time <= cutoff) firstRecent++;
        int remove = Math.Min(firstRecent, history.Count - RecentPayoutCount);
        if (remove > 0) history.RemoveRange(0, remove);

        RecentNetChips = 0;
        for (int i = firstRecent - remove; i < history.Count; i++)
            RecentNetChips += new SlotMachineSpin(history[i].multiplier).HouseNetChips;
    }

    static double GetTargetTraffic(int houseEdgePercent)
    {
        double relativeEdge = houseEdgePercent / (double)MaxHouseEdgePercent;
        return Math.Max(0, 1 - relativeEdge * relativeEdge);
    }

    int RollPayoutMultiplier()
    {
        int roll = random.Next(100);
        foreach (int multiplier in PayoutMultipliers)
        {
            roll -= GetPayoutChancePercent(multiplier);
            if (roll < 0) return multiplier;
        }

        throw new InvalidOperationException("Slot payout probabilities must total 100 percent.");
    }
}

// A free manual pull has its own clock and never consumes a guest spin or its RNG.
[Serializable]
internal sealed class SlotLever
{
    internal const int Prize = 300;
    internal const int Odds = 60;
    internal const float Celebration = 2.8f;
    internal static float StopAt(int reel) => 1.25f + .48f * reel;

    // Unity persists these fields with the ledger, including an unfinished pull.
    public int left, middle = 1, right = 2;
    public float elapsed, confetti;
    public bool spinning;
    internal bool Busy => spinning || confetti > 0;
    internal int Symbol(int reel) => reel == 0 ? left : reel == 1 ? middle : right;
    internal int Stopped => !spinning ? 3 : elapsed < StopAt(0) ? 0 : elapsed < StopAt(1) ? 1 : 2;

    internal bool Pull(Random random)
    {
        if (Busy) return false;
        elapsed = 0;
        spinning = true;
        left = random.Next(3);
        if (random.Next(Odds) == 0) middle = right = left;
        else
        {
            // Each of the eight non-matching pairs has equal probability.
            int pair = random.Next(8) + 1;
            middle = (left + pair / 3) % 3;
            right = (left + pair % 3) % 3;
        }
        return true;
    }

    internal int Tick(float dt)
    {
        if (!(dt > 0) || float.IsInfinity(dt)) return 0;
        confetti = Math.Max(0, confetti - dt);
        if (!spinning) return 0;
        elapsed += dt;
        if (elapsed < StopAt(2)) return 0;
        spinning = false;
        if (left != middle || left != right) return 0;
        confetti = Celebration;
        return Prize;
    }
}
