using System;
using Card = DealerPrototype.Card;

internal static class BlackjackGuestPolicy
{
    internal static BlackjackDealRequest ApplyWagerAction(BlackjackGame game, string personality)
    {
        int seat = game.ActiveGuest.Seat;
        BlackjackHand hand = game.ActiveHand;
        Card upcard = game.VisibleDealerCards[0];
        if (game.CanSplit(seat) && ShouldSplit(hand.Cards[0].Rank, upcard) && game.TrySplit(seat))
            return BlackjackDealRequest.Split;
        if (game.CanDouble(seat) && ShouldDouble(hand.Value, upcard, personality) && game.TryDouble(seat))
            return BlackjackDealRequest.Double;
        return BlackjackDealRequest.None;
    }

    static bool ShouldSplit(int pairRank, Card upcard)
    {
        if (pairRank == 14 || pairRank == 8) return true;
        if (pairRank == 9) return upcard.Rank <= 6 || upcard.Rank == 8 || upcard.Rank == 9;
        return (pairRank == 2 || pairRank == 3 || pairRank == 6 || pairRank == 7) && upcard.Rank <= 6;
    }

    static bool ShouldDouble(BlackjackHandValue hand, Card upcard, string personality)
    {
        if (hand.IsSoft) return false;
        int risk = RiskPreference(personality);
        if (hand.Total == 11) return upcard.Rank <= (risk < 0 ? 9 : 13);
        if (hand.Total == 10) return upcard.Rank <= (risk < 0 ? 6 : 9);
        return hand.Total == 9 && risk > 0 && upcard.Rank >= 3 && upcard.Rank <= 6;
    }

    internal static bool ShouldHit(BlackjackHandValue hand, Card upcard, string personality,
        BlackjackHitStrategy strategy = null)
    {
        int risk = RiskPreference(personality);
        if (strategy != null && strategy.TryChooseHit(hand, upcard, risk, out bool hit)) return hit;

        int dealerRank = upcard.Rank;
        if (hand.IsSoft)
        {
            int standAt = dealerRank >= 9 ? 19 : 18;
            return hand.Total < standAt + Math.Sign(risk);
        }

        int hardStandAt = dealerRank <= 6 ? (dealerRank >= 4 ? 12 : 13) : 17;
        return hand.Total < Math.Max(12, Math.Min(17, hardStandAt + Math.Sign(risk)));
    }

    static int RiskPreference(string personality)
    {
        int risk = 0;
        foreach (string trait in personality.Split('、'))
        {
            switch (trait)
            {
                case "好赌":
                case "胆大":
                case "贪心": risk++; break;
                case "谨慎":
                case "守财奴":
                case "知足": risk--; break;
            }
        }

        return risk;
    }
}
