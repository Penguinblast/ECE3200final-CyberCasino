using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DealerPrototype;

static class BlackjackTests
{
    static int checks;

    public static void Main(string[] args)
    {
        BetsAndDealOrder();
        SeveralAces();
        DealerChoosesHitOrStand();
        DealerNaturalEndsGuestTurns();
        NaturalBeatsDrawnTwentyOne();
        GuestBustLosesEvenWhenDealerBusts();
        DealerSkipsUnneededDraws();
        AllSeatsPush();
        MixedResultsSettleOnce();
        ExactLargePayouts();
        FixedDeckValidation();
        PeekKnowledgeFollowsTheHoleCard();
        DivertedHitUsesSecondCard();
        BuriedCardMovesToBottom();
        SplitHandsSettleSeparately();
        SplitAcesGetOneCard();
        DoubleDrawsExactlyOnce();
        ExtraWagerLegality();
        HitStrategy(args[0]);
        TargetedStrategyTraining();
        SeededRounds();
        Console.WriteLine("PASS: " + checks + " blackjack checks (including 64 seeded rounds)");
    }

    static void HitStrategy(string path)
    {
        string asset = File.ReadAllText(path);
        var generated = BlackjackHitStrategy.Parse(asset);
        Check(generated != null && generated.Serialize() == asset.Replace("\r\n", "\n"),
            "The shipped Unity resource is a versioned strategy table");
        var hardThirteen = new BlackjackHandValue(FixedDeck("TC", "3C").Take(2).ToArray());
        var softThirteen = new BlackjackHandValue(FixedDeck("AC", "2C").Take(2).ToArray());
        Card five = FixedDeck("5C").First();
        Card ten = FixedDeck("TS").First();
        Card queen = FixedDeck("QD").First();
        Card ace = FixedDeck("AS").First();
        Check(!BlackjackGuestPolicy.ShouldHit(hardThirteen, five, "胆大", generated) &&
            BlackjackGuestPolicy.ShouldHit(hardThirteen, ten, "", generated) &&
            BlackjackGuestPolicy.ShouldHit(softThirteen, five, "", generated),
            "The shipped policy stands on hard 13 vs 5 and hits hard 13 vs 10 and soft 13 vs 5");
        Check(generated.TryChooseHit(hardThirteen, ten, 0, out bool hitHard) && hitHard &&
            generated.TryChooseHit(softThirteen, five, 0, out bool hitSoft) && hitSoft,
            "The generated resource supports hard 13 vs 10 and soft 13 vs 5 directly");
        int key = BlackjackHitStrategy.Key(hardThirteen, ten);
        Check(key == BlackjackHitStrategy.Key(hardThirteen, queen) && key != BlackjackHitStrategy.Key(hardThirteen, ace) &&
            BlackjackHitStrategy.Key(hardThirteen, five) != BlackjackHitStrategy.Key(softThirteen, five),
            "Ten-value faces share a strategy column and ace and soft hands have their own cells");

        var sample = BlackjackHitStrategy.Parse("blackjack-hit-v1\n" + key + ",s\n");
        Check(!BlackjackGuestPolicy.ShouldHit(hardThirteen, ten, "", sample) &&
            !BlackjackGuestPolicy.ShouldHit(hardThirteen, ten, "谨慎", sample) &&
            BlackjackGuestPolicy.ShouldHit(hardThirteen, ten, "胆大", sample),
            "A near-equivalent cell lets personality break the tie");
        sample.Set(key, 'S');
        Check(!BlackjackGuestPolicy.ShouldHit(hardThirteen, ten, "胆大", sample),
            "A supported direction overrides personality across the table");
        Check(!sample.TryChooseHit(hardThirteen, five, 0, out _) &&
            BlackjackGuestPolicy.ShouldHit(hardThirteen, five, "胆大", sample) ==
            BlackjackGuestPolicy.ShouldHit(hardThirteen, five, "胆大"),
            "An absent cell uses the legacy decision for that personality");
        Check(BlackjackHitStrategy.Parse("wrong-version\n") == null &&
            BlackjackHitStrategy.Parse("blackjack-hit-v1\n130,H\n130,S\n") == null,
            "Unsupported or malformed resources fall back as a whole");
    }

