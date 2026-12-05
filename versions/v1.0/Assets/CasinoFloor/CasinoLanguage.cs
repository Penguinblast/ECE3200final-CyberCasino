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

    const string TechniquesEnglish="Deal: drag a deck card to the highlighted guest, or to the next empty community slot. Betting starts automatically after dealing.\nPeek: click an unknown card; hold A + D to glance at the top seven. Release to close.\nSleeve: shake a dragged card left/right twice to hide it. Hold Q to extend your hand and use the mouse to peek, deal or swap. Release Q to conceal it.\nSwap: drag onto an existing hole card during hole-card dealing, before betting begins.\nControl: drag the second or bottom card to deal it; reorder the top five or drag a chosen card to a community slot.\nMore techniques: the deck Tools drawer offers shuffling, preserving the top five, cuts, burying, end swaps and distraction.\nAlly: request a report, cover or a call / raise / fold signal. Inspection blocks all sleights.\nTime: thinking and dragging use real time; skills deduct their cost instantly. Completed dealing or timeout advances play. Betting has no dealer clock. Settings pause the hand and mission clocks.";
    const string RankingsEnglish="Strongest to weakest (best five cards from seven):\nStraight flush: five consecutive cards of one suit. A K Q J 10 is a royal flush.\nFour of a kind: compare the four matching ranks, then the kicker.\nFull house: three of a kind plus a pair; compare the triple first.\nFlush: five cards of one suit; compare ranks from highest down.\nStraight: five consecutive ranks. A 2 3 4 5 is the lowest straight.\nThree of a kind: compare the triple, then the two kickers.\nTwo pair: compare the higher pair, lower pair, then kicker.\nOne pair: compare the pair, then the three kickers.\nHigh card: compare all five ranks from highest down.\nAce is high except in the low straight. Suits do not break ties. Equal best hands split the pot; folded players cannot win it.";
    internal static bool HasTranslation(string value) => !string.IsNullOrEmpty(value) && ChineseText.ContainsKey(value);
    internal static string T(string value) {
        if(!Chinese&&value=="INSPECTION_PROTOTYPE_HELP")return "Inspection pauses this hand and its clock. Detailed evidence checks are not implemented yet. Resume the existing hand for free, or abandon it.";
        if(!Chinese&&value=="TECHNIQUES_HELP")return TechniquesEnglish;
        if(!Chinese&&value=="HAND_RANKS_HELP")return RankingsEnglish;
        return Chinese && !string.IsNullOrEmpty(value) && ChineseText.TryGetValue(value, out var translation) ? translation : value;
    }
    // Translate variable betting labels while leaving card ranks and saved keys untouched.
    internal static string Dynamic(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        if (!Chinese) return value.Replace("谨慎富翁","Cautious tycoon").Replace("好赌新手","Gambling novice").Replace("谨慎、讲究分寸","Cautious, measured").Replace("好赌、容易上头","Compulsive, easily tilted");
        if (ChineseText.TryGetValue(value, out var exact)) return exact;
        foreach (string key in new[]{"SMALL BLIND", "BIG BLIND", "House dealer", "Reserve player", "actual house net", "chips", "House rebuys", "Reserve", "Mara", "Dex", "House", "received", "net", "balance", "buys in", "out of deck", "CautiousTycoon", "RecklessRookie", "Tycoon", "Rookie", "Cautious", "Reckless", "RAISE TO", "ALL-IN", "CHECK", "FOLD", "CALL", "BET", "CHIPS", "Right-click a known deck card: mark it"})
            value = Regex.Replace(value, @"(?<![A-Za-z])" + Regex.Escape(key) + @"(?![A-Za-z])", T(key));
        return value;
    }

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
        value.StartsWith("Completed ", StringComparison.Ordinal) ? F("Completed {0}", T(value.Substring(10))) :
        value.StartsWith("Executing ", StringComparison.Ordinal) ? F("Executing {0}", T(value.Substring(10))) : value.StartsWith("Sleight confirmed: ", StringComparison.Ordinal) ? T("Sleight confirmed: ")+T(value.Substring(19)) : T(value);

    internal static string Settlement(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        return string.Join("\n", Array.ConvertAll(value.Split('\n'), line =>
            line.StartsWith("WINNER: ", StringComparison.Ordinal) ? F("WINNER: {0}", T(line.Substring(8))) : Dynamic(Receipt(line))));
    }

    internal static string ReactionSummary(string value)
    {
        if (!Chinese) return value;
        int space = value.IndexOf(' ');
        if (space < 0) return value;
        string action = value.Substring(space + 1);
        return HasTranslation(action) ? T(value.Substring(0, space)) + T(action) : value;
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
        ["CURRENT STAGE"] = "当前阶段",
        ["STAGE TIME"] = "本阶段剩余",
        ["DEAL HOLE CARDS"] = "发手牌",
        ["DEAL FLOP"] = "发翻牌",
        ["DEAL TURN"] = "发转牌",
        ["DEAL RIVER"] = "发河牌",
        ["PRE-FLOP ADJUSTMENT"] = "翻牌前调整",
        ["FLOP ADJUSTMENT"] = "翻牌圈调整",
        ["TURN ADJUSTMENT"] = "转牌圈调整",
        ["RIVER ADJUSTMENT"] = "河牌圈调整",
        ["BETTING"] = "依次下注",
        ["HAND FAILED"] = "本局失败",
        ["SHOWDOWN"] = "摊牌结算",
        ["PREPARATION"] = "洗牌准备",
        ["Inspection pauses the clock"] = "核查期间暂停计时",
        ["Timeout starts hole-card dealing"] = "时间到后进入发手牌阶段",
        ["Choose next hand or leave"] = "可开始下一局或离桌",
        ["Ready or timeout starts betting"] = "点准备就绪或时间到后开始下注",
        ["Betting: dealer clock paused"] = "赌客依次行动，荷官计时暂停",
        ["Timeout completes hole cards only"] = "时间到仅补齐本轮手牌",
        ["Timeout deals this street only"] = "时间到仅补齐本轮公共牌",
        ["Ready: start betting"] = "准备就绪：开始下注",
        ["Next stage"] = "下一阶段",
        ["ALLY & MARKS"] = "内应与标记",
        ["Ally: {0} | cover {1}s"] = "内应：{0}｜掩护剩余 {1} 秒",
        ["No ally at this table"] = "本桌没有内应",
        ["Right-click a known deck card: mark it"] = "右键已知牌进行标记",
        ["DECK: click / drag / right-click"] = "牌盒：点击查看／拖动／右键标记",
        ["Peek top 7"] = "查看前七张",
        ["Bury top"] = "沉底顶牌",
        ["Swap top/bottom"] = "顶底换牌",
        ["Peek hole card"] = "偷看手牌",
        ["Distract (-8)"] = "分散注意（警觉 -8）",
        ["Report"] = "报牌",
        ["Cover"] = "掩护",
        ["Hold"] = "保持",
        ["Call"] = "跟注",
        ["Raise"] = "加注",
        ["Fold"] = "弃牌",
        ["None"] = "暂无指令",
        ["CHIPS"] = "筹码",
        ["FOLD"] = "弃牌",
        ["CHECK"] = "过牌",
        ["CALL"] = "跟注",
        ["RAISE TO"] = "加注至",
        ["ALL-IN"] = "全下",
        ["WINNER"] = "赢家",
        ["SPLIT"] = "平分底池",
        ["LOSS"] = "落败",
        ["Ha ha!"] = "哈哈！",
        ["D"] = "庄位",
        ["SB"] = "小盲",
        ["BB"] = "大盲",
        ["Action unavailable in this phase"] = "本阶段无法使用此操作",
        ["SMALL BLIND"] = "小盲注",
        ["BIG BLIND"] = "大盲注",
        ["House dealer"] = "赌场代表",
        ["Reserve player"] = "替补赌客",
        ["Deal to highlighted next seat."] = "请发牌给高亮提示的下一位赌客。",
        ["Sleight confirmed: "] = "手法完成：",
        ["Distraction complete: alertness -8."] = "分散注意完成：警觉降低 8。",
        ["Betting proceeds automatically, one guest at a time."] = "赌客正在依次下注。",
        ["out of deck"] = "已离开牌堆",
        ["received"] = "获得",
        ["net"] = "净收益",
        ["balance"] = "余额",
        ["buys in"] = "买入",
        ["House rebuys"] = "赌场补充筹码",
        ["CautiousTycoon"] = "谨慎富翁",
        ["RecklessRookie"] = "好赌新手",
        ["Tycoon"] = "富翁",
        ["Rookie"] = "新手",
        ["Reckless"] = "好赌",
        ["actual house net"] = "赌场实际净收益",
        ["chips"] = "筹码",
        ["Settings"] = "设置",
        ["PAUSED"] = "已暂停",
        ["Resume"] = "继续游戏",
        ["Techniques"] = "手法",
        ["Hand rankings"] = "牌型介绍",
        ["DECK"] = "牌顶七张",
        ["BOTTOM 7"] = "牌底七张",
        ["TECHNIQUES_HELP"] = "发牌：从牌盒拖一张牌给高亮赌客；公共牌阶段拖到下一个空牌位。发完自动进入下注。\n查看：点击一张未知牌立即翻开；按住 A + D 查看前七张，松开收起。\n袖口：拖牌左右晃动两次藏入袖口；按住 Q 伸手，继续用鼠标点击或拖动袖口牌发牌、换牌。松开 Q 隐藏。\n换牌：拖牌到已发出的手牌进行交换，须在发手牌期间、赌客下注之前完成。\n控牌：拖动第二张、底牌发牌；交换前五张的位置，或拖选定牌到公共牌位。\n更多手法：牌盒的「更多手法」中可洗牌、保留前五张、切牌、沉底、顶底交换和分散注意。\n内应：报牌、掩护或发送跟注／加注／弃牌暗号；核查期间不能操作。\n计时：思考和拖动消耗真实时间；技能立即扣本阶段时间。发完或超时自动推进，下注时不计时。设置暂停全部牌局与任务计时。",
        ["HAND_RANKS_HELP"] = "牌型从大到小（七张牌中选五张组成最佳牌型）：\n同花顺：五张同花色连续牌，A K Q J 10 为皇家同花顺。\n四条：四张同点数牌，比较四条点数，再比较单张。\n葫芦：三条加一对，先比较三条点数。\n同花：五张同花色牌，逐张比较点数。\n顺子：五张连续牌；A 可组成 A 2 3 4 5，视作最小顺子。\n三条：三张同点数牌，再比较两张单牌。\n两对：先比较较大对子，再比较小对子、单牌。\n一对：比较对子，再从大到小比较三张单牌。\n高牌：没有以上组合，逐张比较五张牌。\n点数 A 最大、2 最小；花色不分大小。最佳五张完全相同则平分底池。弃牌者不能争夺底池。",
        ["Resume after inspection"] = "核查结束，继续本局",
        ["INSPECTION_PROTOTYPE_HELP"] = "赌客提出核查，当前牌局与计时已暂停。详细查牌玩法尚未接入；本试玩版可直接结束核查，或放弃本局。继续后保留原牌局和剩余时间。",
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
        ["A + D: glance / release to close"] = "按住 A＋D 查看七张牌；松开收起",
        ["A + D: reveal top 7 immediately\nHold Q: extend left wrist / card\nShake a dragged card: sleeve it\nClick a card: instant peek\nDrag to guest / card: deal / swap\nAll skills deduct time instantly"] = "A＋D：立即查看前七张牌\n按住 Q：伸出左手腕和袖中牌\n拖牌左右晃动：收入袖口\n点击牌：立即窥牌\n拖给赌客／牌：发牌／换牌\n所有技能立即扣除时间",
        ["Not enough time"] = "剩余时间不足，技能未发动",
        ["Sleeve empty: shake a dragged card first."] = "袖口为空：先拖住一张牌左右晃动藏牌。",
        ["PresentStash"] = "袖口出牌",
        ["PeekSeven"] = "查看前七张",
        ["PeekStash"] = "查看袖中牌",
        ["ControlledDeal"] = "定向发牌",
        ["ControlledCommunity"] = "公共牌控牌",
        ["PreserveShuffle"] = "保序洗牌",
        ["MarkCard"] = "标记牌",
        ["PartnerReport"] = "内应报牌",
        ["PartnerCover"] = "内应掩护",
        ["PartnerSignal"] = "发送暗号",
        ["StashTop"] = "收入袖口",
        ["SwapStashHole"] = "袖中换牌",
        ["Keep top 5"] = "保住前五张",
        ["Start dealing"] = "开始发牌",
        ["Shuffle"] = "正常洗牌",
        ["Tools"] = "更多手法",
        ["SLEEVE"] = "袖口",
        ["Ready"] = "就绪",
        ["DEALER LOCKED"] = "荷官操作已结束",
        ["Table continues"] = "赌客继续行动",
        ["Completed {0}"] = "已完成：{0}",
    };
}
