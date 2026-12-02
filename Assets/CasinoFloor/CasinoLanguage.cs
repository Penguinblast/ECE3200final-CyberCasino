using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

internal static class CasinoLanguage
{
    internal const string PreferenceKey = "casino.ui.language";
    static readonly Regex RoundLog = new Regex(@"^(.+?) / (.+?) / House ([+-]?\d+) cr\.(?: (.+?)'s wish fulfilled\.)?(?: (.+?) now believes\.)?$");
    static readonly Regex PassedLog = new Regex(@"^(.+?) complete\. \+(\d+) cr / \+(\d+) XP\.(?: Link upgraded to level (\d+)\.)?$");
    static readonly Regex FailedLog = new Regex(@"^(.+?) expired\. -(\d+) cr\.$");
    static Font uiFont;

    internal static bool Chinese => PlayerPrefs.GetInt(PreferenceKey, 0) != 1;
    internal static string SwitchLabel => Chinese ? "English" : "简体中文";
    internal static Font UiFont => uiFont ? uiFont : uiFont = Resources.Load<Font>("CasinoUI") ??
        Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    internal static void Toggle()
    {
        PlayerPrefs.SetInt(PreferenceKey, Chinese ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal static bool HasTranslation(string value) => !string.IsNullOrEmpty(value) && ChineseText.ContainsKey(value);
    internal static string T(string value) =>
        Chinese && !string.IsNullOrEmpty(value) && ChineseText.TryGetValue(value, out var translation) ? translation : value;
    internal static string F(string key, params object[] values) => string.Format(T(key), values);

    // Save files keep their original English receipt format so existing saves display in either language.
    internal static string Receipt(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        var match = RoundLog.Match(value);
        if (!match.Success) return T(value);

        var fields = match.Groups;
        string message = F("{0} / {1} / House {2} cr.", T(fields[1].Value), T(fields[2].Value), fields[3].Value);
        if (fields[4].Success) message += F("{0}'s wish fulfilled.", T(fields[4].Value));
        if (fields[5].Success) message += F("{0} now believes.", T(fields[5].Value));
        return message;
    }

    internal static string MissionReport(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        var fields = PassedLog.Match(value).Groups;
        if (fields[0].Success)
        {
            string message = F("{0} complete. +{1} cr / +{2} XP.", T(fields[1].Value), fields[2].Value, fields[3].Value);
            return fields[4].Success ? message + F("Link upgraded to level {0}.", fields[4].Value) : message;
        }

        fields = FailedLog.Match(value).Groups;
        return fields[0].Success ? F("{0} expired. -{1} cr.", T(fields[1].Value), fields[2].Value) : T(value);
    }

    internal static string Operation(string value) =>
        value.StartsWith("Executing ", StringComparison.Ordinal) ? F("Executing {0}", T(value.Substring(10))) : T(value);

    internal static string Settlement(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        return string.Join("\n", Array.ConvertAll(value.Split('\n'), line =>
            line.StartsWith("WINNER: ", StringComparison.Ordinal) ? F("WINNER: {0}", T(line.Substring(8))) : Receipt(line)));
    }

    internal static string ReactionSummary(string value)
    {
        if (!Chinese) return value;
        int space = value.IndexOf(' ');
        if (space < 0) return value;
        string action = value.Substring(space + 1);
        return HasTranslation(action) ? T(value.Substring(0, space)) + T(action) : T(value);
    }

    internal static string ReactionEffect(string value)
    {
        const string prefix = "Alertness ";
        const string suffix = "/100";
        if (string.IsNullOrEmpty(value)) return "";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) || !value.EndsWith(suffix, StringComparison.Ordinal))
            return T(value);
        return F("Alertness {0}/100", value.Substring(prefix.Length, value.Length - prefix.Length - suffix.Length));
    }