    static void TargetedStrategyTraining()
    {
        var rareFallback = new BlackjackMonteCarlo.Estimate();
        var commonFallback = new BlackjackMonteCarlo.Estimate();
        var clearMistake = new BlackjackMonteCarlo.Estimate();
        var nearTie = new BlackjackMonteCarlo.Estimate();
        var noisy = new BlackjackMonteCarlo.Estimate();

        AddObservation(rareFallback, true, 0.90);
        for (int round = 0; round < 40; round++)
        {
            AddObservation(commonFallback, true, 0.02);
            AddObservation(clearMistake, false, 0.18);
            AddObservation(nearTie, false, 0.005);
            AddObservation(noisy, false, round % 2 == 0 ? 1 : -0.9);
        }

        bool[] selected = BlackjackMonteCarlo.SelectTargets(
            new[] { rareFallback, commonFallback, clearMistake, nearTie }, 10, 0.01, 2);
        Check(!selected[0] && selected[1] && selected[2] && !selected[3],
            "Targeting reserves space for a common fallback and penalizes rare or low-impact observations");
        Check(BlackjackMonteCarlo.UpdatedChoice('H', clearMistake, true, 10, 0.04, 0.01) == 'S' &&
            BlackjackMonteCarlo.UpdatedChoice('\0', clearMistake, true, 10, 0.04, 0.01) == 'S',
            "Reliable, valuable improvements replace both existing actions and fallbacks");
        Check(BlackjackMonteCarlo.UpdatedChoice('H', clearMistake, false, 10, 0.04, 0.01) == 'H' &&
            BlackjackMonteCarlo.UpdatedChoice('H', clearMistake, true, 10, 0.04, 0.20) == 'H' &&
            BlackjackMonteCarlo.UpdatedChoice('h', nearTie, true, 10, 0.04, 0.01) == 'h',
            "Untargeted actions, gains below the configured minimum, and personality ties stay intact");
        Check(BlackjackMonteCarlo.UpdatedChoice('\0', rareFallback, true, 10, 0.04, 0.01) == '\0' &&
            BlackjackMonteCarlo.UpdatedChoice('\0', noisy, true, 10, 0.04, 0.01) == '\0',
            "Uncertain observations preserve the existing fallback");
        Check(BlackjackMonteCarlo.CanPromote(0.01, -0.04, -0.05) &&
            !BlackjackMonteCarlo.CanPromote(0, -0.04, -0.05) &&
            !BlackjackMonteCarlo.CanPromote(0.01, -0.06, -0.05),
            "Release requires both a positive holdout lower bound and acceptable skill availability");
    }

    static void AddObservation(BlackjackMonteCarlo.Estimate estimate, bool fallback, double standGain)
    {
        var sample = new BlackjackMonteCarlo.RoundSample();
        sample.Add(true, fallback, 0, standGain);
        estimate.AddRound(sample);
    }

    static void BetsAndDealOrder()
    {
        var game = new BlackjackGame(FixedDeck("2C", "3C", "4C", "5C", "6C", "7C", "8C", "9C", "TC", "JC"));
        Check(!game.TryLockBets() && !game.TryDealNext() && !game.TrySettle(), "An empty table cannot start or settle");
        Check(!game.TryPlaceBet(-1, "guest", 10, 100) && !game.TryPlaceBet(3, "guest", 10, 100),
            "Only three seat indices are valid");
        Check(!game.TryPlaceBet(0, " ", 10, 100) && !game.TryPlaceBet(0, "guest", 0, 100) &&
            !game.TryPlaceBet(0, "guest", -2, 100) && !game.TryPlaceBet(0, "guest", 9, 100) &&
            !game.TryPlaceBet(0, "guest", 12, 10), "Wagers require a guest and a positive, affordable even amount");

        Bet(game, 2, 10);
        Check(!game.TryPlaceBet(2, "other", 10, 100) && !game.TryPlaceBet(1, "guest-2", 10, 100),
            "Each seat and guest can only wager once");
        Bet(game, 0, 12);
        Bet(game, 1, 14);
        Check(game.TryLockBets() && !game.TryLockBets() && !game.TryPlaceBet(1, "other", 10, 100),
            "Locking wagers is irreversible within the round");
        Check(game.Phase == BlackjackPhase.InitialDeal && game.CardsRemaining == 52 && game.ActiveGuest == null,
            "Locking starts the deal without drawing a card");
        Check(!game.TryStand(0) && !game.TryRequestGuestHit(0) && !game.TryRequestDealerHit() && !game.TryStandDealer(),
            "Only the initial deal can advance now");

        for (int draw = 1; draw <= 8; draw++)
        {
            Check(game.TryDealNext() && game.CardsRemaining == 52 - draw && game.HasValidCardInventory(),
                "Each initial deal draws one card and preserves inventory");
        }

        Check(game.Seats.Select(seat => Faces(seat.Cards)).SequenceEqual(new[] { "2C 6C", "3C 7C", "4C 8C" }),
            "Cards go to guests in seat order on both passes regardless of bet order");
        Check(game.DealerCardCount == 2 && Faces(game.VisibleDealerCards) == "5C", "Only the dealer's upcard is exposed");
        Check(game.ActiveGuest.Seat == 0 && !game.TryDealNext() && !game.TryRequestGuestHit(1) && !game.TryStand(2) &&
            !game.TrySettle() && game.CardsRemaining == 44, "Out-of-turn inputs cannot deal, skip a guest, or settle");

        Check(game.TryRequestGuestHit(0) && game.CardsRemaining == 44 && !game.TryRequestGuestHit(0) && !game.TryStand(0),
            "A confirmed guest hit waits in place without dealing or accepting a second action");
        Check(game.TryDealNext() && !game.TryDealNext() && game.CardsRemaining == 43 &&
            game.ActiveGuest.Seat == 0 && Faces(game.Seats[0].Cards) == "2C 6C TC",
            "One deal consumes the request and a nonterminal hit keeps the same guest active");
        Check(game.TryStand(0) && !game.TryStand(0) && game.ActiveGuest.Seat == 1 && game.TryStand(1) &&
            game.ActiveGuest.Seat == 2 && game.TryStand(2), "The dealer waits for all guest turns in order");
        Check(game.Phase == BlackjackPhase.DealerTurn && Faces(game.VisibleDealerCards) == "5C 9C",
            "The hole card is exposed before a required dealer draw");
        Check(DealerHitAndDeal(game) && game.Phase == BlackjackPhase.AwaitingSettlement &&
            Faces(game.VisibleDealerCards) == "5C 9C JC" && !game.TryRequestDealerHit() && !game.TryDealNext() &&
            !game.TryStandDealer(), "A dealer bust stops all actions");
        Check(game.TrySettle() && !game.TrySettle() && game.HouseNetChips == -36 && game.HasValidCardInventory(),
            "All surviving seats receive even-money profit on a dealer bust");
    }

