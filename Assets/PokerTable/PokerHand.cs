using System;
using System.Collections.Generic;

namespace CyberCasino.Poker
{
    // Owns the deck and the real card faces for one hand.
    internal sealed class PokerHand
    {
        private const int CardsPerSeat = 2;
        private static readonly string[] Ranks = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };
        private readonly PokerCard[] deck = new PokerCard[52];
        private readonly List<PokerCard>[] holeCards;
        private readonly List<PokerCard> board = new List<PokerCard>(5);
        private int nextCard;

        internal string Id { get; }
        internal PokerHandPhase Phase { get; private set; } = PokerHandPhase.HoleCards;
        internal int CardsDealt => nextCard;
        internal int PendingDealCount
        {
            get
            {
                switch (Phase)
                {
                    case PokerHandPhase.HoleCards:
                    case PokerHandPhase.Turn:
                    case PokerHandPhase.River:
                        return 1;
                    case PokerHandPhase.Flop:
                        return 3;
                    default:
                        return 0;
                }
            }
        }

        internal PokerHand(string id, int seatCount, bool fixedDeckOrder)
        {
            Id = id;
            holeCards = new List<PokerCard>[seatCount];
            for (int seat = 0; seat < seatCount; seat++)
                holeCards[seat] = new List<PokerCard>(CardsPerSeat);

            int index = 0;
            foreach (PokerSuit suit in Enum.GetValues(typeof(PokerSuit)))
                foreach (string rank in Ranks)
                    deck[index++] = new PokerCard(rank, suit);

            if (fixedDeckOrder) return;

            for (int i = deck.Length - 1; i > 0; i--)
            {
                int other = UnityEngine.Random.Range(0, i + 1);
                (deck[i], deck[other]) = (deck[other], deck[i]);
            }
        }

        internal bool Deal()
        {
            int count = PendingDealCount;
            if (count == 0) return false;

            if (Phase == PokerHandPhase.HoleCards)
            {
                // Complete one pass around the table before starting the next.
                int seat = nextCard % holeCards.Length;
                holeCards[seat].Add(deck[nextCard++]);
                if (nextCard == CardsPerSeat * holeCards.Length) Phase = PokerHandPhase.Flop;
                return true;
            }

            for (int i = 0; i < count; i++)
                board.Add(deck[nextCard++]);

            Phase = board.Count == 3 ? PokerHandPhase.Turn
                : board.Count == 4 ? PokerHandPhase.River : PokerHandPhase.Settlement;
            return true;
        }

        internal bool Settle()
        {
            if (Phase != PokerHandPhase.Settlement) return false;
            Phase = PokerHandPhase.Complete;
            return true;
        }

        internal int HoleCardCount(int seat) => holeCards[seat].Count;

        internal PokerCard[] PublicHoleCards(int seat)
        {
            var cards = new PokerCard[HoleCardCount(seat)];
            for (int i = 0; i < cards.Length; i++) cards[i] = PokerCard.FaceDown;
            return cards;
        }

        internal PokerCard[] PublicBoard() => board.ToArray();
    }
}
