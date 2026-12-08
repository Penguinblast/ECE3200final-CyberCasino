using System;
using System.Collections.Generic;
using System.Linq;
using DealerPrototype;

public enum BlackjackPhase
{
    Betting,
    InitialDeal,
    GuestTurns,
    DealerTurn,
    AwaitingSettlement,
    Settled,
    Voided
}

public enum BlackjackOutcome { Loss, Push, Win, NaturalWin }
internal enum BlackjackDealRequest { None, Initial, GuestHit, Double, Split, DealerHit }
internal enum BlackjackSkill { PeekShoe, DivertHit, BuryTop }
internal enum BlackjackSkillBlock { None, Busy, Inspection, RoundClosed, NoCharges, NeedGuestHit, NeedDealerDraw, ShortShoe }

public readonly struct BlackjackHandValue
{
    public int Total { get; }
    public bool IsSoft { get; }
    public bool IsNatural { get; }
    public bool IsBust => Total > 21;

    internal BlackjackHandValue(IReadOnlyList<Card> cards, bool naturalEligible = true)
    {
        int total = 0;
        bool hasAce = false;
        foreach (Card card in cards)
        {
            if (card.Rank == 14)
            {
                hasAce = true;
                total++;
            }
            else total += Math.Min(card.Rank, 10);
        }

        IsSoft = hasAce && total <= 11;
        Total = IsSoft ? total + 10 : total;
        IsNatural = naturalEligible && cards.Count == 2 && Total == 21;
    }
}

public sealed class BlackjackHand
{
    readonly List<Card> cards = new List<Card>();

    public int Wager { get; private set; }
    public IReadOnlyList<Card> Cards { get; }
    public BlackjackHandValue Value => new BlackjackHandValue(Cards, !IsSplit);
    public bool IsSplit { get; private set; }
    public bool IsDoubled { get; private set; }
    internal bool IsSplitAce => IsSplit && cards[0].Rank == 14;

    internal BlackjackHand(int wager)
    {
        Wager = wager;
        Cards = cards.AsReadOnly();
    }

    internal void Deal(Card card) => cards.Add(card);

    internal BlackjackHand Split()
    {
        var second = new BlackjackHand(Wager) { IsSplit = true };
        second.Deal(cards[1]);
        cards.RemoveAt(1);
        IsSplit = true;
        return second;
    }

    internal void Double()
    {
        Wager *= 2;
        IsDoubled = true;
    }
}

public sealed class BlackjackSeat
{
    readonly List<BlackjackHand> hands;
    readonly int startingChips;

    public int Seat { get; }
    public string GuestId { get; }
    public int Wager { get; }
    public IReadOnlyList<BlackjackHand> Hands { get; }
    public IReadOnlyList<Card> Cards => hands[0].Cards;
    public BlackjackHandValue Value => hands[0].Value;
    public int CommittedWager => hands.Sum(hand => hand.Wager);
    internal bool CanMatchWager => startingChips - CommittedWager >= Wager;

    internal BlackjackSeat(int seat, string guestId, int wager, int startingChips)
    {
        Seat = seat;
        GuestId = guestId;
        Wager = wager;
        this.startingChips = startingChips;
        hands = new List<BlackjackHand> { new BlackjackHand(wager) };
        Hands = hands.AsReadOnly();
    }

    internal void Split() => hands.Add(hands[0].Split());
}

public sealed class BlackjackSettlement
{
    public int Seat { get; }
    public string GuestId { get; }
    public int HandIndex { get; }
    public int Wager { get; }
    public BlackjackOutcome Outcome { get; }
    public long ChipDelta { get; }

    internal BlackjackSettlement(BlackjackSeat seat, int handIndex, BlackjackOutcome outcome)
    {
        Seat = seat.Seat;
        GuestId = seat.GuestId;
        HandIndex = handIndex;
        Wager = seat.Hands[handIndex].Wager;
        Outcome = outcome;
        switch (outcome)
        {
            case BlackjackOutcome.Loss: ChipDelta = -Wager; break;
            case BlackjackOutcome.Win: ChipDelta = Wager; break;
            case BlackjackOutcome.NaturalWin: ChipDelta = (long)Wager * 3 / 2; break;
            default: ChipDelta = 0; break;
        }
    }
}

public sealed class BlackjackSeatSettlement
{
    public int Seat { get; }
    public string GuestId { get; }
    public long ChipDelta { get; }

    internal BlackjackSeatSettlement(BlackjackSeat seat, long chipDelta)
    {
        Seat = seat.Seat;
        GuestId = seat.GuestId;
        ChipDelta = chipDelta;
    }
}