    static void SeveralAces()
    {
        BlackjackGame game = Deal(new[] { 10 }, "AC", "6C", "AD", "TC", "AH", "9C", "8C", "3D");
        BlackjackSeat guest = game.ActiveGuest;
        Check(guest.Value.Total == 12 && guest.Value.IsSoft && !guest.Value.IsNatural, "Two aces make soft 12");
        Check(GuestHitAndDeal(game, 0) && guest.Value.Total == 13 && guest.Value.IsSoft, "Three aces make soft 13");
        Check(GuestHitAndDeal(game, 0) && guest.Value.Total == 12 && !guest.Value.IsSoft, "Demote the soft ace to avoid a bust");
        Check(GuestHitAndDeal(game, 0) && guest.Value.Total == 20 && !guest.Value.IsBust && game.TryStand(0),
            "Several demoted aces can still make a live hard hand");
        Check(DealerHitAndDeal(game) && game.TryStandDealer() && game.TrySettle(), "Dealer draws up to 19 and stands");
        Result(game, 0, BlackjackOutcome.Win, 10);
    }

    static void DealerChoosesHitOrStand()
    {
        BlackjackGame initialSoft = Deal(new[] { 10 }, "9C", "AC", "8C", "6C", "KC");
        Check(initialSoft.TryStand(0) && initialSoft.CanRequestDealerHit && initialSoft.CanStandDealer && !initialSoft.CanDealNext &&
            initialSoft.TryStandDealer() && initialSoft.CardsRemaining == 48, "The dealer may stand on an initial soft 17");
        Check(initialSoft.TrySettle() && !initialSoft.TrySettle(), "Soft 17 and hard 17 can be compared once");
        Result(initialSoft, 0, BlackjackOutcome.Push, 0);

        BlackjackGame low = Deal(new[] { 10 }, "9C", "9D", "9H", "7C");
        Check(low.TryStand(0) && low.TryStandDealer() && low.CardsRemaining == 48 && low.TrySettle(),
            "The dealer may stand on 16 without drawing");
        Result(low, 0, BlackjackOutcome.Win, 10);

        BlackjackGame hardSeventeen = Deal(new[] { 10 }, "9C", "9D", "9H", "8C", "4C");
        Check(hardSeventeen.TryStand(0) && !hardSeventeen.TryDealNext() && hardSeventeen.TryRequestDealerHit() &&
            hardSeventeen.CardsRemaining == 48 && !hardSeventeen.TryRequestDealerHit() && !hardSeventeen.TryStandDealer(),
            "Hitting on 17 registers a single pending request and blocks standing until it is dealt");
        Check(hardSeventeen.TryDealNext() && hardSeventeen.CardsRemaining == 47 && !hardSeventeen.TryDealNext() &&
            !hardSeventeen.TryRequestDealerHit() && hardSeventeen.TryStandDealer() && hardSeventeen.TrySettle(),
            "At a drawn 21 the dealer must explicitly stand and cannot draw again");
        Result(hardSeventeen, 0, BlackjackOutcome.Loss, -10);
    }

