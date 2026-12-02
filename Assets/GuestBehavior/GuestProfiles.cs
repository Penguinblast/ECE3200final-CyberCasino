using System;

namespace CyberCasino.GuestBehavior
{
    [Flags]
    internal enum GuestTrait
    {
        Gambler = 1 << 0,
        Cautious = 1 << 1,
        Miser = 1 << 2,
        Bold = 1 << 3,
        Greedy = 1 << 4,
        Content = 1 << 5,
        Suspicious = 1 << 6,
        Trusting = 1 << 7,
        Follower = 1 << 8,
        Superstitious = 1 << 9
    }

    internal sealed class GuestProfile
    {
        internal const int MaxAlertness = 100;
        internal const int InspectionThreshold = 60;
        internal const int ClearedInspectionAlertness = 35;
        internal const string SuspiciousLine = "刚才的动作有些蹊跷，我再看看。";
        internal const string InspectionLine = "请先暂停，我要求核查刚才的动作。";
        internal const string ContinueLine = "我按这个数押一局。";
        internal const string ClearedLine = "既然查清了，我们继续。";
        internal const string ConfirmedLine = "证据已经确认，这局到此为止。";

        internal readonly string Id, Identity, Name, Introduction, Personality, LuckyOptionId;
        internal readonly int IdentityId, StartingChips, Seat;
        internal readonly int? LuckySeat;
        private readonly GuestTrait traits;

        internal int StartingWillingness => Has(GuestTrait.Gambler) ? 85 : 80;
        internal int WillingnessLoss => Has(GuestTrait.Gambler) ? 8 : 20;
        internal int MinimumWillingness => Has(GuestTrait.Gambler) ? 25 : 20;

        internal GuestProfile(string id, int identityId, string identity, string name, string introduction,
            string personality, GuestTrait traits, int startingChips, int seat, int? luckySeat, string luckyOptionId)
        {
            Id = id;
            IdentityId = identityId;
            Identity = identity;
            Name = name;
            Introduction = introduction;
            Personality = personality;
            this.traits = traits;
            StartingChips = startingChips;
            Seat = seat;
            LuckySeat = luckySeat;
            LuckyOptionId = luckyOptionId;
        }

        internal bool Has(GuestTrait trait) => (traits & trait) != 0;

        internal int RecommendBet(GuestState guest, int minimumBet, string optionId)
        {
            decimal amount = (StartingChips / 10) * guest.BettingWillingness / StartingWillingness;
            if (Has(GuestTrait.Bold))
                amount *= 1.5m;
            if (Has(GuestTrait.Greedy) && guest.NetProfit >= StartingChips / 5)
                amount *= 1.25m;
            if (Has(GuestTrait.Superstitious))
                amount *= Seat == LuckySeat || optionId == LuckyOptionId ? 1.25m : 0.9m;

            int maximumBet = guest.Chips;
            if (Has(GuestTrait.Miser))
                maximumBet = Math.Min(maximumBet, Math.Max(minimumBet, guest.Chips / 20));
            return Math.Min(maximumBet, Math.Max(minimumBet, (int)amount));
        }

        internal decimal ObserveRisk(int riskIncrease)
        {
            decimal multiplier = 1m;
            if (Has(GuestTrait.Suspicious))
                multiplier *= 1.5m;
            if (Has(GuestTrait.Trusting))
                multiplier *= 0.5m;
            return riskIncrease * multiplier;
        }
    }
}
