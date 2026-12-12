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
    internal static Font UiFont
    {
        get
        {
            if (uiFont) return uiFont;
            uiFont = Resources.Load<Font>("fusion-pixel-12px-proportional-zh_hans");
            if (!uiFont) return uiFont = Resources.Load<Font>("CasinoUI");

            Font.textureRebuilt -= KeepPixelFontSharp;
            Font.textureRebuilt += KeepPixelFontSharp;
            KeepPixelFontSharp(uiFont);
            return uiFont;
        }
    }

    static void KeepPixelFontSharp(Font rebuilt)
    {
        if (rebuilt == uiFont && rebuilt.material.mainTexture is Texture atlas)
            atlas.filterMode = FilterMode.Point;
    }

    internal static void Toggle()
    {
        PlayerPrefs.SetInt(PreferenceKey, Chinese ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal static bool HasTranslation(string value) => !string.IsNullOrEmpty(value) && ChineseText.ContainsKey(value);
    internal static string T(string value) =>
        Chinese && !string.IsNullOrEmpty(value) && ChineseText.TryGetValue(value, out var translation) ? translation : value;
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
        if (!match.Success)
        {
            var actual = ActualRoundLog.Match(value).Groups;
            if (!actual[0].Success) return T(value);
            string actualMessage = F("{0} / actual house net {1} chips.", T(actual[1].Value), actual[2].Value);
            if (actual[3].Success) actualMessage += F("{0}'s wish fulfilled.", T(actual[3].Value));
            if (actual[4].Success) actualMessage += F("{0} now believes.", T(actual[4].Value));
            return actualMessage;
        }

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
        !string.IsNullOrEmpty(value) && value.StartsWith("Executing ", StringComparison.Ordinal)
            ? F("Executing {0}", T(value.Substring(10))) : T(value ?? string.Empty);

    internal static string Settlement(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        return string.Join("\n", Array.ConvertAll(value.Split('\n'), SettlementLine));
    }

    static string SettlementLine(string line)
    {
        if (line.StartsWith("WINNER: ", StringComparison.Ordinal))
            return F("WINNER: {0}", SeatLabel(line.Substring(8)));
        var fields = SeatSettlement.Match(line).Groups;
        return fields[0].Success
            ? F("{0}: received {1}, net {2}, balance {3}", SeatLabel(fields[1].Value), fields[2].Value, fields[3].Value, fields[4].Value)
            : Receipt(line);
    }

    internal static string ReactionSummary(string value)
    {
        if (!Chinese) return value;
        for (int space = value.IndexOf(' '); space >= 0; space = value.IndexOf(' ', space + 1))
        {
            string action = value.Substring(space + 1);
            if (HasTranslation(action)) return SeatLabel(value.Substring(0, space)) + T(action);
        }
        return T(value);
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

    static readonly Regex ActualRoundLog = new Regex(@"^(.+?) / actual house net ([+-]?\d+) chips\.(?: (.+?)'s wish fulfilled\.)?(?: (.+?) now believes\.)?$");
    static readonly Regex SeatSettlement = new Regex(@"^(.+?): received (\d+), net ([+-]?\d+), balance (\d+)$");
    static readonly Regex ReserveBuyIn = new Regex(@"^Reserve (\d+) buys in: 400$");
    static readonly string[] BetPrefixes = { "RAISE TO", "SMALL BLIND", "BIG BLIND", "ALL-IN", "BET", "CALL" };

    internal static string GuestIdentity(string value) =>
        !Chinese && EnglishIdentities.TryGetValue(value, out string english) ? english : value;

    internal static string GuestTraits(string value) => Chinese ? value :
        string.Join(" / ", Array.ConvertAll(value.Split('、'), trait =>
            EnglishTraits.TryGetValue(trait, out string english) ? english : trait));

    static string SeatLabel(string value)
    {
        const string reserve = "Reserve ";
        return value.StartsWith(reserve, StringComparison.Ordinal) ? F("Reserve {0}", value.Substring(reserve.Length)) : T(value);
    }

    internal static string BetAction(string value)
    {
        if (!Chinese || string.IsNullOrEmpty(value)) return value;
        int separator = value.IndexOf(": ", StringComparison.Ordinal);
        var buyIn = ReserveBuyIn.Match(value);
        if (buyIn.Success) return F("Reserve {0} buys in: 400", buyIn.Groups[1].Value);
        if (HasTranslation(value)) return T(value);
        if (separator >= 0) return SeatLabel(value.Substring(0, separator)) + "：" + BetAction(value.Substring(separator + 2));
        foreach (string prefix in BetPrefixes)
            if (value.StartsWith(prefix + " ", StringComparison.Ordinal))
                return F(prefix + " {0}", value.Substring(prefix.Length + 1));
        return value;
    }

    static readonly Dictionary<string, string> EnglishIdentities = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["荒坂财务高管"] = "Arasaka finance executive",
        ["军用科技退役安保"] = "Retired Militech security officer",
        ["刚入职的企业职员"] = "New corporate employee",
        ["夜店老板"] = "Nightclub owner",
        ["街头夜市摊主"] = "Night-market vendor",
        ["战后重建工地的临时工"] = "Temporary reconstruction worker",
        ["旧网设备维修师"] = "Old Net equipment repairer",
        ["地下义体零件掮客"] = "Black-market cyberware broker",
        ["初到夜之城的送货员"] = "New Night City courier",
        ["街区诊所护工"] = "Neighborhood clinic aide",
        ["战后废料回收站老板"] = "Salvage yard owner",
        ["地下牌室的前庄家"] = "Former underground card dealer",
        ["地下电台主持人"] = "Underground radio host",
        ["小义体店的改装技师"] = "Cyberware mod technician",
        ["社区食品配给站管理员"] = "Community ration station manager",
        ["重建项目的包工头"] = "Reconstruction contractor",
        ["市政供水调度员"] = "Municipal water dispatcher",
        ["给停电街区抢修线路的电工"] = "Emergency electrician",
        ["企业食堂领班"] = "Corporate cafeteria supervisor",
        ["临时安置点的洗衣工"] = "Shelter laundry worker",
        ["从前线退下来的飞行员"] = "Former combat pilot",
        ["从旧网回收遗失档案的数据打捞人"] = "Old Net data salvager",
        ["地下摩托赛车手"] = "Underground motorcycle racer",
        ["替巨型企业收购的地产经纪"] = "Corporate property broker",
        ["刚拿到拆迁补偿的老城区房东"] = "Recently displaced landlord",
        ["失业的银行柜员"] = "Unemployed bank teller",
        ["负责恢复通信的基站维护员"] = "Telecom tower technician",
        ["战后回到夜之城的退休教师"] = "Retired teacher",
        ["给安置区街坊看运势的占卜师"] = "Shelter district fortune teller",
    };

    static readonly Dictionary<string, string> EnglishTraits = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["好赌"] = "Gambler",
        ["谨慎"] = "Cautious",
        ["守财奴"] = "Frugal",
        ["胆大"] = "Daring",
        ["贪心"] = "Greedy",
        ["知足"] = "Content",
        ["多疑"] = "Suspicious",
        ["轻信"] = "Trusting",
        ["随大流"] = "Follows the crowd",
        ["迷信"] = "Superstitious",
    };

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
        ["Inspection pauses the clock"] = "核查期间暂停计时",
        ["Timeout starts hole-card dealing"] = "时间到后进入发手牌阶段",
        ["Choose next hand or leave"] = "可开始下一局或离桌",
        ["Ready or timeout starts betting"] = "点准备就绪或时间到后开始下注",
        ["Betting: dealer clock paused"] = "赌客依次行动，荷官计时暂停",
        ["Timeout completes hole cards only"] = "时间到仅补齐本轮手牌",
        ["Timeout deals this street only"] = "时间到仅补齐本轮公共牌",
        ["Ready: start betting"] = "准备就绪：开始下注",
        ["ALLY & MARKS"] = "内应与标记",
        ["Ally: {0} | cover {1}s"] = "内应：{0}｜掩护剩余 {1} 秒",
        ["No ally at this table"] = "本桌没有内应",
        ["CALL"] = "跟注",
        ["RAISE TO"] = "加注至",
        ["Ha ha!"] = "哈哈！",
        ["D"] = "庄位",
        ["SB"] = "小盲",
        ["BB"] = "大盲",
        ["Action unavailable in this phase"] = "本阶段无法使用此操作",
        ["SMALL BLIND"] = "小盲注",
        ["BIG BLIND"] = "大盲注",
        ["Deal to highlighted next seat."] = "请发牌给高亮提示的下一位赌客。",
        ["Sleight confirmed: "] = "手法完成：",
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
        ["TECHNIQUES_HELP"] = "发牌：准备时可按 R 洗牌。拖牌给高亮赌客，或拖到下一个公共牌位。发齐后自动下注。\n翻牌：A→D 翻前七张，D→A 翻后七张。点击赌客或袖口上一张暗牌可尝试窥牌。\n袖口：按住 Q 伸手。拖牌左右晃动两次可尝试藏牌；也可拖动袖口牌尝试换牌或发牌。\n控牌：选中牌后用 A / D 调整牌序；拖出可操作的第二张或尾牌可尝试控制发牌。\n手法：在圆环烧完前按下亮起的 J、K、L。提示长按时，按住该键；精准手法等圆环变绿再按。\n成功才生效；按错或超时增加警觉。手法使用牌局真实时间。设置可暂停倒计时。",
        ["HAND_RANKS_HELP"] = "牌型从大到小（七张牌中选五张组成最佳牌型）：\n同花顺：五张同花色连续牌，A K Q J 10 为皇家同花顺。\n四条：四张同点数牌，比较四条点数，再比较单张。\n葫芦：三条加一对，先比较三条点数。\n同花：五张同花色牌，逐张比较点数。\n顺子：五张连续牌；A 可组成 A 2 3 4 5，视作最小顺子。\n三条：三张同点数牌，再比较两张单牌。\n两对：先比较较大对子，再比较小对子、单牌。\n一对：比较对子，再从大到小比较三张单牌。\n高牌：没有以上组合，逐张比较五张牌。\n点数 A 最大、2 最小；花色不分大小。最佳五张完全相同则平分底池。弃牌者不能争夺底池。",
        ["Show sleeve"] = "出示袖口",
        ["The guest asks to see your sleeve. An empty sleeve clears the inspection. A hidden card ends the hand."] = "赌客要求查看你的袖口。袖口为空即可继续；发现藏牌，本手结束。",
        ["A + D: glance / release to close"] = "按住 A＋D 查看七张牌；松开收起",
        ["A + D: reveal top 7 immediately\nHold Q: extend left wrist / card\nShake a dragged card: sleeve it\nClick a card: instant peek\nDrag to guest / card: deal / swap\nAll skills deduct time instantly"] = "A＋D：立即查看前七张牌\n按住 Q：伸出左手腕和袖中牌\n拖牌左右晃动：收入袖口\n点击牌：立即窥牌\n拖给赌客／牌：发牌／换牌\n所有技能立即扣除时间",
        ["Not enough time"] = "剩余时间不足，技能未发动",
        ["Sleeve empty: shake a dragged card first."] = "袖口为空：先拖住一张牌左右晃动藏牌。",
        ["PresentStash"] = "袖口出牌",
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
        ["Ready"] = "就绪",
        ["Completed {0}"] = "已完成：{0}",
        ["Gray"] = "灰色",
        ["Duck Race"] = "小鸭赛跑",
        ["Pinball"] = "弹珠机",
        ["Neon Shuttle"] = "霓虹穿梭",
        ["Cash out at 3× or higher"] = "以至少 3 倍兑现",
        ["Book Neon Shuttle"] = "约到霓虹穿梭",
        ["Finish with a net chip gain"] = "本局筹码净额为正",
        ["I want to cash out at 3× or higher."] = "我想以至少 3 倍兑现。",
        ["I want to finish the ride with more chips."] = "我想带着比上车时更多的筹码离开。",
        ["Wish fulfilled at {0} · {1}"] = "在{0}应验 · {1}",
        ["Slot machine"] = "老虎机",
        ["House edge"] = "庄家抽成",
        ["Base house edge"] = "基础抽成",
        ["Base · effective {0}%"] = "基础 · 实际 {0}%",
        ["Effective house edge"] = "有效抽成",
        ["{0}% · base {1}%"] = "{0}% · 基础 {1}%",
        ["Payout skim"] = "返还截流",
        ["Plant guests"] = "托客带场",
        ["Effective edge +4 pts"] = "有效抽成 +4 个百分点",
        ["Target traffic ×1.25"] = "目标客流 ×1.25",
        ["{0} · {1} cr · +{2} exposure"] = "{0} · {1} 积分 · 曝光 +{2}",
        ["Exposure {0}/{1}"] = "曝光 {0}/{1}",
        ["Cooldown · {0:0.0} s"] = "冷却 · {0:0.0} 秒",
        ["{0} · {1:0.0} s remaining"] = "{0} · 剩余 {1:0.0} 秒",
        ["Inspection · {0:0.0} s"] = "停机检查 · {0:0.0} 秒",
        ["Inspection paused · {0:0.0} s"] = "检查已暂停 · {0:0.0} 秒",
        ["Guest traffic"] = "当前客流",
        ["Last 30 s net"] = "近 30 营业秒净利",
        ["Return rate"] = "返还率",
        ["Expected net"] = "预期净利",
        ["{0:0.00} chips/s"] = "{0:0.00} 筹码/秒",
        ["{0} chips"] = "{0} 筹码",
        ["Recent payouts"] = "最近派彩",
        ["Awaiting first spin"] = "等待首次转动",
        ["Return multiplier"] = "返还倍数",
        ["Payout"] = "派彩",
        ["House net"] = "赌场净利",
        ["Machine operating"] = "营业中",
        ["Machine paused"] = "暂停营业",
        ["Waiting for guests"] = "等待客人",
        ["No guests"] = "无客流",
        ["Left zone"] = "左区",
        ["Center zone"] = "中区",
        ["Right zone"] = "右区",
        ["Launch ball"] = "发射弹珠",
        ["Ball in play"] = "弹珠运行中",
        ["Slot {0} · {1}"] = "{0} 号槽 · {1}",
        ["{0} · {1}× return"] = "{0} · {1} 倍返还",
        ["House net if hit: {0}"] = "命中时赌场净收益 {0}",
        ["{0} · {1} chips wagered"] = "押 {0} · {1} 枚筹码",
        ["Machine fault · round void"] = "设备故障 · 本局作废",
        ["No eligible wagers"] = "没有有效下注",
        ["Next round"] = "下一局",
        ["Deflector"] = "偏转挡片",
        ["Magnet pulse"] = "磁轨脉冲",
        ["Left"] = "左",
        ["Right"] = "右",
        ["Intervention ready"] = "可用干预 1 次",
        ["Intervention used"] = "干预已用",
        ["{0} · exposure +{1}"] = "{0} · 曝光 +{1}",
        ["{0} · {1} · {2:0.0} s left"] = "{0} · {1} · 剩余 {2:0.0} 秒",
        ["Inspection pending · ball paused"] = "等待核查 · 弹珠暂停",
        ["Tampering confirmed · ball voided"] = "已确认作弊 · 本局作废",
        ["Guests have placed their wagers"] = "赌客已下注",
        ["Wagers locked"] = "已封盘",
        ["Race in progress · {0:0.0} s"] = "比赛进行中 · {0:0.0} 秒",
        ["Duck #{0} wins · {1:0.00} s"] = "{0} 号鸭获胜 · {1:0.00} 秒",
        ["Win pays 5:2 plus stake"] = "押中净赢 5:2，并返还本金",
        ["Lane {0}"] = "第 {0} 赛道",
        ["Wagers: {0} chips"] = "下注 {0} 枚筹码",
        ["House if won: {0}"] = "该鸭获胜时赌场净收益 {0}",
        ["Rank {0}"] = "第 {0} 名",
        ["Chip balance: {0}"] = "筹码余额 {0}",
        ["No wager"] = "未下注",
        ["Duck #{0} · {1} chips wagered"] = "押 {0} 号鸭 · {1} 枚筹码",
        ["Received {0} · Net {1}"] = "收到 {0} · 净变动 {1}",
        ["House net: {0} chips"] = "赌场净收益 {0} 枚筹码",
        ["Lock wagers"] = "封盘",
        ["Start race"] = "开始比赛",
        ["Choose an upgrade"] = "选择增强",
        ["Motor limiter"] = "电机限流",
        ["Spare capacitor"] = "备用电容",
        ["Select a lane"] = "选择赛道",
        ["Target: duck #{0}"] = "目标：{0} 号鸭",
        ["Interventions left: {0}"] = "剩余干预：{0} 次",
        ["{0} · Duck #{1} · {2:0.0} s"] = "{0} · {1} 号鸭 · 剩余 {2:0.0} 秒",
        ["{0} · Used"] = "{0} · 已用",
        ["Exposure +{0:0.#}"] = "曝光 +{0:0.#}",
        ["{0} requests an inspection · race paused"] = "{0} 要求核查 · 比赛暂停",
        ["Trace cleared · race resumed · {0:0.0} s"] = "痕迹已清除 · 比赛继续 · {0:0.0} 秒",
        ["Not enough credits to purge"] = "点数不足，无法清除痕迹",
        ["Confirm tampering"] = "确认作弊",
        ["Tampering confirmed · race voided"] = "已确认作弊 · 本局作废",
        ["Race voided · one strike"] = "本局作废 · 记一次失误",
        ["Abort and leave · one strike"] = "中止并离桌 · 记一次失误",
        ["Starting in {0}"] = "发令倒计时 {0}",
        ["Go!"] = "起跑！",
        ["Paid to guests: {0} chips"] = "共向赌客支付 {0} 枚筹码",
        ["Green zero"] = "绿色零号",
        ["Pocket {0}"] = "第 {0} 格",
        ["Pay {0} cr and leave"] = "付 {0} 枚筹码离桌",
        ["Spin {0} / {1}"] = "第 {0} 转／共 {1} 转",
        ["Minimum wager: {0}"] = "最低下注：{0}",
        ["Red / Black 5:3   |   Gray 3:1   |   Any single pocket 31:1"] = "红／黑 5:3　｜　灰 3:1　｜　押单格 31:1",
        ["Landed on {0} · {1}"] = "落在第 {0} 格 · {1}",
        ["Inspection pending. The wheel is paused."] = "检查待处理，轮盘已暂停。",
        ["Intervention window: click a pocket to steer the ball."] = "可干预落点：点击轮盘边缘的目标分区。",
        ["Ball steered toward pocket {0}"] = "正在引导小球靠近第 {0} 格",
        ["Wheel spinning · {0:0.0} s"] = "轮盘转动中 · 约剩 {0:0.0} 秒",
        ["Three spins settled"] = "三转全部结算",
        ["Continue betting for the next spin, or pay to leave."] = "继续下注，进入下一转；也可付费离桌。",
        ["Wagers locked. Click Spin the wheel to release the ball."] = "\u5df2\u786e\u8ba4\u4e0b\u6ce8\uff0c\u70b9\u51fb\u300c\u8f6c\u52a8\u8f6e\u76d8\u300d\u653e\u7403\u3002",
        ["Guests place wagers before the wheel spins."] = "赌客先选分区下注，确认后才转动轮盘。",
        ["{0}   |   Chips {1}   |   Alertness {2:0.#}"] = "{0}　｜　筹码 {1}　｜　警觉 {2:0.#}",
        ["Continue betting"] = "继续下注",
        ["Seat new guests"] = "邀请新赌客入座",
        ["Spin the wheel"] = "转动轮盘",
        ["33 pockets: 12 red, 12 black, 8 gray, 1 green"] = "33 格：红 12、黑 12、灰 8、绿 1",
        ["Run ended. Choose a table to restart."] = "连战结束，选择任一赌桌重新开始。",
        ["Choose a table to begin."] = "选择一张赌桌开始。",
        ["Upgrade chosen"] = "已选增强",
        ["Collected {0} cr"] = "已领取 {0} 枚玩家筹码",
        ["Choose next table"] = "回大厅选下一桌",
        ["Play this table again"] = "本桌再来一局",
        ["Extract and end run"] = "撤离并结束连战",
        ["Operation {0}/{1}  |  Strikes {2}/{3}"] = "行动 {0}/{1}　｜　失误 {2}/{3}",
        ["Free reroll used"] = "已使用免费刷新",
        ["Choose your next upgrade"] = "选择下一项增强",
        ["This round paid +{0} cr. Your upgrade starts next round."] = "本局额外获得 +{0} 枚筹码。增强从下一局开始生效。",
        ["Round settled. Your upgrade starts next round."] = "赌局已结算。增强从下一局开始生效。",
        ["Free reroll"] = "免费刷新",
        ["Contract timer paused"] = "经理任务计时已暂停",
        ["One-time reward"] = "一次性奖励",
        ["Spare credits"] = "备用筹码",
        ["All tables"] = "所有赌桌",
        ["Poker / VIP"] = "扑克／VIP",
        ["Gain {0} cr now"] = "立即获得 {0} 枚玩家筹码",
        ["Collect"] = "领取",
        ["Choose"] = "选择",
        ["Speed"] = "速度",
        ["Stability"] = "稳定",
        ["Income"] = "收益",
        ["Fast injection"] = "快速注入",
        ["Peek, swap and stash time: -{0}%"] = "偷看、换牌和藏牌耗时：−{0}%",
        ["Cooldown circuit"] = "冷却回路",
        ["Distraction cooldown: {0} s"] = "分心冷却：{0} 秒",
        ["Noise protocol"] = "降噪协议",
        ["Skill exposure: -{0}%"] = "技能暴露：−{0}%",
        ["Emergency purge"] = "紧急清痕",
        ["Purge trace cost: {0} cr"] = "清痕费用：{0} 枚筹码",
        ["Field commission"] = "现场佣金",
        ["Successful round: +{0} cr"] = "成功结算：+{0} 枚筹码",
        ["Profit share"] = "盈利抽成",
        ["House profit share: {0}%, cap {1} cr"] = "盈利抽成：{0}%，最多 {1} 枚",
        ["Mirror tip"] = "镜前回礼",
        ["Fulfilled wish: +{0} cr"] = "愿望应验：+{0} 枚筹码",
        ["Performance bonus"] = "绩效奖金",
        ["Completed contract bonus: +{0}%"] = "合同奖金：+{0}%",
        ["DISTRACTION RECHARGES IN {0}s"] = "分心技能 {0} 秒后可用",
        ["Distraction is cooling down."] = "分心技能正在冷却。",
        ["ALLY: {0} | cover {1}s"] = "同伙：{0}｜掩护 {1} 秒",
        ["No ally assigned"] = "暂无同伙",
        ["None"] = "暂无",
        ["Live roulette"] = "实时轮盘",
        ["Guest catalog unavailable. Check the Console."] = "无法读取赌客名单，请检查控制台。",
        ["Round {0}: {1} ({2})"] = "第 {0} 局：{1}（{2}）",
        ["Round {0}"] = "第 {0} 局",
        ["Seat {0}   {1} · {2} ({3})"] = "{0} 号位　{1} · {2}（{3}）",
        ["Left table"] = "已离桌",
        ["Insufficient chips"] = "筹码不足",
        ["Seated"] = "在桌",
        ["{0}   |   Chips {1}   |   Willingness {2}   |   Alertness {3:0.#}   |   Wins {4}   |   Consecutive losses {5}"] = "{0}　｜　筹码 {1}　｜　意愿 {2}　｜　警觉 {3:0.#}　｜　累计获胜 {4}　｜　连输 {5}",
        ["Lucky seat {0} · Lucky bet {1}"] = "幸运座位 {0} 号 · 幸运玩法 {1}",
        ["Public bet: {0} {1}"] = "已公开下注：{0} {1}",
        ["Won {0}"] = "赢得 {0}",
        ["Lost {0}"] = "输掉 {0}",
        ["Tampering confirmed. This table session has ended."] = "违规查实，本次赌桌会话结束。",
        ["Review last dealer action"] = "核查上一项荷官动作",
        ["Confirm next guest bet"] = "确认下一名赌客的下注",
        ["Dealer actions"] = "荷官动作",
        ["Zero"] = "零号",
        ["Red"] = "红色",
        ["Black"] = "黑色",
        ["left the table"] = "离开了赌桌",
        ["A guest left the table."] = "有赌客离开了赌桌。",
        ["{0} / actual house net {1} chips."] = "{0}／赌场实际净收益 {1} 筹码。",
        ["{0}: received {1}, net {2}, balance {3}"] = "{0}：收到 {1}，净收益 {2}，余额 {3}",
        ["Reserve {0}"] = "替补 {0}",
        ["FOLD"] = "弃牌",
        ["CHECK"] = "过牌",
        ["ALL-IN"] = "全下",
        ["CALL {0}"] = "跟注 {0}",
        ["RAISE TO {0}"] = "加注至 {0}",
        ["ALL-IN {0}"] = "全下 {0}",
        ["SMALL BLIND {0}"] = "小盲注 {0}",
        ["BIG BLIND {0}"] = "大盲注 {0}",
        ["Reserve {0} buys in: 400"] = "替补 {0} 买入 400",
        ["House rebuys: 1500"] = "赌场补入 1500",
        ["Betting proceeds automatically, one guest at a time."] = "赌客依次自动下注。",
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
        ["Dealer"] = "荷官",
        ["Hit"] = "拿牌",
        ["Stand"] = "停牌",
        ["Natural pays 3:2"] = "起手二十一点赔 3:2",
        ["Dealer receives the upcard"] = "荷官收到明牌",
        ["Dealer receives a face-down card"] = "荷官收到盖住的牌",
        ["Dealer reveals the hole card"] = "荷官翻开底牌",
        ["Dealer draws a card"] = "荷官补一张牌",
        ["Dealer draws and busts"] = "荷官补牌后超过 21 点",
        ["Dealer hit · Waiting to deal"] = "荷官拿牌 · 等待发牌",
        ["Dealer stands"] = "荷官停牌",
        ["Wagers locked · Waiting to deal"] = "已封盘 · 等待发牌",
        ["{0} is dealt a card"] = "发给 {0} 一张牌",
        ["{0} asks for a hit"] = "{0} 要牌",
        ["{0} draws a card"] = "{0} 补一张牌",
        ["{0} draws and busts"] = "{0} 补牌后超过 21 点",
        ["{0} doubles"] = "{0} 加倍",
        ["{0} draws once and stands"] = "{0} 补一张后停牌",
        ["{0} splits"] = "{0} 分牌",
        ["{0} receives a split card"] = "给 {0} 的分牌补一张牌",
        ["Hand {0} · Bet {1}"] = "第 {0} 手 · 下注 {1}",
        ["Doubled wager"] = "下注已加倍",
        ["Waiting for card"] = "等待补牌",
        ["Waiting to deal"] = "等待发牌",
        ["Double · Waiting to deal"] = "加倍待发牌",
        ["Split · Waiting to deal"] = "分牌待发牌",
        ["Choosing an action"] = "正在决定",
        ["{0} · Hand {1} stands"] = "{0} · 第 {1} 手停牌",
        ["Upcard {0}"] = "明牌 {0}",
        ["Soft {0}"] = "{0} 点（A 算 11）",
        ["Bust {0}"] = "超过 21 点（{0}）",
        ["{0} points"] = "{0} 点",
        ["Push"] = "和局",
        ["Natural win"] = "起手二十一点获胜",
        ["Wish guest"] = "委托赌客",
        ["Shoe top · {0} / {1}"] = "牌靴顶部 · {0} / {1}",
        ["Known hole card {0}"] = "已知底牌 {0}",
        ["Card shoe"] = "牌靴",
        ["{0} cards remaining"] = "剩余 {0} 张",
        ["Shoe preview"] = "牌靴预览",
        ["Close preview"] = "关闭预览",
        ["Known hole card"] = "已知底牌",
        ["Peek at shoe ({0})"] = "牌靴透视（{0}）",
        ["Divert hit ({0})"] = "补牌分流（{0}）",
        ["Bury top card ({0})"] = "荷官截流（{0}）",
        ["Alert {0}/100"] = "警觉 {0}/100",
        ["Skill in progress · {0:0.0} s"] = "技能进行中 · {0:0.0} 秒",
        ["Cancel action"] = "取消动作",
        ["Divert and bury share one use"] = "补牌分流与荷官截流共用一次",
        ["Available now"] = "当前可用",
        ["Action in progress"] = "操作进行中",
        ["Inspection pending"] = "等待核查",
        ["No uses left"] = "次数已用完",
        ["Wait for a guest hit"] = "等赌客确认要牌",
        ["Wait for a dealer draw"] = "等荷官翻开底牌并确认拿牌",
        ["Too few cards in shoe"] = "牌靴剩余牌数不足",
        ["Available during play"] = "封盘后可用",
        ["Action canceled"] = "动作已取消",
        ["Skill window closed"] = "技能窗口已关闭",
        ["Skill complete"] = "技能完成",
        ["Trace cleared"] = "痕迹已清除",
        ["{0} requests an inspection"] = "{0} 要求暂停核查",
        ["Tampering confirmed · hand voided"] = "已确认作弊 · 本局作废",
        ["Left the table"] = "已离桌",
        ["{0} · Net {1}"] = "{0} · 净变动 {1}",
        ["Roulette"] = "轮盘",
        ["Baccarat"] = "百家乐",
        ["Sic Bo"] = "骰宝",
        ["Three-Dice Table"] = "三骰收钱桌",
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
        ["Always plays roulette. Pays a premium for her lucky number once she believes."] = "只玩轮盘。相信镜子后，会为幸运数字付高价。",
        ["Moves to a different table after every fulfilled wish and always requests its signature result."] = "每次愿望应验后都会换一张赌桌，追求各桌的指定结果。",
        ["Returns to VIP Poker. Once convinced, pays a premium for a royal flush."] = "总会回到 VIP 扑克桌。相信镜子后，为皇家同花顺付高价。",
        ["Just a little more than I came in with."] = "只想比进来的时候多赢一点。",
        ["One winning hand would do. Can you arrange that?"] = "赢一局就够了。你能安排吗？",
        ["A royal flush. All five cards, same suit."] = "我想要皇家同花顺，五张牌全是同一花色。",
        ["An ace and a ten on the opening deal."] = "想起手发到一张 A 和一张 10。",
        ["Let the ball land on seventeen."] = "让轮盘的小球停在 17。",
        ["Give me a natural nine on the first two cards."] = "让我头两张牌就凑成天生九点。",
        ["Three sixes together. I want to see every pip."] = "我要三个六点，一个点都不能少。",
        ["Arcade operator"] = "双机盈利",
        ["Off the radar"] = "低调行动",
        ["Earn a positive net result on both Duck Race and Pinball."] = "让赛鸭与弹珠机分别完成一局赌场净收益为正的游戏。",
        ["Finish a round at a monitored table without triggering an inspection."] = "在有核查的赌桌完成一局，全程不触发核查。",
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
        ["The save could not be opened."] = "无法打开此存档。",
        ["The prologue could not be loaded."] = "剧情介绍无法加载。",
        ["Black Market"] = "黑市",
        ["Black-market merchant"] = "黑市商人",
        ["Johnny Silverhand"] = "强尼·银手",
        ["Buy items"] = "购买道具",
        ["Sell items"] = "出售道具",
        ["No items available"] = "暂无可购买的道具",
        ["No items to sell"] = "暂无可出售的道具",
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
        ["Deck"] = "牌堆",
        ["Sleeve"] = "袖牌",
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
