using System;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using Card = DealerPrototype.Card;

internal sealed partial class BlackjackTable
{
    internal const string PanelId = "blackjack";
    internal const float ActionInterval = .65f;
    internal const float DealDuration = .24f;
    const int MinimumBet = 10;
    static readonly BetOption[] Options = { new BetOption("blackjack", BetRisk.Standard) };
    static readonly BetContext Wagers = new BetContext(MinimumBet, Options);

    readonly System.Random shoeRandom, guestRandom;
    CasinoSession session;
    GuestTableSession guests;
    GuestTableSnapshot snapshot;
    BlackjackGame game;
    string roundId, wishGuestId;
    string actionKey, actionGuest;
    int? actionHandIndex;
    int roundNumber;
    int highlightedSeat = -1;
    float secondsUntilAction;
    bool dealerRevealed, recorded;
    BlackjackSkill? pendingSkill;
    float skillSecondsRemaining;
    int skillActionSerial;
    string skillNotice;
    CardFlight? cardInFlight;
    float flightSecondsRemaining;
    BlackjackPhase? previewPhase;
    BlackjackHand previewHand;

    readonly struct CardFlight
    {
        internal readonly int Seat, Hand, Index;
        internal readonly Card? Face;

        internal CardFlight(int seat, int hand, int index, Card? face)
        {
            Seat = seat;
            Hand = hand;
            Index = index;
            Face = face;
        }
    }

    internal bool IsShowingResult { get; private set; }
    internal bool CanLeave => game == null || game.Phase == BlackjackPhase.Betting || game.Phase == BlackjackPhase.Voided || recorded;
    internal bool HasInspection => snapshot?.PendingInspection != null;
    internal bool IsDealing => cardInFlight.HasValue;
    internal bool IsShowingPeek => game != null && previewPhase == game.Phase
        && previewHand == game.ActiveHand && (game.KnownShoeCard(0).HasValue || game.KnownShoeCard(1).HasValue);
    bool CanOperate => game != null && !HasInspection && !pendingSkill.HasValue && !IsDealing;
    internal bool CanDealNext => CanOperate && game.CanDealNext;
    internal bool CanRequestDealerHit => CanOperate && dealerRevealed && game.CanRequestDealerHit;
    internal bool CanStandDealer => CanOperate && dealerRevealed && game.CanStandDealer;
    int PurgeCost => session.Run.Value(UpgradeId.EmergencyPurge);
    internal int VisibleDealerCount => game == null ? 0 :
        dealerRevealed ? game.DealerCardCount : Math.Min(1, game.DealerCardCount);

    internal BlackjackTable() : this(Guid.NewGuid().GetHashCode()) { }

    internal BlackjackTable(int seed)
    {
        shoeRandom = new System.Random(seed);
        guestRandom = new System.Random(seed ^ 0x628b6c3d);
    }

    internal void Open(CasinoSession ledger)
    {
        Close();
        session = ledger;
        try { OpenBetting(); }
        catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
        {
            Close();
            Debug.LogException(error);
        }
    }

    internal void Close()
    {
        technique.Reset();
        session = null;
        guests = null;
        snapshot = null;
        game = null;
        pendingSkill = null;
        ResetCardPresentation();
        showAllShoeSkills = false;
        roundNumber = 0;
        IsShowingResult = false;
    }

    void OpenBetting()
    {
        string wishGuestName = session.WishActive && session.WishTable == BlackjackGame.AnchorId ? session.VisitorName : null;
        if (snapshot == null || snapshot.Guests.All(guest => guest.HasLeft || MaximumWager(guest) < MinimumBet))
        {
            guests = new GuestTableSession(BlackjackGame.AnchorId, RouletteTable.Catalog, BlackjackGame.SeatCount,
                Options, guestRandom.Next(), firstGuestName: session.SeatName(BlackjackGame.AnchorId));
            snapshot = guests.GetSnapshot();
        }

        wishGuestId = snapshot.Guests.FirstOrDefault(guest => !guest.HasLeft && guest.Name == wishGuestName)?.Id;
        game = new BlackjackGame(shoeRandom.Next());
        roundId = "blackjack-" + Guid.NewGuid().ToString("N");
        roundNumber++;
        dealerRevealed = recorded = IsShowingResult = false;
        pendingSkill = null;
        skillActionSerial = 0;
        skillNotice = null;
        ResetCardPresentation();

        foreach (BetDecision decision in guests.GetBetDecisions(Wagers))
        {
            GuestState guest = decision.Guest;
            int amount = Math.Min(decision.Amount, MaximumWager(guest));
            amount -= amount % 2;
            if (decision.ShouldBet && amount >= MinimumBet)
                game.TryPlaceBet(guest.Seat - 1, guest.Id, amount, guest.Chips);
        }

        SetAction(game.Seats.Count > 0 ? "Guests have placed their wagers" : "No eligible wagers");
    }

    // A double or two winning split hands can return a profit of twice the original stake.
    static int MaximumWager(GuestState guest) => Math.Min(guest.Chips, (int.MaxValue - guest.Chips) / 2);

