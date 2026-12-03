using System;
using System.Collections.Generic;
using System.Linq;

internal enum UpgradeId
{
    FastInjection,
    CooldownCircuit,
    NoiseProtocol,
    EmergencyPurge,
    FieldCommission,
    ProfitShare,
    MirrorTip,
    PerformanceBonus,
    Cash = -1
}

internal enum UpgradeTrack { Speed, Stability, Income }

internal sealed class CasinoUpgrade
{
    internal readonly UpgradeId Id;
    internal readonly UpgradeTrack Track;
    internal readonly bool AllTables;
    internal readonly string Title;
    internal readonly string Format;
    internal readonly int[] Values;

    internal CasinoUpgrade(UpgradeId id, UpgradeTrack track, bool allTables, string title, string format,
        params int[] values)
    {
        Id = id;
        Track = track;
        AllTables = allTables;
        Title = title;
        Format = format;
        Values = values;
    }

    internal int Value(int rank) => Values[rank];
}

[Serializable]
internal sealed class CasinoRun
{
    internal const int WithdrawalGoal = 8;
    internal const int StrikeLimit = 2;
    internal const int MaxRank = 3;
    internal const int CashAward = 2;

    internal static readonly CasinoUpgrade[] Upgrades =
    {
        new CasinoUpgrade(UpgradeId.FastInjection, UpgradeTrack.Speed, false, "Fast injection",
            "Peek, swap and stash time: -{0}%", 0, 10, 18, 25),
        new CasinoUpgrade(UpgradeId.CooldownCircuit, UpgradeTrack.Speed, false, "Cooldown circuit",
            "Distraction cooldown: {0} s", 16, 13, 11, 9),
        new CasinoUpgrade(UpgradeId.NoiseProtocol, UpgradeTrack.Stability, true, "Noise protocol",
            "Skill exposure: -{0}%", 0, 10, 18, 25),
        new CasinoUpgrade(UpgradeId.EmergencyPurge, UpgradeTrack.Stability, false, "Emergency purge",
            "Purge trace cost: {0} cr", 4, 3, 2, 1),
        new CasinoUpgrade(UpgradeId.FieldCommission, UpgradeTrack.Income, true, "Field commission",
            "Successful round: +{0} cr", 0, 1, 2, 3),
        new CasinoUpgrade(UpgradeId.ProfitShare, UpgradeTrack.Income, true, "Profit share",
            "House profit share: {0}%, cap {1} cr", 0, 4, 6, 8),
        new CasinoUpgrade(UpgradeId.MirrorTip, UpgradeTrack.Income, true, "Mirror tip",
            "Fulfilled wish: +{0} cr", 0, 1, 2, 3),
        new CasinoUpgrade(UpgradeId.PerformanceBonus, UpgradeTrack.Income, true, "Performance bonus",
            "Completed contract bonus: +{0}%", 0, 10, 15, 20),
    };

    public bool active;
    public bool withdrawn;
    public int successes;
    public int strikes;
    public int seed;
    public int rewardCredits;
    public string rewardTable = "";
    public bool rerollUsed;
    public bool offerWish;
    public bool offerContract;
    public int[] ranks = new int[Upgrades.Length];
    public UpgradeId[] choices = Array.Empty<UpgradeId>();

    internal bool HasOffer => active && choices.Length > 0;
    internal bool CanWithdraw => active && successes >= WithdrawalGoal && !HasOffer;
    internal int SurveillancePercent => active ? Math.Min(2, successes / 3) * 10 : 0;
    internal float WorkMultiplier => 1f - Value(UpgradeId.FastInjection) / 100f;
    internal float ExposureMultiplier(bool skill) =>
        (1f + SurveillancePercent / 100f) * (skill ? 1f - Value(UpgradeId.NoiseProtocol) / 100f : 1f);
    internal int Rank(UpgradeId id) => active ? ranks[(int)id] : 0;
    internal int Value(UpgradeId id) => Upgrades[(int)id].Value(Rank(id));
    internal static int ProfitCap(int rank) => rank == 0 ? 0 : rank + 2;

    internal void Repair()
    {
        if (ranks == null) ranks = new int[Upgrades.Length];
        if (ranks.Length != Upgrades.Length) Array.Resize(ref ranks, Upgrades.Length);
        for (int i = 0; i < ranks.Length; i++) ranks[i] = Math.Max(0, Math.Min(MaxRank, ranks[i]));
        if (choices == null || !active) choices = Array.Empty<UpgradeId>();
        else choices = choices.Where(id => id == UpgradeId.Cash ||
            ((int)id >= 0 && (int)id < ranks.Length && Rank(id) < MaxRank)).Distinct().Take(3).ToArray();
    }

    internal void RegisterSuccess(bool wish, bool contract)
    {
        successes++;
        offerWish = wish;
        offerContract = contract;
        choices = Roll(0);
    }

    internal int RoundBonus(long houseNet)
    {
        int share = 0;
        if (houseNet > 0)
            share = (int)Math.Min(ProfitCap(Rank(UpgradeId.ProfitShare)),
                houseNet * Value(UpgradeId.ProfitShare) / 100);
        return Value(UpgradeId.FieldCommission) + share;
    }

    internal bool TryReroll()
    {
        if (!CanReroll) return false;
        var original = choices;
        for (int attempt = 1; attempt <= 8; attempt++)
        {
            var next = Roll(attempt);
            if (!new HashSet<UpgradeId>(original).SetEquals(next))
            {
                choices = next;
                rerollUsed = true;
                return true;
            }
        }
        return false;
    }

    internal bool CanReroll => HasOffer && !rerollUsed &&
        Upgrades.Count(upgrade => Rank(upgrade.Id) < MaxRank) > choices.Count(id => id != UpgradeId.Cash);

    internal bool Choose(UpgradeId id)
    {
        if (!HasOffer || !choices.Contains(id)) return false;
        if (id != UpgradeId.Cash) ranks[(int)id]++;
        choices = Array.Empty<UpgradeId>();
        return true;
    }

    internal void End(bool cashedOut)
    {
        active = false;
        withdrawn = cashedOut;
        choices = Array.Empty<UpgradeId>();
        Array.Clear(ranks, 0, ranks.Length);
    }

    UpgradeId[] Roll(int attempt)
    {
        var pool = Upgrades.Where(upgrade => Rank(upgrade.Id) < MaxRank).ToList();
        var picked = new List<CasinoUpgrade>(3);
        var random = new Random(unchecked(seed + successes * 397 + attempt * 104729));

        void Pick(Func<CasinoUpgrade, bool> filter)
        {
            var available = pool.Where(filter).ToArray();
            if (available.Length == 0) return;
            var choice = available[random.Next(available.Length)];
            pool.Remove(choice);
            picked.Add(choice);
        }

        if (offerWish) Pick(upgrade => upgrade.Id == UpgradeId.MirrorTip);
        if (offerContract) Pick(upgrade => upgrade.Id == UpgradeId.PerformanceBonus);
        if (!picked.Any(upgrade => upgrade.AllTables)) Pick(upgrade => upgrade.AllTables);
        if (picked.Count > 0 && picked.All(upgrade => upgrade.Track == picked[0].Track))
            Pick(upgrade => upgrade.Track != picked[0].Track);
        int cardSlots = picked.Any(upgrade => upgrade.AllTables) ? 3 : 2;
        while (picked.Count < cardSlots && pool.Count > 0) Pick(upgrade => true);

        var result = picked.Select(upgrade => upgrade.Id).ToList();
        if (result.Count < 3) result.Add(UpgradeId.Cash);
        return result.ToArray();
    }
}