    static void DealerNaturalEndsGuestTurns()
    {
        foreach (string upcard in new[] { "AD", "QD" })
        {
            string holeCard = upcard == "AD" ? "QD" : "AD";
            BlackjackGame game = Deal(new[] { 10, 12 }, "AC", "9C", upcard, "KC", "9D", holeCard, "3C");
            Check(game.Phase == BlackjackPhase.AwaitingSettlement && game.ActiveGuest == null &&
                game.VisibleDealerCards.Count == 2 && !game.TryRequestGuestHit(1) && !game.TryRequestDealerHit() && !game.TryDealNext(),
                "Dealer checks an ace or a ten-value upcard immediately after the initial deal");
            Check(game.TrySettle() && game.HouseNetChips == 12, "A dealer natural settles without any further cards");
            Result(game, 0, BlackjackOutcome.Push, 0);
            Result(game, 1, BlackjackOutcome.Loss, -12);
        }
    }

    static void NaturalBeatsDrawnTwentyOne()
    {
        BlackjackGame game = Deal(new[] { 10, 20 }, "AC", "TC", "7D", "KC", "9C", "4D", "TD");
        Check(game.Seats[0].Value.IsNatural && game.ActiveGuest.Seat == 1 && !game.TryRequestGuestHit(0), "A guest natural needs no turn");
        Check(game.TryStand(1) && DealerHitAndDeal(game) && Faces(game.VisibleDealerCards) == "7D 4D TD" &&
            game.TryStandDealer() && game.TrySettle(),
            "Dealer draws to 21 while another guest still needs a comparison");
        Result(game, 0, BlackjackOutcome.NaturalWin, 15);
        Result(game, 1, BlackjackOutcome.Loss, -20);
        Check(game.HouseNetChips == 5, "A natural pays 3:2 even against a drawn dealer 21");

        BlackjackGame ordinary = Deal(new[] { 10 }, "7C", "TC", "4C", "8C", "TD", "3D");
        Check(GuestHitAndDeal(ordinary, 0) && ordinary.Seats[0].Value.Total == 21 && !ordinary.Seats[0].Value.IsNatural &&
            ordinary.ActiveGuest == null && ordinary.TryStandDealer() && ordinary.TrySettle(), "A guest's drawn 21 automatically ends the turn");
        Result(ordinary, 0, BlackjackOutcome.Win, 10);
    }

    static void GuestBustLosesEvenWhenDealerBusts()
    {
        BlackjackGame game = Deal(new[] { 10, 16 }, "TC", "9C", "6C", "5C", "8C", "TD", "JC", "KC");
        Check(GuestHitAndDeal(game, 0) && game.Seats[0].Value.IsBust && game.ActiveGuest.Seat == 1,
            "A busted guest immediately yields to the next seat");
        Check(game.TryStand(1) && DealerHitAndDeal(game) && Faces(game.VisibleDealerCards) == "6C TD KC" && game.TrySettle(),
            "The dealer also busts while resolving the live seat");
        Result(game, 0, BlackjackOutcome.Loss, -10);
        Result(game, 1, BlackjackOutcome.Win, 16);
    }

    static void DealerSkipsUnneededDraws()
    {
        BlackjackGame allBust = Deal(new[] { 10 }, "TC", "5C", "6C", "9C", "8C", "2D");
        Check(GuestHitAndDeal(allBust, 0) && allBust.Phase == BlackjackPhase.AwaitingSettlement && !allBust.TryRequestDealerHit() &&
            allBust.CardsRemaining == 47 && allBust.TrySettle(), "Dealer skips hitting 14 when every guest busts");
        Result(allBust, 0, BlackjackOutcome.Loss, -10);

        BlackjackGame allNatural = Deal(new[] { 10 }, "AC", "5C", "KC", "9C", "7C");
        Check(allNatural.Phase == BlackjackPhase.AwaitingSettlement && !allNatural.TryRequestDealerHit() &&
            allNatural.CardsRemaining == 48 && allNatural.TrySettle(), "A resolved guest natural also needs no dealer draw");
        Result(allNatural, 0, BlackjackOutcome.NaturalWin, 15);
    }

    static void AllSeatsPush()
    {
        BlackjackGame game = Deal(new[] { 10, 12, 14 }, "TC", "TD", "KC", "QC", "8C", "8D", "8H", "8S");
        Check(game.TryStand(0) && game.TryStand(1) && game.TryStand(2) && game.TryStandDealer() && game.TrySettle(),
            "Three tied seats settle at once");
        for (int seat = 0; seat < 3; seat++) Result(game, seat, BlackjackOutcome.Push, 0);
        Check(game.HouseNetChips == 0, "All pushes leave the house ledger unchanged");
    }