    void ResetCardPresentation()
    {
        cardInFlight = null;
        flightSecondsRemaining = 0f;
        ClosePeek();
    }

    internal void ClosePeek()
    {
        previewPhase = null;
        previewHand = null;
    }

    internal bool LockBets()
    {
        if (game == null || session.Run.HasOffer || session.RouletteSpinsCompleted > 0 || !game.TryLockBets()) return false;
        SetAction("Wagers locked · Waiting to deal");
        return true;
    }

    internal void Tick(float seconds)
    {
        if (technique.Active)
        {
            technique.Tick(seconds);
            return;
        }
        technique.Tick(seconds);
        if (game == null || game.Phase == BlackjackPhase.Betting || game.Phase == BlackjackPhase.Voided || recorded || seconds <= 0f) return;
        if (IsDealing)
        {
            if (seconds < flightSecondsRemaining)
            {
                flightSecondsRemaining -= seconds;
                return;
            }

            seconds -= flightSecondsRemaining;
            cardInFlight = null;
            flightSecondsRemaining = 0f;
            if (seconds <= 0f) return;
        }

        if (HasInspection)
        {
            CancelSkill();
            return;
        }
        if (pendingSkill.HasValue)
        {
            skillSecondsRemaining -= seconds;
            if (skillSecondsRemaining <= 0f) CompleteSkill();
            return;
        }

        if (game.CanDealNext || (game.Phase == BlackjackPhase.DealerTurn && dealerRevealed)) return;

        secondsUntilAction -= seconds;
        if (secondsUntilAction > 0f) return;

        // Discard any backlog so a delayed frame still shows each action on its own.
        secondsUntilAction = ActionInterval;
        switch (game.Phase)
        {
            case BlackjackPhase.GuestTurns: DecideGuestAction(); break;
            case BlackjackPhase.DealerTurn:
            case BlackjackPhase.AwaitingSettlement:
                if (!dealerRevealed)
                {
                    dealerRevealed = true;
                    SetAction("Dealer reveals the hole card");
                }
                else if (game.TrySettle()) RecordResult();
                break;
            case BlackjackPhase.Settled: RecordResult(); break;
        }
    }

    internal BlackjackSkillBlock GetSkillBlock(BlackjackSkill skill)
    {
        if (HasInspection) return BlackjackSkillBlock.Inspection;
        if (pendingSkill.HasValue || IsDealing) return BlackjackSkillBlock.Busy;
        return game?.GetSkillBlock(skill, dealerRevealed) ?? BlackjackSkillBlock.RoundClosed;
    }

    internal bool TryStartSkill(BlackjackSkill skill)
    {
        if (GetSkillBlock(skill) != BlackjackSkillBlock.None) return false;

        pendingSkill = skill;
        skillSecondsRemaining = (skill == BlackjackSkill.PeekShoe ? 1.2f : skill == BlackjackSkill.DivertHit ? 1.5f : 2f)
            * session.Run.WorkMultiplier;
        skillNotice = null;
        return true;
    }

    internal bool CancelSkill()
    {
        if (!pendingSkill.HasValue) return false;
        pendingSkill = null;
        skillSecondsRemaining = 0f;
        skillNotice = "Action canceled";
        secondsUntilAction = Math.Max(secondsUntilAction, ActionInterval);
        return true;
    }

    void CompleteSkill()
    {
        BlackjackSkill skill = pendingSkill.Value;
        pendingSkill = null;
        skillSecondsRemaining = 0f;
        secondsUntilAction = ActionInterval;
        if (!game.TryApplySkill(skill, dealerRevealed))
        {
            skillNotice = "Skill window closed";
            return;
        }

        skillNotice = "Skill complete";
        int baseExposure = skill == BlackjackSkill.PeekShoe ? 2 : skill == BlackjackSkill.DivertHit ? 6 : 10;
        int exposure = Mathf.RoundToInt(baseExposure * session.Run.ExposureMultiplier(skill: true));
        guests.ObserveAction(roundId + "-skill-" + ++skillActionSerial,
            snapshot.Guests.Where(guest => !guest.HasLeft).Select(guest => guest.Id).ToArray(), exposure);
        snapshot = guests.GetSnapshot();
        if (HasInspection) session.NoteInspection();
        if (skill == BlackjackSkill.PeekShoe)
        {
            previewPhase = game.Phase;
            previewHand = game.ActiveHand;
        }
    }

    internal bool TryPurgeInspection()
    {
        var inspection = snapshot?.PendingInspection;
        if (inspection == null || !session.SpendCredits(PurgeCost)) return false;

        guests.ResolveInspection(inspection.Id, confirmed: false);
        snapshot = guests.GetSnapshot();
        skillNotice = "Trace cleared";
        return true;
    }

    internal bool TryConfirmInspection()
    {
        var inspection = snapshot?.PendingInspection;
        if (inspection == null || !game.TryVoid()) return false;

        CancelSkill();
        ResetCardPresentation();
        guests.ResolveInspection(inspection.Id, confirmed: true);
        snapshot = guests.GetSnapshot();
        session.RecordRunStrike();
        skillNotice = null;
        SetAction("Tampering confirmed · hand voided");
        return true;
    }

