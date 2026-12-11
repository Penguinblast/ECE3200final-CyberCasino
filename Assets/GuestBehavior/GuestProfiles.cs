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

        internal WagerTraits PolicyTraits => (WagerTraits)(int)traits;
        internal bool Has(GuestTrait trait) => (traits & trait) != 0;

        internal int RecommendBet(GuestState guest, int minimumBet, string optionId)
        {
            var policyTraits=(WagerTraits)(int)traits;
            int amount=GuestWagerEconomy.Recommend(StartingChips,guest.Chips,guest.NetProfit,guest.ConsecutiveLosses,guest.ConsecutiveWins,guest.BettingWillingness,policyTraits,minimumBet);
            if(Has(GuestTrait.Superstitious))amount=(int)Math.Min(guest.Chips,amount*(Seat==LuckySeat||optionId==LuckyOptionId?1.25:0.9));
            return Math.Min(guest.Chips,Math.Max(minimumBet,amount));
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