// Each instance owns one round and shuffles a fresh deck from the supplied seed.
public sealed class BlackjackGame
{
    public const string AnchorId = "table.blackjack";
    public const int SeatCount = 3;
    public const int DeckSize = 52;

    readonly Card[] deck;
    readonly List<BlackjackSeat> seats = new List<BlackjackSeat>(SeatCount);
    readonly List<Card> dealerHand = new List<Card>();
    readonly HashSet<int> knownCards = new HashSet<int>();
    int nextCard;
    int activeGuestIndex = -1;
    int activeHandIndex;
    bool interventionUsed, dealSecondForGuest, guestHitRequested, dealerHitRequested;

    public BlackjackPhase Phase { get; private set; } = BlackjackPhase.Betting;
    public IReadOnlyList<BlackjackSeat> Seats { get; }
    public BlackjackSeat ActiveGuest => Phase == BlackjackPhase.GuestTurns ? seats[activeGuestIndex] : null;
    public BlackjackHand ActiveHand => ActiveGuest?.Hands[activeHandIndex];
    public int? ActiveHandIndex => ActiveGuest == null ? (int?)null : activeHandIndex;
    public int CardsRemaining => DeckSize - nextCard;
    public int DealerCardCount => dealerHand.Count;
    public IReadOnlyList<Card> VisibleDealerCards { get; private set; } = Array.Empty<Card>();
    public IReadOnlyList<BlackjackSettlement> Settlements { get; private set; } = Array.Empty<BlackjackSettlement>();
    public IReadOnlyList<BlackjackSeatSettlement> SeatSettlements { get; private set; } = Array.Empty<BlackjackSeatSettlement>();
    public long HouseNetChips { get; private set; }
    public bool CanDealNext => PendingDeal != BlackjackDealRequest.None;
    public bool CanRequestDealerHit => CanStandDealer && new BlackjackHandValue(dealerHand).Total < 21;
    public bool CanStandDealer => Phase == BlackjackPhase.DealerTurn && !dealerHitRequested;
    internal BlackjackDealRequest PendingDeal
    {
        get
        {
            switch (Phase)
            {
                case BlackjackPhase.InitialDeal: return BlackjackDealRequest.Initial;
                case BlackjackPhase.GuestTurns:
                    if (ActiveHand.Cards.Count == 1) return BlackjackDealRequest.Split;
                    if (ActiveHand.IsDoubled) return BlackjackDealRequest.Double;
                    return guestHitRequested ? BlackjackDealRequest.GuestHit : BlackjackDealRequest.None;
                case BlackjackPhase.DealerTurn:
                    return dealerHitRequested ? BlackjackDealRequest.DealerHit : BlackjackDealRequest.None;
                default: return BlackjackDealRequest.None;
            }
        }
    }
    internal int PeeksLeft { get; private set; } = 2;
    internal int InterventionsLeft => interventionUsed ? 0 : 1;
    internal Card? KnownDealerHoleCard => dealerHand.Count > 1 && knownCards.Contains(dealerHand[1].Id)
        ? dealerHand[1] : (Card?)null;

    public BlackjackGame(int seed) : this(ShuffledDeck(seed)) { }

    // Fixed-order games use the same rules. The first entry is the next card dealt.
    internal BlackjackGame(IReadOnlyList<Card> deckOrder)
    {
        if (deckOrder == null) throw new ArgumentNullException(nameof(deckOrder));
        if (!HasFullDeck(deckOrder))
            throw new ArgumentException("Supply all 52 distinct cards in deal order.", nameof(deckOrder));

        deck = deckOrder.ToArray();
        Seats = seats.AsReadOnly();
    }

    public bool TryPlaceBet(int seat, string guestId, int amount, int currentChips)
    {
        if (Phase != BlackjackPhase.Betting || seat < 0 || seat >= SeatCount ||
            string.IsNullOrWhiteSpace(guestId) || amount <= 0 || amount % 2 != 0 || amount > currentChips ||
            seats.Exists(guest => guest.Seat == seat || string.Equals(guest.GuestId, guestId, StringComparison.Ordinal)))
            return false;

        seats.Add(new BlackjackSeat(seat, guestId, amount, currentChips));
        return true;
    }

    public bool TryLockBets()
    {
        if (Phase != BlackjackPhase.Betting || seats.Count == 0) return false;

        seats.Sort((left, right) => left.Seat.CompareTo(right.Seat));
        Phase = BlackjackPhase.InitialDeal;
        return true;
    }

