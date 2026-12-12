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
    WageBoost,
    Compound,
    Overdrive,
    Jackpot,
    QuickStart,
    TurboBurst,
    ContractClock,
    Parallel,
    GhostSignal,
    Firewall,
    QuietPay,
    Decoy,
    TrustBond,
    Recompile,
    DoublePay,
    LuckyDraw,
    Cash = -1
}

internal enum UpgradeTrack { Income, Speed, Stability, Fate }

internal sealed class CasinoUpgrade
{
    internal readonly UpgradeId Id;
    internal readonly UpgradeTrack Track;
    internal readonly bool AllTables;
    readonly string[] titles, formats;
    internal string Title => titles[CasinoLanguage.Chinese ? 0 : 1];
    internal string Format => formats[CasinoLanguage.Chinese ? 0 : 1];
    internal readonly int Tier;
    internal readonly int[] Values;

    internal CasinoUpgrade(UpgradeId id, UpgradeTrack track, bool allTables, int tier, string title, string format,
        params int[] values)
    {
        Id = id;
        Track = track;
        AllTables = allTables;
        Tier = tier;
        titles = title.Split('|');
        formats = format.Split('|');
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
    internal const int CashAward = 100;

    internal static readonly CasinoUpgrade[] Upgrades =
    {
        new CasinoUpgrade(UpgradeId.FastInjection, UpgradeTrack.Speed, false, 0, "快速注入|Fast injection",
            "操作耗时 −{0}%|Work time −{0}%", 0,10,18,25),
        new CasinoUpgrade(UpgradeId.CooldownCircuit, UpgradeTrack.Speed, false, 1, "冷却回路|Cooldown circuit",
            "分心冷却 {0} 秒|Distraction CD {0}s", 16,13,11,9),
        new CasinoUpgrade(UpgradeId.NoiseProtocol, UpgradeTrack.Stability, false, 0, "降噪协议|Noise protocol",
            "技能暴露 −{0}%|Skill exposure −{0}%", 0,10,18,25),
        new CasinoUpgrade(UpgradeId.EmergencyPurge, UpgradeTrack.Stability, false, 0, "紧急清除|Emergency purge",
            "清除费用 {0}|Purge cost {0}", 4,3,2,1),
        new CasinoUpgrade(UpgradeId.FieldCommission, UpgradeTrack.Income, true, 0, "出勤佣金|Field commission",
            "每局 +{0} 筹码|Round pay +{0}", 0,18,36,60),
        new CasinoUpgrade(UpgradeId.ProfitShare, UpgradeTrack.Income, true, 1, "利润分成|Profit share",
            "额外分红 +{0}%（上限 {1}）|Extra share +{0}% (max {1})", 0,5,10,16),
        new CasinoUpgrade(UpgradeId.MirrorTip, UpgradeTrack.Fate, false, 0, "镜中小费|Mirror tip",
            "兑现愿望 +{0}|Wish paid +{0}", 0,35,80,140),
        new CasinoUpgrade(UpgradeId.PerformanceBonus, UpgradeTrack.Fate, false, 1, "绩效奖金|Performance bonus",
            "合约报酬 +{0}%|Contract pay +{0}%", 0,20,40,65),
        new CasinoUpgrade(UpgradeId.WageBoost, UpgradeTrack.Income, true, 0, "高薪条款|Pay raise",
            "底薪 +{0}%|Salary +{0}%", 0,30,60,100),
        new CasinoUpgrade(UpgradeId.Compound, UpgradeTrack.Income, true, 2, "滚雪球|Snowball",
            "每累计成功一局 +{0}|Per prior win +{0}", 0,4,8,12),
        new CasinoUpgrade(UpgradeId.Overdrive, UpgradeTrack.Income, true, 3, "孤注一掷|All in",
            "暴露 +20%，收入 +{0}%|Exposure +20%, pay +{0}%", 0,50,65,80),
        new CasinoUpgrade(UpgradeId.Jackpot, UpgradeTrack.Income, true, 1, "鲸吞|Whale",
            "赌场赚满 500 时 +{0}|House nets 500+ · +{0}", 0,70,140,220),
        new CasinoUpgrade(UpgradeId.QuickStart, UpgradeTrack.Speed, false, 0, "冷启动|Cold boot",
            "无失误时耗时 −{0}%|No strikes · time −{0}%", 0,8,14,20),
        new CasinoUpgrade(UpgradeId.TurboBurst, UpgradeTrack.Speed, false, 1, "应急超频|Turbo burst",
            "有失误时耗时 −{0}%|After strike · time −{0}%", 0,15,25,35),
        new CasinoUpgrade(UpgradeId.ContractClock, UpgradeTrack.Speed, false, 0, "时间缓存|Time cache",
            "合约时限 +{0} 秒|Contract time +{0}s", 0,30,60,100),
        new CasinoUpgrade(UpgradeId.Parallel, UpgradeTrack.Speed, true, 2, "并行运算|Parallel",
            "每级技术额外收入 +{0}|Pay per tech rank +{0}", 0,8,14,20),
        new CasinoUpgrade(UpgradeId.GhostSignal, UpgradeTrack.Stability, false, 1, "隐形信号|Ghost signal",
            "有失误时暴露 −{0}%|After strike · risk −{0}%", 0,15,25,35),
        new CasinoUpgrade(UpgradeId.Firewall, UpgradeTrack.Stability, true, 3, "防火墙|Firewall",
            "抵消失误 {0} 次|Strikes blocked · {0}", 0,1,2,3),
        new CasinoUpgrade(UpgradeId.QuietPay, UpgradeTrack.Stability, true, 0, "无声奖金|Silent pay",
            "低风险结算 +{0}|Clean round +{0}", 0,22,48,80),
        new CasinoUpgrade(UpgradeId.Decoy, UpgradeTrack.Stability, false, 1, "诱饵|Decoy",
            "抵消警戒 {0} 个百分点|Surveillance −{0} pts", 0,5,10,20),
        new CasinoUpgrade(UpgradeId.TrustBond, UpgradeTrack.Fate, false, 1, "熟客|Regulars",
            "信任门槛 −{0}|Trust threshold −{0}", 0,1,2,3),
        new CasinoUpgrade(UpgradeId.Recompile, UpgradeTrack.Fate, true, 2, "重编译|Recompile",
            "每 {0} 局恢复刷新|Reroll every {0} wins", 0,4,3,2),
        new CasinoUpgrade(UpgradeId.DoublePay, UpgradeTrack.Fate, true, 3, "双倍下注|Double down",
            "双倍收入几率 {0}%|Double pay chance {0}%", 0,15,25,35),
        new CasinoUpgrade(UpgradeId.LuckyDraw, UpgradeTrack.Fate, true, 0, "意外之财|Lucky draw",
            "25% 几率 +{0}|25% chance · +{0}", 0,80,160,260),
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
    public int shieldsSpent;
    public int lastReroll;
    public int rerollIndex;

    internal static int Track(UpgradeId id) => id == UpgradeId.Cash ? 0 : (int)Upgrades[(int)id].Track;
    internal static int Rarity(UpgradeId id) => id == UpgradeId.Cash ? 0 : Upgrades[(int)id].Tier;
    int Points(UpgradeTrack track)
    {
        int count = 0;
        if (active)
            foreach (var u in Upgrades)
                if (u.Track == track) count += Rank(u.Id);
        return count;
    }

    int Tier(UpgradeTrack track)
    {
        int count = Points(track);
        return count >= 5 ? 2 : count >= 3 ? 1 : 0;
    }

    internal string Describe(UpgradeId id)
    {
        if (id == UpgradeId.Cash) return "+" + CashAward;
        var upgrade = Upgrades[(int)id];
        int rank = Rank(id);
        if (id == UpgradeId.Recompile && rank == 0) return string.Format(upgrade.Format, upgrade.Value(1));
        int next = Math.Min(MaxRank, rank + 1);
        return string.Format(upgrade.Format, upgrade.Value(rank) + " → " + upgrade.Value(next), ProfitCap(next));
    }

    internal string Synergy(UpgradeId id)
    {
        if (id == UpgradeId.Cash) return "";
        var track = Upgrades[(int)id].Track;
        string label;
        bool zh = CasinoLanguage.Chinese;
        switch (track)
        {
            case UpgradeTrack.Income: label = zh ? "收入 +10/20%" : "Pay +10/20%"; break;
            case UpgradeTrack.Speed: label = zh ? "耗时 −5/10%" : "Time −5/10%"; break;
            case UpgradeTrack.Stability: label = zh ? "暴露 −5/10%" : "Risk −5/10%"; break;
            default: label = zh ? "双倍几率 +5/10%" : "Double +5/10%"; break;
        }
        return Points(track) + " · 3/5   " + label;
    }

    internal int ContractSeconds => Value(UpgradeId.ContractClock);
    internal int TrustBonus => Value(UpgradeId.TrustBond);
    internal bool ShieldedStrike()
    {
        if (shieldsSpent >= Value(UpgradeId.Firewall)) return false;
        shieldsSpent++;
        return true;
    }

    internal int SurveillancePercent => active ? Math.Max(0, Math.Min(5, successes / 3) * 10 - Value(UpgradeId.Decoy)) : 0;
    internal float WorkMultiplier => Math.Max(.5f, 1f - (Value(UpgradeId.FastInjection)
        + Value(strikes > 0 ? UpgradeId.TurboBurst : UpgradeId.QuickStart) + Tier(UpgradeTrack.Speed) * 5) / 100f);
    internal float ExposureMultiplier(bool skill) =>
        (1f + SurveillancePercent / 100f) * (Rank(UpgradeId.Overdrive) > 0 ? 1.2f : 1f)
        * (1f - ((skill ? Value(UpgradeId.NoiseProtocol) : 0) + Tier(UpgradeTrack.Stability) * 5
            + (strikes > 0 ? Value(UpgradeId.GhostSignal) : 0)) / 100f);
    internal int Rank(UpgradeId id) => active ? ranks[(int)id] : 0;
    internal int Value(UpgradeId id) => Upgrades[(int)id].Value(Rank(id));
    internal static int ProfitCap(int rank) => rank == 0 ? 0 : rank * 120;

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
        int refill = Value(UpgradeId.Recompile);
        if (refill > 0 && successes - lastReroll >= refill) rerollUsed = false;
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

    internal int RoundBonus(long houseNet, int wage, int earnings, bool clean)
    {
        int bonus = RoundBonus(houseNet) + wage * Value(UpgradeId.WageBoost) / 100
            + successes * Value(UpgradeId.Compound) + Points(UpgradeTrack.Speed) * Value(UpgradeId.Parallel)
            + (houseNet >= 500 ? Value(UpgradeId.Jackpot) : 0) + (clean ? Value(UpgradeId.QuietPay) : 0);
        var random = new Random(unchecked(seed + successes * 48611 + 71));
        if (random.Next(4) == 0) bonus += Value(UpgradeId.LuckyDraw);
        bonus += (bonus + earnings) * (Value(UpgradeId.Overdrive) + Tier(UpgradeTrack.Income) * 10) / 100;
        if (random.Next(100) < Value(UpgradeId.DoublePay) + Tier(UpgradeTrack.Fate) * 5)
            bonus += bonus + earnings;
        return bonus;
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
                lastReroll = successes;
                rerollIndex++;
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

    internal static bool FitsTable(UpgradeId id, string table)
    {
        if (id == UpgradeId.Cash || Upgrades[(int)id].AllTables) return true;
        bool poker = table == "table.poker" || table == "table.vip";
        bool live = poker || table == "table.blackjack" || table == "table.duckrace" || table == "table.pinball" ||
            table == NeonShuttleGame.AnchorId;
        switch (id)
        {
            case UpgradeId.QuickStart:
            case UpgradeId.TurboBurst:
            case UpgradeId.FastInjection: return poker || table == "table.blackjack" || table == "table.sicbo";
            case UpgradeId.CooldownCircuit: return poker;
            case UpgradeId.EmergencyPurge: return live;
            case UpgradeId.GhostSignal:
            case UpgradeId.Decoy:
            case UpgradeId.NoiseProtocol: return live || table == "table.sicbo" || table == "table.roulette";
            default: return false;
        }
    }

    UpgradeId[] Roll(int attempt)
    {
        var pool = Upgrades.Where(upgrade => Rank(upgrade.Id) < MaxRank).ToList();
        var picked = new List<CasinoUpgrade>(3);
        var random = new Random(unchecked(seed + successes * 397 + attempt * 104729 + rerollIndex * 7919));
        int guaranteed = successes % 8 == 0 ? 3 : successes % 5 == 0 ? 2 : successes % 3 == 0 ? 1 : 0;

        void Pick(Func<CasinoUpgrade, bool> filter)
        {
            if (picked.Count == 3) return;
            var available = pool.Where(filter).ToArray();
            if (available.Length == 0) return;
            int roll = random.Next(100);
            int tier = roll < 55 ? 0 : roll < 85 ? 1 : roll < 97 ? 2 : 3;
            var preferred = available.Where(u => u.Tier == tier).ToArray();
            if (preferred.Length == 0) preferred = available;
            var choice = preferred[random.Next(preferred.Length)];
            pool.Remove(choice);
            picked.Add(choice);
        }

        Pick(u => u.AllTables);
        Pick(u => !u.AllTables && FitsTable(u.Id, rewardTable));
        if (picked.Count < 2) Pick(u => FitsTable(u.Id, rewardTable));
        if (guaranteed > 0 && picked.All(u => u.Tier < guaranteed)) Pick(u => u.Tier >= guaranteed);
        if (offerWish) Pick(u => u.Id == UpgradeId.MirrorTip || u.Id == UpgradeId.TrustBond);
        else if (offerContract) Pick(u => u.Id == UpgradeId.PerformanceBonus || u.Id == UpgradeId.ContractClock);
        Pick(u => picked.All(other => other.Track != u.Track));
        while (picked.Count < 3 && pool.Count > 0) Pick(u => true);

        var result = picked.Select(upgrade => upgrade.Id).ToList();
        if (result.Count < 3) result.Add(UpgradeId.Cash);
        return result.ToArray();
    }
}
