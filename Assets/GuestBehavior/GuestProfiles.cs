using System;

namespace CyberCasino.GuestBehavior
{
    internal sealed class GuestProfile
    {
        internal const int MaxAlertness = 100;
        internal const int InspectionThreshold = 60;
        internal const int ClearedInspectionAlertness = 35;

        internal static readonly GuestProfile Tycoon = new GuestProfile(
            "cautious-tycoon", GuestRole.CautiousTycoon, "谨慎富翁", "谨慎、讲究分寸",
            startingChips: 1000, preferredBet: 100, startingWillingness: 80,
            willingnessLoss: 20, minimumWillingness: 20, lossStreakToLeave: 3,
            suspiciousLine: "这个动作有些蹊跷，我再看看。",
            inspectionLine: "请先暂停，我要求核查刚才的动作。",
            continueLine: "我按这个数再押一局。",
            leaveLine: "已经连输三局，今天就到这里。",
            clearedLine: "既然查清了，我们继续。",
            confirmedLine: "证据已经确认，这局到此为止。");

        internal static readonly GuestProfile Novice = new GuestProfile(
            "gambling-novice", GuestRole.GamblingNovice, "好赌新手", "好赌、容易上头",
            startingChips: 400, preferredBet: 40, startingWillingness: 85,
            willingnessLoss: 8, minimumWillingness: 25, lossStreakToLeave: null,
            suspiciousLine: "咦，刚才那一下有点怪啊。",
            inspectionLine: "等等，先查查刚才那一下！",
            continueLine: "再来一把，我还押！",
            leaveLine: "行吧，我先撤了。",
            clearedLine: "原来没事啊，那接着来！",
            confirmedLine: "还真有问题！这把打不下去了。");

        internal readonly string Id;
        internal readonly GuestRole Role;
        internal readonly string Identity;
        internal readonly string Personality;
        internal readonly int StartingChips;
        internal readonly int PreferredBet;
        internal readonly int StartingWillingness;
        internal readonly int WillingnessLoss;
        internal readonly int MinimumWillingness;
        internal readonly int? LossStreakToLeave;
        internal readonly string SuspiciousLine;
        internal readonly string InspectionLine;
        internal readonly string ContinueLine;
        internal readonly string LeaveLine;
        internal readonly string ClearedLine;
        internal readonly string ConfirmedLine;

        private GuestProfile(string id, GuestRole role, string identity, string personality,
            int startingChips, int preferredBet, int startingWillingness, int willingnessLoss,
            int minimumWillingness, int? lossStreakToLeave, string suspiciousLine,
            string inspectionLine, string continueLine, string leaveLine, string clearedLine,
            string confirmedLine)
        {
            Id = id;
            Role = role;
            Identity = identity;
            Personality = personality;
            StartingChips = startingChips;
            PreferredBet = preferredBet;
            StartingWillingness = startingWillingness;
            WillingnessLoss = willingnessLoss;
            MinimumWillingness = minimumWillingness;
            LossStreakToLeave = lossStreakToLeave;
            SuspiciousLine = suspiciousLine;
            InspectionLine = inspectionLine;
            ContinueLine = continueLine;
            LeaveLine = leaveLine;
            ClearedLine = clearedLine;
            ConfirmedLine = confirmedLine;
        }

        internal int RecommendBet(int willingness, int chips, int minimumBet)
        {
            int scaledBet = (int)((long)PreferredBet * willingness / StartingWillingness);
            return Math.Min(chips, Math.Max(minimumBet, scaledBet));
        }
    }
}