    static void MixedResultsSettleOnce()
    {
        BlackjackGame game = Deal(new[] { 14, 8, 20 }, "TC", "KC", "9C", "6C", "6D", "QD", "9D", "4C", "TD", "2D", "6H");
        Check(GuestHitAndDeal(game, 0) && game.TryStand(1) && game.TryStand(2) && DealerHitAndDeal(game) &&
            game.Phase == BlackjackPhase.DealerTurn && !game.TrySettle(), "The dealer draws from 10 to 12 and can draw again");
        Check(DealerHitAndDeal(game) && game.TryStandDealer() && game.TrySettle(),
            "The dealer stops at 18 and the round settles");
        Result(game, 0, BlackjackOutcome.Loss, -14);
        Result(game, 1, BlackjackOutcome.Win, 8);
        Result(game, 2, BlackjackOutcome.Push, 0);
        Check(game.HouseNetChips == 6 && game.HouseNetChips == -game.Settlements.Sum(result => result.ChipDelta),
            "House net is the negative of the guest net changes");
        IReadOnlyList<BlackjackSettlement> settled = game.Settlements;
        Check(!game.TrySettle() && !game.TryLockBets() && !game.TryDealNext() && !game.TryRequestDealerHit() &&
            !game.TryRequestGuestHit(1) && !game.TryStand(1) && ReferenceEquals(settled, game.Settlements) && game.HouseNetChips == 6,
            "Repeated actions cannot resettle or change a finished round");
    }

    static void ExactLargePayouts()
    {
        int wager = int.MaxValue - 1;
        BlackjackGame game = Deal(new[] { wager, wager, wager }, "AC", "AD", "AH", "5C", "TC", "QD", "KH", "9C");
        Check(game.TrySettle(), "The full range of affordable even int wagers can settle");
        foreach (BlackjackSettlement result in game.Settlements)
            Check(result.Outcome == BlackjackOutcome.NaturalWin && result.ChipDelta == 3221225469L,
                "Natural profit stays exact above the int range");
        Check(game.HouseNetChips == -9663676407L, "House net stays exact above the int range");
    }

    static void FixedDeckValidation()
    {
        Card[] deck = FixedDeck("AC");
        RejectDeck(deck.Take(51).ToArray());
        RejectDeck(deck.Concat(new[] { deck[0] }).ToArray());
        var game = new BlackjackGame(deck);
        deck[0] = deck[1];
        RejectDeck(deck);
        Bet(game, 1, 10);
        Check(game.TryLockBets() && game.TryDealNext() && Faces(game.Seats[0].Cards) == "AC" && game.HasValidCardInventory(),
            "A fixed deck is validated and copied, and an empty seat is skipped");
    }

    static void DivertedHitUsesSecondCard()
    {
        string[] order = { "TC", "9C", "6C", "8C", "5C", "TD" };
        BlackjackGame normal = Deal(new[] { 10 }, order);
        Check(GuestHitAndDeal(normal, 0) && normal.TryStandDealer() && normal.TrySettle(), "The normal hit makes 21 and wins");
        Result(normal, 0, BlackjackOutcome.Win, 10);

        BlackjackGame diverted = Deal(new[] { 10 }, order);
        Check(!diverted.KnownShoeCard(0).HasValue && !diverted.TryApplySkill(BlackjackSkill.DivertHit, false) &&
            !diverted.TryApplySkill(BlackjackSkill.BuryTop, true) && diverted.InterventionsLeft == 1,
            "Without a confirmed hit the shoe stays hidden and neither manipulation can be spent");
        Check(diverted.TryApplySkill(BlackjackSkill.PeekShoe, false) && diverted.PeeksLeft == 1 &&
            diverted.KnownShoeCard(0)?.ToString() == "5C" && diverted.KnownShoeCard(1)?.ToString() == "TD" &&
            !diverted.KnownShoeCard(2).HasValue && !diverted.KnownShoeCard(-1).HasValue, "Peek exposes only the actual top two IDs");
        Check(diverted.TryRequestGuestHit(0) && !diverted.TryRequestGuestHit(0) && !diverted.TryStand(0) &&
            diverted.TryApplySkill(BlackjackSkill.DivertHit, false) && diverted.InterventionsLeft == 0 &&
            !diverted.TryApplySkill(BlackjackSkill.DivertHit, false) &&
            diverted.GetSkillBlock(BlackjackSkill.BuryTop, true) == BlackjackSkillBlock.NoCharges &&
            diverted.CardsRemaining == 48 && diverted.KnownShoeCard(0)?.ToString() == "5C",
            "One shared charge arms the second-card draw without drawing or replacing the first card");
        Check(diverted.TryDealNext() && !diverted.TryDealNext() && diverted.Seats[0].Cards.Last().ToString() == "TD" &&
            diverted.KnownShoeCard(0)?.ToString() == "5C" && !diverted.KnownShoeCard(1).HasValue &&
            diverted.TrySettle() && diverted.HasValidCardInventory(), "The second card really busts the guest; knowledge stays with the first card");
        Result(diverted, 0, BlackjackOutcome.Loss, -10);
    }

