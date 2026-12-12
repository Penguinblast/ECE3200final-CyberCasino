using System;
using System.Collections.Generic;

public sealed partial class CasinoSession
{
    internal bool PayoutPending { get; set; }
    internal long PayoutHouse => state.receipt?.house ?? 0;
    internal int PayoutAmount => Run.rewardCredits;
    internal int ExtractionBonus => state.runIncome / 5;

    internal string PayoutBreakdown
    {
        get
        {
            var r = state.receipt;
            if (r == null) return "";
            var parts = new List<string>();
            void Add(string label, long value)
            {
                if (value > 0) parts.Add(label + " +" + value);
            }
            Add(Local("底薪", "Pay"), r.wage);
            Add(Local("分红", "Share"), r.share);
            Add(Local("表现", "Bonus"), r.performance);
            Add(Local("连胜", "Streak"), r.combo);
            Add(Local("强化", "Mods"), r.upgrade);
            Add(Local("任务", "Jobs"), r.player - r.wage - r.share - r.performance - r.combo - r.upgrade);
            return string.Join("  ", parts);
        }
    }

    // Only the final hand pays wages. Earlier job payments are already in the wallet.
    void PayRound(RoundRecord r, bool inspected, bool hadLoss)
    {
        int percent = 20;
        switch (r.table)
        {
            case "table.vip": r.wage = 100; percent = 35; break;
            case "table.poker":
            case "table.sicbo": r.wage = 50; percent = 25; break;
            case "table.roulette": r.wage = 60; break;
            case "table.duckrace": r.wage = 40; break;
            case SlotMachineGame.AnchorId: r.wage = 20; percent = 15; break;
            default: r.wage = 30; break;
        }
        r.share = (int)(Math.Min(10000000L, Math.Max(0L, r.house)) * percent / 100);
        bool clean = !inspected && IsMonitored(r.table);
        state.streak = r.house > 0 ? Math.Min(6, state.streak + 1) : 0;
        if (r.house > 0)
        {
            if (clean) r.performance += 30;
            if (r.house >= 1000) r.performance += 100;
            else if (hadLoss) r.performance += 60;
            else if (r.table == RouletteGame.AnchorId) r.performance += 80;
        }
        int pay = r.wage + r.share + r.performance;
        r.combo = pay * Math.Max(0, state.streak - 1) / 10;
        r.upgrade = Run.RoundBonus(r.house, r.wage, pay + r.combo, clean);
        pay += r.combo + r.upgrade;
        state.credits += pay;
        state.runIncome += pay;
        r.player += pay;
        Run.rewardCredits = (int)Math.Min(int.MaxValue, r.player);
        Run.rewardTable = r.table;
        PayoutPending = true;
    }
}