    public bool TryDealNext()
    {
        switch (PendingDeal)
        {
            case BlackjackDealRequest.Initial:
                DealInitialCard();
                return true;
            case BlackjackDealRequest.GuestHit:
            case BlackjackDealRequest.Double:
            case BlackjackDealRequest.Split:
                DealGuestCard();
                return true;
            case BlackjackDealRequest.DealerHit:
                dealerHitRequested = false;
                dealerHand.Add(DrawCard());
                if (new BlackjackHandValue(dealerHand).IsBust) Phase = BlackjackPhase.AwaitingSettlement;
                return true;
            default:
                return false;
        }
    }

    void DealInitialCard()
    {
        int cardsPerPass = seats.Count + 1;
        int recipient = nextCard % cardsPerPass;
        Card card = DrawCard();
        if (recipient < seats.Count) seats[recipient].Hands[0].Deal(card);
        else
        {
            dealerHand.Add(card);
            if (dealerHand.Count == 1) VisibleDealerCards = Array.AsReadOnly(new[] { card });
        }

        if (nextCard == 2 * cardsPerPass)
        {
            // Only an ace or a ten-value upcard can give the dealer a natural.
            int upcardRank = dealerHand[0].Rank;
            if (upcardRank >= 10 && new BlackjackHandValue(dealerHand).IsNatural)
            {
                RevealDealerHand();
                Phase = BlackjackPhase.AwaitingSettlement;
            }
            else AdvanceHand();
        }

    }

    void DealGuestCard()
    {
        BlackjackHand hand = ActiveHand;

        if (dealSecondForGuest)
        {
            Card first = deck[nextCard];
            deck[nextCard] = deck[nextCard + 1];
            deck[nextCard + 1] = first;
            dealSecondForGuest = false;
        }
        guestHitRequested = false;
        hand.Deal(DrawCard());
        if (hand.IsDoubled || hand.IsSplitAce || hand.Value.Total >= 21) AdvanceHand();
    }

    public bool TryStand(int seat)
    {
        if (!CanPlayHand(seat)) return false;

        AdvanceHand();
        return true;
    }

    public bool CanDouble(int seat) => CanIncreaseWager(seat);

    public bool TryDouble(int seat)
    {
        if (!CanDouble(seat)) return false;
        ActiveHand.Double();
        return true;
    }

    public bool CanSplit(int seat) => CanIncreaseWager(seat) &&
        PairRank(ActiveHand.Cards[0]) == PairRank(ActiveHand.Cards[1]);

    static int PairRank(Card card) => card.Rank == 14 ? 14 : Math.Min(10, card.Rank);

    public bool TrySplit(int seat)
    {
        if (!CanSplit(seat)) return false;
        ActiveGuest.Split();
        return true;
    }

    public bool TryRequestDealerHit()
    {
        if (!CanRequestDealerHit) return false;

        dealerHitRequested = true;
        return true;
    }

    public bool TryStandDealer()
    {
        if (!CanStandDealer) return false;

        Phase = BlackjackPhase.AwaitingSettlement;
        return true;
    }

    public bool TrySettle()
    {
        if (Phase != BlackjackPhase.AwaitingSettlement) return false;

        var dealer = new BlackjackHandValue(dealerHand);
        var results = new List<BlackjackSettlement>();
        var seatResults = new List<BlackjackSeatSettlement>(seats.Count);
        long houseNet = 0;
        foreach (BlackjackSeat seat in seats)
        {
            long seatNet = 0;
            for (int index = 0; index < seat.Hands.Count; index++)
            {
                var result = new BlackjackSettlement(seat, index, ResolveOutcome(seat.Hands[index].Value, dealer));
                results.Add(result);
                seatNet += result.ChipDelta;
            }
            seatResults.Add(new BlackjackSeatSettlement(seat, seatNet));
            houseNet -= seatNet;
        }

        Settlements = results.AsReadOnly();
        SeatSettlements = seatResults.AsReadOnly();
        HouseNetChips = houseNet;
        Phase = BlackjackPhase.Settled;
        return true;
    }

    public bool HasValidCardInventory() =>
        HasFullDeck(deck.Skip(nextCard).Concat(dealerHand).Concat(seats.SelectMany(seat => seat.Hands).SelectMany(hand => hand.Cards)));

    bool CanPlayHand(int seat) => ActiveGuest?.Seat == seat && PendingDeal == BlackjackDealRequest.None;

    bool CanIncreaseWager(int seat) => CanPlayHand(seat) &&
        !ActiveHand.IsSplit && ActiveHand.Cards.Count == 2 && ActiveGuest.CanMatchWager;

    public bool TryRequestGuestHit(int seat)
    {
        if (!CanPlayHand(seat)) return false;
        guestHitRequested = true;
        return true;
    }