    static void PeekKnowledgeFollowsTheHoleCard()
    {
        var game = new BlackjackGame(FixedDeck("TC", "9C", "6C", "8C", "5C"));
        Bet(game, 0, 10);
        Check(game.TryLockBets() && game.TryDealNext() && game.TryDealNext() && game.TryDealNext(),
            "Deal the first three cards before peeking");
        Check(game.TryApplySkill(BlackjackSkill.PeekShoe, false) && game.KnownShoeCard(0)?.ToString() == "8C" &&
            !game.KnownDealerHoleCard.HasValue, "A known shoe card is not yet a known hole card");
        Check(game.TryDealNext() && game.KnownDealerHoleCard?.ToString() == "8C" &&
            Faces(game.VisibleDealerCards) == "9C" && game.KnownShoeCard(0)?.ToString() == "5C" &&
            !game.KnownShoeCard(1).HasValue && game.HasValidCardInventory(),
            "The real hole card remains publicly face down while prior player knowledge follows its ID");
    }

    static void BuriedCardMovesToBottom()
    {
        string[] order = { "TC", "9C", "QC", "7C", "TD", "5C" };
        BlackjackGame normal = Deal(new[] { 10 }, order);
        Check(normal.TryStand(0) && DealerHitAndDeal(normal) && normal.TrySettle(), "Without burying, the dealer busts on a ten");
        Result(normal, 0, BlackjackOutcome.Win, 10);

        BlackjackGame buried = Deal(new[] { 10 }, order);
        Check(buried.TryStand(0) && !buried.TryApplySkill(BlackjackSkill.BuryTop, true) &&
            buried.TryRequestDealerHit() && !buried.TryApplySkill(BlackjackSkill.BuryTop, false) &&
            buried.GetSkillBlock(BlackjackSkill.BuryTop, true) == BlackjackSkillBlock.None,
            "The dealer must reveal the hole card and request a hit");
        Check(buried.TryApplySkill(BlackjackSkill.PeekShoe, true) && buried.TryApplySkill(BlackjackSkill.BuryTop, true) &&
            buried.KnownShoeCard(0)?.ToString() == "5C" && buried.KnownShoeCard(buried.CardsRemaining - 1)?.ToString() == "TD" &&
            !buried.KnownShoeCard(1).HasValue && buried.HasValidCardInventory(), "The buried ID follows the real card to the bottom");
        Check(buried.TryApplySkill(BlackjackSkill.PeekShoe, true) && !buried.TryApplySkill(BlackjackSkill.PeekShoe, true) &&
            !buried.TryApplySkill(BlackjackSkill.DivertHit, true) && !buried.TryApplySkill(BlackjackSkill.BuryTop, true),
            "Both peek charges and the single shared manipulation charge are enforced");
        Check(buried.CardsRemaining == 48 && buried.TryDealNext() && !buried.TryDealNext() &&
            buried.VisibleDealerCards.Last().ToString() == "5C" && buried.TryStandDealer() &&
            buried.TrySettle() && buried.HasValidCardInventory(), "One manual deal uses the rotated shoe and makes 21");
        Result(buried, 0, BlackjackOutcome.Loss, -10);
    }

    static BlackjackGame WithBankroll(int chips, params string[] order)
    {
        var game = new BlackjackGame(FixedDeck(order));
        Check(game.TryPlaceBet(0, "guest-0", 10, chips), "Seat can afford the original wager");
        DealInitialCards(game);
        return game;
    }