    BlackjackSeat NextRecipient()
    {
        if (game.PendingDeal != BlackjackDealRequest.Initial) return game.ActiveGuest;
        int index = (BlackjackGame.DeckSize - game.CardsRemaining) % (game.Seats.Count + 1);
        return index < game.Seats.Count ? game.Seats[index] : null;
    }

    internal bool TryDealNext()
    {
        if (!CanDealNext) return false;

        BlackjackDealRequest request = game.PendingDeal;
        BlackjackSeat seat = NextRecipient();
        BlackjackHand hand = request == BlackjackDealRequest.Initial ? seat?.Hands[0] : game.ActiveHand;
        int handIndex = game.ActiveHandIndex ?? 0;
        int cardIndex = hand?.Cards.Count ?? game.DealerCardCount;
        if (!game.TryDealNext()) return false;

        Card? face = hand != null ? hand.Cards[cardIndex] :
            cardIndex < VisibleDealerCount ? game.VisibleDealerCards[cardIndex] : (Card?)null;
        cardInFlight = new CardFlight(seat?.Seat ?? -1, handIndex, cardIndex, face);
        flightSecondsRemaining = DealDuration;
        secondsUntilAction = ActionInterval;
        switch (request)
        {
            case BlackjackDealRequest.Initial:
                if (seat != null) SetAction("{0} is dealt a card", seat);
                else SetAction(game.DealerCardCount == 1 ? "Dealer receives the upcard" : "Dealer receives a face-down card");
                break;
            case BlackjackDealRequest.Split:
                SetAction("{0} receives a split card", seat);
                break;
            case BlackjackDealRequest.DealerHit:
                SetAction(game.Phase == BlackjackPhase.AwaitingSettlement ? "Dealer draws and busts" : "Dealer draws a card");
                break;
            default:
                SetAction(hand.Value.IsBust ? "{0} draws and busts" : hand.IsDoubled ? "{0} draws once and stands" : "{0} draws a card", seat);
                break;
        }
        return true;
    }

    internal bool TryRequestDealerHit()
    {
        if (!CanRequestDealerHit || !game.TryRequestDealerHit()) return false;

        SetAction("Dealer hit · Waiting to deal");
        return true;
    }

    internal bool TryStandDealer()
    {
        if (!CanStandDealer || !game.TryStandDealer()) return false;

        SetAction("Dealer stands");
        secondsUntilAction = ActionInterval;
        return true;
    }

    void DecideGuestAction()
    {
        BlackjackSeat seat = game.ActiveGuest;
        BlackjackHand hand = game.ActiveHand;
        Card upcard = game.VisibleDealerCards[0];
        string personality = snapshot.Guests[seat.Seat].Personality;
        if (game.CanSplit(seat.Seat) && ShouldSplit(hand.Cards[0].Rank, upcard) && game.TrySplit(seat.Seat))
        {
            SetAction("{0} splits", seat);
            return;
        }
        if (game.CanDouble(seat.Seat) && ShouldDouble(hand.Value, upcard, personality) && game.TryDouble(seat.Seat))
        {
            SetAction("{0} doubles", seat);
            return;
        }

        if (ShouldHit(hand.Value, upcard, personality) && game.TryRequestGuestHit(seat.Seat))
            SetAction("{0} asks for a hit", seat);
        else
        {
            int? handIndex = game.ActiveHandIndex;
            if (game.TryStand(seat.Seat)) SetAction("{0} · Hand {1} stands", seat, handIndex);
        }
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

    // The policy receives only this guest's hand value, the upcard and their own traits.
    internal static bool ShouldHit(BlackjackHandValue hand, Card dealerUpcard, string personality)
    {
        int dealerRank = dealerUpcard.Rank;
        int risk = RiskPreference(personality);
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

    void RecordResult()
    {
        var settlements = game.SeatSettlements.Select(result => new RoundSettlement(result.GuestId,
            result.ChipDelta > 0 ? GuestRoundOutcome.Win : result.ChipDelta < 0 ? GuestRoundOutcome.Loss : GuestRoundOutcome.Push,
            checked((int)result.ChipDelta))).ToArray();
        if (!session.RecordBlackjackRound(roundId, game, wishGuestId)) return;

        guests.SettleRound(roundId, settlements);
        snapshot = guests.GetSnapshot();
        recorded = IsShowingResult = true;
        SetAction("Hand settled");
    }

    void SetAction(string key, BlackjackSeat seat = null, int? handIndex = null)
    {
        if (previewPhase != game.Phase || previewHand != game.ActiveHand) ClosePeek();
        actionKey = key;
        actionHandIndex = handIndex;
        highlightedSeat = seat?.Seat ?? -1;
        actionGuest = seat == null ? null : snapshot.Guests[seat.Seat].Name;
    }

    internal void ShowUpgrades() => IsShowingResult = false;

    internal void ContinueAfterReward()
    {
        if (recorded && !session.Run.HasOffer) OpenBetting();
    }
}