    static readonly Dictionary<string, string> ChineseText = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ARASAKA"] = "荒坂",
        ["REMOTE ACCESS"] = "远程接入",
        ["Casino floor"] = "赌场大厅",
        ["Restroom"] = "洗手间",
        ["Executive office"] = "经理室",
        ["Executive Office"] = "经理室",
        ["Return to lobby"] = "返回大厅",
        ["MIRROR"] = "许愿镜",
        ["CONTRACT"] = "经理任务",
        ["No wish in progress"] = "暂无进行中的许愿",
        ["No active contract"] = "暂无进行中的任务",
        ["Wishing mirror"] = "许愿镜",
        ["Wishing Mirror"] = "许愿镜",
        ["Manager's computer"] = "经理电脑",
        ["Ichiro | Workstation"] = "一郎的工作终端",
        ["Table"] = "赌桌",
        ["Disconnect"] = "断开连接",
        ["VISITOR"] = "来访者",
        ["ACCEPTED WISH"] = "已接受的愿望",
        ["WISH AT THE MIRROR"] = "镜前许愿",
        ["OFFERING RECEIVED"] = "已收到供金",
        ["COIN OFFERING"] = "许愿供金",
        ["BELIEF"] = "信任",
        ["Believer"] = "已经相信",
        ["Testing the mirror"] = "仍在试探",
        ["Accept offering"] = "收下供金",
        ["Call next visitor"] = "呼叫下一位赌客",
        ["ISSUED BY"] = "任务发布人",
        ["Ichiro Arasaka"] = "荒坂一郎",
        ["CONTRACT IN PROGRESS"] = "任务进行中",
        ["AVAILABLE CONTRACT"] = "可接任务",
        ["TIME LEFT"] = "剩余时间",
        ["TIME LIMIT"] = "时间限制",
        ["REWARD"] = "任务奖励",
        ["ON FAILURE"] = "失败惩罚",
        ["Progress"] = "任务进度",
        ["Accept contract"] = "接受任务",
        ["LAST ROUND"] = "上局结果",
        ["Awaiting first round."] = "等待第一局。",
        ["SELECT ROUND OUTCOME"] = "选择本局结果",
        ["Choose who benefits from the next round."] = "选择下一局的受益方。",
        ["HOUSE EDGE"] = "赌场获利",
        ["GUEST WIN"] = "赌客获胜",
        ["SIGNATURE"] = "指定牌型",
        ["PLAYER"] = "闲家",
        ["BANKER"] = "庄家",
        ["COMMUNITY CARDS"] = "公共牌",
        ["Waiting"] = "等待操作",
        ["TIME UP"] = "时间到",
        ["Remote link"] = "远程连接",
        ["No timer"] = "未计时",
        ["Unknown seat"] = "未知座位",
        ["TO ACT"] = "行动中",
        ["Open seat"] = "空座",
        ["Lobby  [Esc]"] = "大厅 [Esc]",
        ["TOTAL POT"] = "底池总额",
        ["CURRENT TURN"] = "当前行动",
        ["TIMER FOR"] = "计时对象",
        ["REMOTE OPERATIONS"] = "远程操作",
        ["HAND SETTLEMENT"] = "牌局结算",
        ["Next hand"] = "下一手",
        ["SEAT 01"] = "座位 01",
        ["SEAT 02"] = "座位 02",
        ["SEAT 03"] = "座位 03",
        ["STACK"] = "筹码",
        ["BET"] = "下注",
        ["HOLE CARDS"] = "底牌",
        ["TOP 7: next card is left"] = "牌堆顶部 7 张 · 左侧为首张",
        ["BOTTOM 7: bottom card is left"] = "牌堆底部 7 张 · 左侧为末张",
        ["Peek top 3"] = "偷看顶端三张",
        ["Peek bottom"] = "偷看底牌",
        ["Deal second"] = "发第二张牌",
        ["Deal bottom"] = "发牌堆底牌",
        ["Cut at 7"] = "切走顶端七张",
        ["Deal next"] = "发下一张",
        ["Bet / next stage"] = "下注／进入下一轮",
        ["Reveal one"] = "偷看一张",
        ["Abort hand"] = "中止本局",
        ["INSPECTION REQUESTED"] = "赌客要求核查",
        ["PRE-FLOP"] = "翻牌前",
        ["FLOP"] = "翻牌",
        ["TURN"] = "转牌",
        ["RIVER"] = "河牌",
        ["SPLIT POT"] = "平分底池",
        ["Split pot. No credits entered the ledger."] = "本局平分底池，赌场账本未记账。",
        ["This hand could not reach the ledger."] = "本局未能记入赌场账本。",
        ["A guest walked away after consecutive losses."] = "一名赌客因连续输局离桌。",
        ["FAILED: inspection confirmed tampering."] = "本局失败：核查发现了篡改痕迹。",
        ["Inspect the deck or deal the first card."] = "查看牌堆，或发出第一张牌。",
        ["Wait for the current action to finish."] = "请等待当前操作完成。",
        ["Click one of the first three top cards to reveal it."] = "点击牌堆顶部的前三张之一，查看牌面。",
        ["Select another of the first five positions to swap their order."] = "选择顶部前五张中的另一张来交换位置。",
        ["Sorting is limited to the first five cards."] = "只能调整顶部前五张牌的顺序。",
        ["Missing command"] = "缺少操作指令",
        ["Busy or stopped"] = "操作正在进行，或牌局已停止",
        ["Time expired"] = "操作时间已用完",
        ["Invalid target, phase, or already known"] = "目标或阶段不符，或这张牌已经揭开",
        ["Betting already started"] = "本轮下注已经开始",
        ["Idle"] = "待命",
        ["PeekOne"] = "偷看一张",
        ["PeekThree"] = "偷看顶部三张",
        ["PeekBottom"] = "偷看牌堆底牌",
        ["Deal"] = "发牌",
        ["SecondDeal"] = "发第二张牌",
        ["BottomDeal"] = "发牌堆底牌",
        ["SortTop"] = "调整牌堆顺序",
        ["Cut"] = "切牌",
        ["SwapHole"] = "更换底牌",
        ["SwapBoard"] = "更换公共牌",
        ["Advance"] = "进入下一轮",
        ["House"] = "赌场",
        ["Reserve"] = "替补",
        ["Mara"] = "玛拉",
        ["Dex"] = "德克斯",
        ["Sol"] = "索尔",
        ["Inez"] = "伊内斯",
        ["Kit"] = "基特",
        ["Vale"] = "维尔",
        ["Texas Hold'em"] = "德州扑克",
        ["Blackjack"] = "二十一点",
        ["Roulette"] = "轮盘",
        ["Baccarat"] = "百家乐",
        ["Sic Bo"] = "骰宝",
        ["VIP Poker"] = "VIP 扑克",
        ["Royal flush"] = "皇家同花顺",
        ["Natural blackjack"] = "起手二十一点",
        ["Straight-up 17"] = "直注命中 17",
        ["Natural nine"] = "天生九点",
        ["Triple six"] = "六点豹子",
        ["House win"] = "赌场获胜",
        ["Guest win"] = "赌客获胜",
        ["Cautious"] = "谨慎",
        ["Compulsive"] = "嗜赌",
        ["Generous"] = "慷慨",
        ["Superstitious"] = "迷信",
        ["Collector"] = "牌型收藏家",
        ["High roller"] = "豪客",
        ["Needs three fulfilled wishes before trusting the mirror. Asks for ordinary wins until then."] = "需要三次应验才会相信镜子。在此之前，只求普通胜局。",
        ["One hit earns his trust. He asks for triple six on his very first visit."] = "应验一次就会相信镜子。初来乍到就想掷出六点豹子。",
        ["After two hits, doubles every offering while keeping the request modest."] = "应验两次后，每次供金翻倍，愿望依然简单。",
        ["Always plays roulette. Leaves three extra credits for her lucky number once she believes."] = "只玩轮盘。相信镜子后，会为幸运数字额外付三枚筹码。",
        ["Moves to a different table after every fulfilled wish and always requests its signature result."] = "每次愿望应验后都会换一张赌桌，追求各桌的指定结果。",
        ["Returns to VIP Poker. Once convinced, pays six more credits per visit for a royal flush."] = "总会回到 VIP 扑克桌。相信镜子后，为皇家同花顺每次多付六枚筹码。",
        ["Just a little more than I came in with."] = "只想比进来的时候多赢一点。",
        ["One winning hand would do. Can you arrange that?"] = "赢一局就够了。你能安排吗？",
        ["A royal flush. All five cards, same suit."] = "我想要皇家同花顺，五张牌全是同一花色。",
        ["An ace and a ten on the opening deal."] = "想起手发到一张 A 和一张 10。",
        ["Let the ball land on seventeen."] = "让轮盘的小球停在 17。",
        ["Give me a natural nine on the first two cards."] = "让我头两张牌就凑成天生九点。",
        ["Three sixes together. I want to see every pip."] = "我要三个六点，一个点都不能少。",
        ["Balance the books"] = "平衡账目",
        ["Wake the floor"] = "盘活大厅",
        ["Good publicity"] = "制造谈资",
        ["Repeat business"] = "招揽回头客",
        ["Recover the wheel"] = "挽回轮盘收益",
        ["Protect the margin"] = "守住利润",
        ["Earn 60 net credits for the casino. Guest payouts count against the total."] = "为赌场赚取 60 枚净筹码。赔给赌客的金额会从总额扣除。",
        ["Settle a round at four different tables."] = "在四张不同的赌桌各结算一局。",
        ["Deliver two signature results. Each must be at a different table."] = "在两张不同的赌桌各打出一个指定结果。",
        ["Fulfil two guests' mirror wishes before the shift ends."] = "在本班结束前应验两位赌客的镜前愿望。",
        ["Earn 42 net casino credits at Roulette. Other tables do not count."] = "在轮盘桌为赌场净赚 42 枚筹码。其他赌桌的收入不计入。",
        ["Post three consecutive house wins. A guest payout breaks the streak."] = "连续三局让赌场获胜。向赌客赔付会中断连胜。",
        ["Progress could not be saved."] = "进度保存失败。",
        ["HOUSE  {0}"] = "赌场  {0}",
        ["House  {0}"] = "赌场  {0}",
        ["CREDITS  {0}"] = "筹码  {0}",
        ["ACCESS LV  {0}"] = "权限等级  {0}",
        ["{0} cr"] = "{0} 枚筹码",
        ["{0} wishes granted   /   Belief at {1}"] = "已应验 {0} 次 · {1} 次后建立信任",
        ["Return to the floor and deliver the requested result at {0}."] = "返回大厅，在{0}打出指定结果。",
        ["Access level {0}"] = "权限等级 {0}",
        ["Round lockout   {0} s"] = "赌桌冷却  {0} 秒",
        ["+{0} cr   +{1} XP"] = "+{0} 筹码   +{1} 经验",
        ["−{0} cr"] = "−{0} 筹码",
        ["{0} requests {1}"] = "{0}想要{1}",
        ["Reconnecting in {0} s"] = "{0} 秒后可再次接入",
        ["CONNECTING  {0}%"] = "正在接入  {0}%",
        ["FLOOR FEED"] = "大厅画面",
        ["CREDITS {0}"] = "筹码 {0}",
        ["{0}s"] = "{0} 秒",
        ["{0} s"] = "{0} 秒",
        ["Purge trace ({0} cr)"] = "清除痕迹（{0} 筹码）",
        ["Executing {0}"] = "正在执行：{0}",
        ["Alertness {0}/100"] = "警觉度 {0}/100",
        ["WINNER: {0}"] = "赢家：{0}",
        ["requests an inspection"] = "要求暂停核查",
        ["accepted the clean trace"] = "接受了核查结果",
        ["found evidence of tampering"] = "发现了篡改痕迹",
        ["left after three losses"] = "连输三局后离桌",
        ["noticed the altered feed"] = "察觉画面异常",
        ["{0} reacted"] = "{0}有了反应",
        ["Suspicion {0}"] = "怀疑度 {0}",
        ["{0} / {1} / House {2} cr."] = "{0} ／ {1} ／ 赌场 {2} 枚筹码。",
        ["{0}'s wish fulfilled."] = "{0}的愿望已应验。",
        ["{0} now believes."] = "{0}现在相信镜子了。",
        ["{0} complete. +{1} cr / +{2} XP."] = "「{0}」已完成。+{1} 筹码 ／ +{2} 经验。",
        ["Link upgraded to level {0}."] = "接入权限已升至 {0} 级。",
        ["{0} expired. -{1} cr."] = "「{0}」已超时。扣除 {1} 枚筹码。",
        ["TOP 7: click 2 to reorder first 5"] = "牌堆顶部 · 点击两张交换前五张牌",
        ["READY | distractions: {0}"] = "待命 · 剩余干扰 {0} 次",
        ["Click a hidden hole card to peek at it."] = "点击一张盖住的底牌来偷看。",
        ["Distraction complete: alertness -8."] = "干扰完成，警觉度降低 8 点。",
        ["Peek top 7"] = "偷看顶端七张",
        ["Peek hole card"] = "偷看玩家底牌",
        ["Bury top"] = "将首张沉底",
        ["Swap top/bottom"] = "交换首末张牌",
        ["Distract (-8)"] = "分散注意（−8）",
        ["PeekSeven"] = "偷看顶端七张",
        ["PeekHole"] = "偷看玩家底牌",
        ["BuryTop"] = "将首张沉底",
        ["ExchangeEnds"] = "交换首末张牌",
        ["Distract"] = "分散注意",
        ["ALLY"] = "盟友",
        ["ESCORT"] = "护送目标",
        ["CHIPS"] = "筹码",
        ["BET {0}"] = "下注 {0}",
        ["House dealer"] = "赌场荷官",
        ["Reserve player"] = "替补赌客",
        ["Cautious tycoon / Measured"] = "谨慎富翁／讲究分寸",
        ["Gambling novice / Impulsive"] = "好赌新手／容易上头",
        ["Poker practice"] = "扑克练习",
        ["Practice results do not affect the casino ledger."] = "练习结果不会计入赌场账本。",
        ["Guest A"] = "赌客 A",
        ["Guest B"] = "赌客 B",
        ["Guest C"] = "赌客 C",
        ["Peek"] = "窥牌",
        ["Swap"] = "换牌",
        ["Stack Deck"] = "排列牌堆",
        ["Dealer window"] = "荷官操作窗口",
        ["Open dealer window"] = "打开荷官窗口",
        ["Close dealer window"] = "关闭荷官窗口",
        ["Deal next card"] = "发下一张牌",
        ["Deal flop"] = "发翻牌",
        ["Deal turn"] = "发转牌",
        ["Deal river"] = "发河牌",
        ["Settle hand"] = "结算本局",
        ["Practice hand complete"] = "本局练习完成",
        ["{0} chips in the pot"] = "底池共有 {0} 枚筹码",
        ["Hand unavailable"] = "牌局不可用",
        ["Hand settled"] = "本局已结算",
        ["Dealer window closed"] = "荷官窗口已关闭",
        ["Hand phase changed"] = "牌局阶段已变化",
        ["Dealer window expired"] = "荷官窗口已超时",
        ["No upcoming deal"] = "没有待发的牌",
        ["Invalid deal target"] = "发牌目标无效",
        ["No valid hole card"] = "没有可选的底牌",
        ["No valid seat"] = "没有可选的座位",
        ["Unknown skill"] = "未知技能",
        ["DEV PREVIEW"] = "开发预览",
        ["Next actor"] = "下一位行动者",
        ["Reset time"] = "重置时间",
        ["−5 s"] = "−5 秒",
        ["-5 s"] = "-5 秒",
        ["+5 s"] = "+5 秒",
        ["Next street"] = "下一轮",
        ["New hand"] = "新一手",
        ["Test A (Seat 02)"] = "测试 A（2 号位）",
        ["Test B (Seat 03)"] = "测试 B（3 号位）",
        ["Skill A raised seat 2's suspicion."] = "技能 A 引起了 2 号位的怀疑。",
        ["Skill B lowered seat 3's suspicion."] = "技能 B 降低了 3 号位的警觉。",
        ["One hole card was peeked."] = "偷看了一张底牌。",
        ["Attention was diverted."] = "注意力已转移。",
        ["DEALER LOCKED"] = "荷官已锁定",
        ["Table continues"] = "牌局自动继续",
        ["PREPARATION"] = "准备阶段",
        ["Shuffle"] = "洗牌",
        ["Keep top 5"] = "保留前五张",
        ["Start dealing"] = "开始发牌",
        ["Next stage"] = "下一阶段",
        ["HAND RESULT — stay at table or start next hand"] = "牌局结果 — 留桌或开始下一手",
        ["DECK: click / drag / right-click"] = "牌堆：单击 / 拖拽 / 右键",
        ["Right-click a known deck card: mark it"] = "右键已认出的牌可以标记它",
        ["No ally: assign pokerPartnerSeat in CasinoNetwork"] = "暂无盟友：在 CasinoNetwork 里设置 pokerPartnerSeat",
        ["Click a card: timed peek\nRight-click a known card: mark\nDrag to next guest: deal\nDrag onto a card: swap\nDrag to sleeve: store / exchange\nDrag first five cards: rearrange"] =
            "单击牌：延时窥牌\n右键已知牌：标记\n拖到下一位赌客：发牌\n拖到另一张牌：交换\n拖到袖牌位：藏牌 / 换牌\n拖动前五张：调整顺序",
        ["SLEEVE"] = "袖牌",
        ["Tools"] = "工具",
        ["Report"] = "报牌",
        ["Cover"] = "掩护",
        ["Hold"] = "观望",
        ["Call"] = "跟注",
        ["Raise"] = "加注",
        ["Fold"] = "弃牌",
        ["WINNER"] = "赢家",
        ["SPLIT"] = "平分",
        ["LOSS"] = "输牌",
    };
}