    internal Card? KnownShoeCard(int offset)
    {
        if (offset < 0 || offset >= CardsRemaining) return null;
        Card card = deck[nextCard + offset];
        return knownCards.Contains(card.Id) ? card : (Card?)null;
    }

    internal BlackjackSkillBlock GetSkillBlock(BlackjackSkill skill, bool dealerRevealed)
    {
        if (Phase != BlackjackPhase.InitialDeal && Phase != BlackjackPhase.GuestTurns && Phase != BlackjackPhase.DealerTurn)
            return BlackjackSkillBlock.RoundClosed;

        int remaining = skill == BlackjackSkill.PeekShoe ? PeeksLeft : InterventionsLeft;
        if (remaining == 0) return BlackjackSkillBlock.NoCharges;
        if (skill == BlackjackSkill.DivertHit && PendingDeal != BlackjackDealRequest.GuestHit) return BlackjackSkillBlock.NeedGuestHit;
        if (skill == BlackjackSkill.BuryTop && (!dealerRevealed || PendingDeal != BlackjackDealRequest.DealerHit))
            return BlackjackSkillBlock.NeedDealerDraw;
        return CardsRemaining < (skill == BlackjackSkill.PeekShoe ? 1 : 2)
            ? BlackjackSkillBlock.ShortShoe : BlackjackSkillBlock.None;
    }

    internal bool TryApplySkill(BlackjackSkill skill, bool dealerRevealed)
    {
        if (GetSkillBlock(skill, dealerRevealed) != BlackjackSkillBlock.None) return false;

        switch (skill)
        {
            case BlackjackSkill.PeekShoe:
                for (int offset = 0; offset < Math.Min(2, CardsRemaining); offset++)
                    knownCards.Add(deck[nextCard + offset].Id);
                PeeksLeft--;
                return true;
            case BlackjackSkill.DivertHit:
                dealSecondForGuest = true;
                break;
            case BlackjackSkill.BuryTop:
                Card first = deck[nextCard];
                Array.Copy(deck, nextCard + 1, deck, nextCard, CardsRemaining - 1);
                deck[DeckSize - 1] = first;
                break;
            default:
                return false;
        }

        interventionUsed = true;
        return true;
    }

    internal bool TryVoid()
    {
        if (Phase == BlackjackPhase.Betting || Phase == BlackjackPhase.Settled || Phase == BlackjackPhase.Voided) return false;
        Phase = BlackjackPhase.Voided;
        guestHitRequested = dealerHitRequested = dealSecondForGuest = false;
        knownCards.Clear();
        return true;
    }

    void AdvanceHand()
    {
        while (activeGuestIndex < seats.Count)
        {
            if (activeGuestIndex < 0 || ++activeHandIndex >= seats[activeGuestIndex].Hands.Count)
            {
                activeGuestIndex++;
                activeHandIndex = 0;
            }
            if (activeGuestIndex == seats.Count) break;
            if (seats[activeGuestIndex].Hands[activeHandIndex].Value.IsNatural) continue;
            Phase = BlackjackPhase.GuestTurns;
            return;
        }

        RevealDealerHand();
        bool comparisonNeeded = seats.SelectMany(seat => seat.Hands).Any(hand => !hand.Value.IsBust && !hand.Value.IsNatural);
        Phase = comparisonNeeded ? BlackjackPhase.DealerTurn : BlackjackPhase.AwaitingSettlement;
    }

    void RevealDealerHand() => VisibleDealerCards = dealerHand.AsReadOnly();

    Card DrawCard() => deck[nextCard++];

    static BlackjackOutcome ResolveOutcome(BlackjackHandValue guest, BlackjackHandValue dealer)
    {
        if (guest.IsBust) return BlackjackOutcome.Loss;
        if (dealer.IsNatural) return guest.IsNatural ? BlackjackOutcome.Push : BlackjackOutcome.Loss;
        if (guest.IsNatural) return BlackjackOutcome.NaturalWin;
        if (dealer.IsBust || guest.Total > dealer.Total) return BlackjackOutcome.Win;
        return guest.Total == dealer.Total ? BlackjackOutcome.Push : BlackjackOutcome.Loss;
    }

    static Card[] ShuffledDeck(int seed)
    {
        var random = new Random(seed);
        Card[] cards = Enumerable.Range(0, DeckSize).Select(id => new Card(id)).ToArray();
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            Card card = cards[i];
            cards[i] = cards[other];
            cards[other] = card;
        }

        return cards;
    }

    static bool HasFullDeck(IEnumerable<Card> cards)
    {
        var ids = new HashSet<int>();
        foreach (Card card in cards)
        {
            if (!ids.Add(card.Id)) return false;
        }

        return ids.Count == DeckSize;
    }
}
