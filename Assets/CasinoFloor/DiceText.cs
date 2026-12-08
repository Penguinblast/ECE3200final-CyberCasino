using System.Collections.Generic;

internal static class DiceText
{
    static readonly KeyValuePair<string, string>[] words = {new KeyValuePair<string, string>("左右键选择装备位置。Esc 返回赌桌。", "Left / right selects slot. Esc returns to table."), new KeyValuePair<string, string>("核查：本轮无工资，警觉已降至 40", "Inspection: no wage; alertness reset to 40"), new KeyValuePair<string, string>("点击各位赌客前的大／小区域下注", "Click Big / Small in front of each guest to place their bet"), new KeyValuePair<string, string>("请在押注前或结算后换盅", "Change cup before betting or after settlement"), new KeyValuePair<string, string>("重复面骰 345345", "Repeated-face die 345345"), new KeyValuePair<string, string>("配重骰（偏向 6）", "Weighted die (favors 6)"), new KeyValuePair<string, string>("接待结束，资金不足", "Session complete: insufficient funds"), new KeyValuePair<string, string>("工资／分成已入账", "Wage / commission credited"), new KeyValuePair<string, string>("已购买，点击装备", "Purchased; click to equip"), new KeyValuePair<string, string>("请先押大／押小", "Place all bets first"), new KeyValuePair<string, string>("本轮赌场净收入", "House net this round "), new KeyValuePair<string, string>("结算后才可换装", "Finish this round before changing equipment"), new KeyValuePair<string, string>("黑市 / 装备", "Black market / equipment"), new KeyValuePair<string, string>("更换骰盅：", "Cup: "), new KeyValuePair<string, string>("装备到位置", "Equip slot "), new KeyValuePair<string, string>("桌下接收器", "Hidden receiver"), new KeyValuePair<string, string>("本轮结束", "Round complete"), new KeyValuePair<string, string>("操作说明", "Controls"), new KeyValuePair<string, string>("返回赌桌", "Return to table"), new KeyValuePair<string, string>("返回大厅", "Return to lobby"), new KeyValuePair<string, string>("个人资金", "Credits"), new KeyValuePair<string, string>("装备位置", "Equipment slot"), new KeyValuePair<string, string>("资金不足", "Insufficient funds"), new KeyValuePair<string, string>("松手开盅", "Release to reveal"), new KeyValuePair<string, string>("皮革盅", "Leather"), new KeyValuePair<string, string>("铜色盅", "Brass"), new KeyValuePair<string, string>("机械骰", "Mechanical die"), new KeyValuePair<string, string>("数码骰", "Digital die"), new KeyValuePair<string, string>("普通骰", "Normal die"), new KeyValuePair<string, string>("已暂停", "Paused"), new KeyValuePair<string, string>("总点数", "Total"), new KeyValuePair<string, string>("净收益", "Net"), new KeyValuePair<string, string>("新赌客", "New guest"), new KeyValuePair<string, string>("继续", "Resume"), new KeyValuePair<string, string>("筹码", " credits"), new KeyValuePair<string, string>("黑市", "Black market"), new KeyValuePair<string, string>("购买", "Buy"), new KeyValuePair<string, string>("警觉", "Alertness"), new KeyValuePair<string, string>("豹子", "Triple"), new KeyValuePair<string, string>("内应", "Ally"), new KeyValuePair<string, string>("赌客", "Guest"), new KeyValuePair<string, string>("号：", " : "), new KeyValuePair<string, string>("秒", "s"), };
    internal static string T(string value)
    {
        if (CasinoLanguage.Chinese || string.IsNullOrEmpty(value))
            return value;
        if (value == "大")
            return "Big";
        if (value == "小")
            return "Small";
        if (value.StartsWith("拖骰盅"))
            return "Drag the cup back and forth, then release. Left / right selects a die; up / down controls equipped dice. Push the cup up after reveal to settle; pull down after settlement for the next round. Double-click the ally to cooperate. Esc pauses.";
        value = value.Replace("｜大｜", " | Big | ").Replace("｜小｜", " | Small | ");
        foreach (var pair in words)
            value = value.Replace(pair.Key, pair.Value);
        return value;
    }
}