    static void SplitHandsSettleSeparately()
    {
        var game = WithBankroll(20, "8C", "9C", "8D", "9D", "8S", "3C", "9S");
        BlackjackSeat seat = game.ActiveGuest;
        Check(game.CanSplit(0) && game.TrySplit(0) && seat.CommittedWager == 20 && seat.Hands.Count == 2 &&
            Faces(seat.Hands[0].Cards) == "8C" && Faces(seat.Hands[1].Cards) == "8D" && game.HasValidCardInventory(),
            "Split moves the two real cards into separate hands and reserves an equal stake");
        Check(!game.TryRequestGuestHit(0) && !game.TryStand(0) && game.TryDealNext() && !game.TryDealNext() &&
            !game.CanDouble(0) && !game.CanSplit(0) && game.ActiveHandIndex == 0,
            "A split hand receives its starter card, then cannot double or re-split even after drawing another eight");
        Check(GuestHitAndDeal(game, 0) && Faces(seat.Hands[0].Cards) == "8C 8S 3C" && game.TryStand(0) &&
            game.ActiveHandIndex == 1 && seat.Hands[1].Cards.Count == 1 && game.TryDealNext() && !game.TryDealNext() &&
            Faces(seat.Hands[1].Cards) == "8D 9S" && game.TryStand(0), "Play each split hand to completion in order");
        Check(game.TryStandDealer() && game.TrySettle() && !game.TrySettle() && game.HasValidCardInventory() && game.Settlements.Count == 2 &&
            game.Settlements[0].HandIndex == 0 && game.Settlements[0].Outcome == BlackjackOutcome.Win &&
            game.Settlements[0].ChipDelta == 10 && game.Settlements[1].HandIndex == 1 &&
            game.Settlements[1].Outcome == BlackjackOutcome.Loss && game.Settlements[1].ChipDelta == -10 &&
            game.SeatSettlements.Single().ChipDelta == 0 && game.HouseNetChips == 0,
            "One winning and one losing hand cancel at the seat and house ledgers");
    }

    static void SplitAcesGetOneCard()
    {
        var game = WithBankroll(20, "AC", "9C", "AD", "8C", "TC", "9D", "3C");
        Check(BlackjackGuestPolicy.ApplyWagerAction(game, "") == BlackjackDealRequest.Split &&
            game.TryDealNext() && game.CardsRemaining == 47 &&
            game.ActiveHandIndex == 1 && !game.TryRequestGuestHit(0) && !game.TryApplySkill(BlackjackSkill.DivertHit, false) &&
            game.TryDealNext() && !game.TryDealNext() && game.ActiveHand == null && game.CardsRemaining == 46,
            "Each split ace receives exactly one card, with no further guest action");
        Check(game.TryStandDealer() && game.TrySettle() && game.Settlements.All(result => result.Outcome == BlackjackOutcome.Win && result.ChipDelta == 10) &&
            game.SeatSettlements.Single().ChipDelta == 20 && game.HouseNetChips == -20 && game.HasValidCardInventory(),
            "A split ace and ten is an even-money 21, and both wins aggregate into one seat delta");
    }

    static void DoubleDrawsExactlyOnce()
    {
        var busted = WithBankroll(20, "7C", "9C", "8D", "8C", "TC");
        Check(busted.TryDouble(0) && busted.PendingDeal == BlackjackDealRequest.Double && busted.ActiveHand.IsDoubled && busted.ActiveHand.Wager == 20 &&
            busted.CardsRemaining == 48 && !busted.TryDouble(0) && !busted.TryStand(0) &&
            !busted.TryApplySkill(BlackjackSkill.DivertHit, false), "Doubling commits a matched wager and queues a mandatory card");
        Check(busted.TryDealNext() && !busted.TryDealNext() && busted.CardsRemaining == 47 &&
            busted.Seats[0].Value.IsBust && busted.TrySettle(),
            "The single double card busts the hand and ends the turn");
        Result(busted, 0, BlackjackOutcome.Loss, -20);

        var live = WithBankroll(20, "5C", "9C", "6D", "8C", "7C", "TC");
        Check(BlackjackGuestPolicy.ApplyWagerAction(live, "") == BlackjackDealRequest.Double &&
            live.TryDealNext() && !live.TryDealNext() && live.Seats[0].Value.Total == 18 &&
            live.CardsRemaining == 47 && live.TryStandDealer() && live.TrySettle() && live.HasValidCardInventory(),
            "A surviving double still stands after one card");
        Result(live, 0, BlackjackOutcome.Win, 20);
    }

    static void ExtraWagerLegality()
    {
        var poor = WithBankroll(19, "8C", "9C", "8D", "8H", "2C");
        Check(!poor.CanSplit(0) && !poor.TrySplit(0) && !poor.CanDouble(0) && !poor.TryDouble(0) &&
            poor.Seats[0].CommittedWager == 10 && poor.CardsRemaining == 48 && GuestHitAndDeal(poor, 0),
            "Insufficient funds reject both actions and leave the original hand playable");
        var hit = WithBankroll(30, "5C", "9C", "6D", "8C", "2C");
        Check(!hit.CanSplit(0) && GuestHitAndDeal(hit, 0) && !hit.CanDouble(0) && !hit.CanSplit(0),
            "Unequal point values cannot split, and an already-hit hand cannot raise its wager");
        var tens = WithBankroll(20, "JC", "9C", "QD", "8C", "2C");
        Check(tens.CanSplit(0) && tens.TrySplit(0) && tens.HasValidCardInventory(),
            "Two different ten-value cards share the same split point value");
    }

