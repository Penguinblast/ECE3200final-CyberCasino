using System;
using System.Collections.Generic;
using static CasinoLanguage;

public sealed partial class CasinoSession
{
    [Serializable]
    sealed class RoundRecord
    {
        public string table, contract, wish, wishAction;
        public long house, player;
        public int startProgress, progress, goal, paid, xp, trust, threshold, nextOffering;
    }

    static bool IsMonitored(string table) => table == "table.poker" || table == "table.vip" ||
        table == BlackjackGame.AnchorId || table == RouletteGame.AnchorId ||
        table == DuckRaceGame.AnchorId || table == PinballGame.AnchorId || table == NeonShuttleGame.AnchorId;

    internal string ContractScope(int choice)
    {
        var kind = MissionActive ? CurrentMission.Kind : Contracts[BoardIndex(choice)].Kind;
        switch (kind)
        {
            case Objective.ArcadeProfit: return T("Duck Race") + " / " + T("Pinball");
            case Objective.RouletteProfit: return T("Roulette");
            case Objective.MirrorWishes: return Local("镜子指定的赌桌", "The table named in each wish");
            case Objective.CleanRound: return Local("德州、VIP、二十一点、轮盘、赛鸭、弹珠、霓虹穿梭",
                "Poker, VIP, Blackjack, Roulette, Ducks, Pinball, Neon Shuttle");
            case Objective.LuckyGuests: return Local("有稀有结果的赌桌", "Tables with signature results");
            case Objective.NetProfit: return Local("全部赌桌与老虎机", "All tables and slot machines");
            default: return Local("所有主动结算的赌桌", "All manually settled tables");
        }
    }

    static string Local(string chinese, string english) => Chinese ? chinese : english;
    static string Delta(long amount) => amount.ToString("+0;-0;0");

    RoundRecord NewRecord(string table, long net)
    {
        return new RoundRecord
        {
            table = table, house = net, contract = MissionActive ? MissionTitle : "",
            startProgress = MissionActive ? MissionProgress : 0,
            progress = MissionActive ? MissionProgress : 0, goal = MissionActive ? MissionGoal : 0
        };
    }

    void FinalizeMissionProgress(RoundRecord record, bool hadMission)
    {
        if (!hadMission) return;
        record.progress = MissionActive ? MissionProgress : record.goal;
        if (!MissionActive)
        {
            var contract = Array.Find(Contracts, item => item.Title == record.contract);
            record.paid = AdjustedPay(contract);
            record.xp = contract.Experience;
        }
    }

    internal string RoundReceipt
    {
        get
        {
            var r = state.receipt;
            if (r == null) return Local("尚无结算记录", "No settlement yet");
            string summary = T(TableName(r.table)) + "   " + Local("赌场净收益 ", "House net ") + Delta(r.house)
                + Local(" 筹码    玩家所得 ", " chips    Player earned ") + Delta(r.player) + " cr";
            summary += "\n" + (string.IsNullOrEmpty(r.contract) ? Local("无进行中的经理任务", "No active contract") :
                T(r.contract) + "   " + r.startProgress + " → " + r.progress + " / " + r.goal +
                (r.paid > 0 ? Local("   已结账 ", "   Paid ") + "+" + r.paid + " cr  +" + r.xp + " XP" : ""));
            if (!string.IsNullOrEmpty(r.wish))
            {
                bool hasWishAction = !string.IsNullOrEmpty(r.wishAction);
                string outcome = hasWishAction ? " · " + F("Wish fulfilled at {0} · {1}", T(TableName(r.table)), T(r.wishAction))
                    : Local(" 愿望兑现", " · Wish granted");
                summary += "\n" + T(r.wish) + outcome + (hasWishAction ? "\n" : "   ") +
                    Local("信任 ", "Trust ") + (r.trust - 1) + " → " + r.trust + " / " + r.threshold +
                    Local("   下次供奉 ", "   Next offering ") + r.nextOffering + " cr";
            }
            return summary;
        }
    }

    internal string RunOverview
    {
        get
        {
            var rows = new List<string>
            {
                Local("本次行动", "Current run") + "   " + CasinoConsole.RunStatus(Run),
                Local("监控加成 ", "Surveillance ") + Run.SurveillancePercent + "%   " +
                Local("失误 ", "Strikes ") + Run.strikes + "/" + CasinoRun.StrikeLimit + "   " +
                Local("撤离所需成功局数 ", "Rounds for extraction ") + Run.successes + "/" + CasinoRun.WithdrawalGoal
            };
            foreach (var upgrade in CasinoRun.Upgrades)
            {
                int rank = Run.Rank(upgrade.Id);
                if (rank > 0) rows.Add(T(upgrade.Title) + " " + rank + "   " + CasinoRewardView.Effect(upgrade, rank));
            }
            if (rows.Count == 2) rows.Add(Local("尚未选择强化", "No upgrades selected"));
            return string.Join("\n", rows);
        }
    }

    internal const int SlotCycleLength = 12;
    internal int SlotCycleProgress => state.slotCycleSpins;
    internal long SlotCycleNet => state.slotCycleNet;

    internal bool TryClaimSlotCycle()
    {
        if (SeatedTable != SlotMachineGame.AnchorId || SlotCycleProgress < SlotCycleLength ||
            Run.HasOffer || RouletteSpinsCompleted > 0) return false;
        BeginRunIfNeeded();
        var receipt = NewRecord(SlotMachineGame.AnchorId, state.slotCycleNet);
        // Every spin has already been booked to the house ledger.
        int pay = 1 + Run.RoundBonus(state.slotCycleNet);
        receipt.player = pay;
        state.credits += pay;
        state.receipt = receipt;
        Run.rewardCredits = pay;
        Run.rewardTable = SlotMachineGame.AnchorId;
        state.slotCycleNet = 0;
        state.slotCycleSpins = 0;
        Run.RegisterSuccess(false, false);
        Save();
        return true;
    }
}
