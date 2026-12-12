using System;

public sealed partial class CasinoSession
{
    // Stable inventory indices live in the save slot independently of the current run.
    internal enum Supply { Overtime, Eraser, Shuffle, Insider, Rumour }
    internal const int SupplyLimit = 3;
    internal static readonly Supply[] MarketStock = (Supply[])Enum.GetValues(typeof(Supply));

    internal static int Price(Supply item)
    {
        switch (item)
        {
            case Supply.Overtime: return 60;
            case Supply.Eraser: return 260;
            case Supply.Shuffle: return 90;
            case Supply.Insider: return 40;
            case Supply.Rumour: return 220;
            default: throw new ArgumentOutOfRangeException(nameof(item));
        }
    }

    internal static string SupplyName(Supply item)
    {
        switch (item)
        {
            case Supply.Overtime: return Local("伪造工单", "Forged timesheet");
            case Supply.Eraser: return Local("清道夫", "Trace eraser");
            case Supply.Shuffle: return Local("二次抽签", "Second draw");
            case Supply.Insider: return Local("内部名单", "Insider list");
            case Supply.Rumour: return Local("街头传闻", "Street rumour");
            default: throw new ArgumentOutOfRangeException(nameof(item));
        }
    }

    internal string SupplyEffect(Supply item)
    {
        switch (item)
        {
            case Supply.Overtime: return Local("当前经理合约延长 45 秒", "Add 45 seconds to the active contract");
            case Supply.Eraser: return Local("消除本轮 1 次失误", "Erase one strike from this run");
            case Supply.Shuffle: return Local("恢复已用的强化重抽机会", "Restore a spent upgrade reroll");
            case Supply.Insider: return Local("更换经理任务板上的三份合约", "Replace all three offers on the contract board");
            case Supply.Rumour: return Local("当前许愿者信任 +1", "Current visitor gains 1 trust") + "  /  " + CasinoLanguage.T(VisitorName);
            default: throw new ArgumentOutOfRangeException(nameof(item));
        }
    }

    internal int Stock(Supply item)
    {
        if (state.marketItems == null || state.marketItems.Length < MarketStock.Length)
            Array.Resize(ref state.marketItems, MarketStock.Length);
        return state.marketItems[(int)item];
    }

    internal string SupplyLock(Supply item)
    {
        switch (item)
        {
            case Supply.Overtime: return MissionActive ? "" : Local("无进行中的合约", "No active contract");
            case Supply.Eraser: return Run.active && Run.strikes > 0 ? "" : Local("暂无失误", "No strikes");
            case Supply.Shuffle: return Run.active && Run.rerollUsed ? "" : Local("尚未重抽", "No spent reroll");
            case Supply.Insider: return MissionActive ? Local("合约进行中", "Contract active") : "";
            case Supply.Rumour:
                if (WishActive) return Local("愿望进行中", "Wish active");
                return VisitorBelieves ? Local("已经信任", "Already trusts you") : "";
            default: throw new ArgumentOutOfRangeException(nameof(item));
        }
    }

    internal bool TradeSupply(Supply item, bool buy)
    {
        int count = Stock(item);
        int price = Price(item);
        if (IsPractice || state.endingStarted || (buy
            ? count >= SupplyLimit || Credits < price
            : count <= 0 || Credits > int.MaxValue - price / 2)) return false;
        state.credits += buy ? -price : price / 2;
        state.marketItems[(int)item] += buy ? 1 : -1;
        Save();
        return true;
    }

    internal bool UseSupply(Supply item)
    {
        if (IsPractice || state.endingStarted || Stock(item) <= 0 || SupplyLock(item) != "") return false;
        switch (item)
        {
            case Supply.Overtime: state.seconds += 45f; break;
            case Supply.Eraser: Run.strikes--; break;
            case Supply.Shuffle: Run.rerollUsed = false; break;
            case Supply.Insider: state.contract = (state.contract + 1) % Contracts.Length; break;
            case Supply.Rumour: state.fulfilled[VisitorIndex]++; break;
            default: return false;
        }
        state.marketItems[(int)item]--;
        Save();
        return true;
    }
}