    static void SeededRounds()
    {
        string initialOrder = null;
        string replayOrder = null;
        bool shuffledDifferently = false;
        for (int seed = 0; seed < 64; seed++)
        {
            var game = new BlackjackGame(seed);
            Check(game.CardsRemaining == BlackjackGame.DeckSize && game.HasValidCardInventory(), "Each round owns a fresh full deck");
            for (int seat = 0; seat < 3; seat++) Bet(game, seat, 10 + 2 * seat);
            DealInitialCards(game);
            string order = string.Join(" / ", game.Seats.Select(seat => Faces(seat.Cards))) + " / " + Faces(game.VisibleDealerCards);
            if (seed == 0) initialOrder = order;
            else shuffledDifferently |= order != initialOrder;

            while (game.Phase == BlackjackPhase.GuestTurns)
            {
                BlackjackSeat guest = game.ActiveGuest;
                bool acted = guest.Value.Total < 17 ? GuestHitAndDeal(game, guest.Seat) : game.TryStand(guest.Seat);
                Check(acted && game.HasValidCardInventory(), "A guest action preserves inventory");
            }

            while (game.CanRequestDealerHit && new BlackjackHandValue(game.VisibleDealerCards).Total < 17)
                Check(DealerHitAndDeal(game) && game.HasValidCardInventory(), "A dealer draw preserves inventory");
            if (game.CanStandDealer) Check(game.TryStandDealer(), "The simulated dealer stands explicitly");

            Check(game.TrySettle() && game.HasValidCardInventory() && game.Settlements.Count == 3 &&
                game.HouseNetChips == -game.Settlements.Sum(result => result.ChipDelta), "Settlement preserves cards and chips");
        }

        var replay = new BlackjackGame(0);
        for (int seat = 0; seat < 3; seat++) Bet(replay, seat, 10 + 2 * seat);
        DealInitialCards(replay);
        replayOrder = string.Join(" / ", replay.Seats.Select(seat => Faces(seat.Cards))) + " / " + Faces(replay.VisibleDealerCards);
        Check(shuffledDifferently && replayOrder == initialOrder, "Different seeds can reshuffle and a repeated seed reproduces the deal");
    }

    static bool GuestHitAndDeal(BlackjackGame game, int seat) => game.TryRequestGuestHit(seat) && game.TryDealNext();

    static bool DealerHitAndDeal(BlackjackGame game) => game.TryRequestDealerHit() && game.TryDealNext();

    static BlackjackGame Deal(int[] wagers, params string[] initialOrder)
    {
        var game = new BlackjackGame(FixedDeck(initialOrder));
        for (int seat = 0; seat < wagers.Length; seat++) Bet(game, seat, wagers[seat]);
        DealInitialCards(game);
        return game;
    }

    static void Bet(BlackjackGame game, int seat, int amount) =>
        Check(game.TryPlaceBet(seat, "guest-" + seat, amount, amount), "Accept an affordable even wager");

    static void DealInitialCards(BlackjackGame game)
    {
        Check(game.TryLockBets(), "Lock the confirmed wagers");
        for (int draw = 0; draw < 2 * (game.Seats.Count + 1); draw++)
            Check(game.TryDealNext() && game.HasValidCardInventory(), "Deal one card and conserve the deck");
        Check(!game.TryDealNext(), "Exactly two initial cards per participating seat and dealer");
    }

    static Card[] FixedDeck(params string[] initialOrder)
    {
        Card[] prefix = initialOrder.Select(face => new Card(13 * "CDHS".IndexOf(face[1]) + "23456789TJQKA".IndexOf(face[0]))).ToArray();
        var used = new HashSet<int>(prefix.Select(card => card.Id));
        return prefix.Concat(Enumerable.Range(0, 52).Where(id => !used.Contains(id)).Select(id => new Card(id))).ToArray();
    }

    static string Faces(IEnumerable<Card> cards) => string.Join(" ", cards.Select(card => card.ToString()));

    static void Result(BlackjackGame game, int seat, BlackjackOutcome outcome, long delta)
    {
        BlackjackSettlement result = game.Settlements.Single(entry => entry.Seat == seat);
        Check(result.GuestId == "guest-" + seat && result.Outcome == outcome && result.ChipDelta == delta,
            "Seat " + seat + " should settle as " + outcome + " for " + delta);
    }

    static void RejectDeck(Card[] deck)
    {
        try { new BlackjackGame(deck); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("A fixed deck must contain each card exactly once");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }
}
