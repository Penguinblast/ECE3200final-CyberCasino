using System;
using System.Linq;
using CyberCasino.GuestBehavior;

static class NeonShuttleTests
{
    static int checks;

    public static void Main()
    {
        BettingAndPreparation();
        DelayRescuesAtLastPreparationTick();
        ClosingOnCrossingTickFails();
        LateDelayDoesNotSpendOrCarryOver();
        LockedCashOutSurvivesLaterFailure();
        EveryoneCanCashOutEarly();
        FinalGateCashesOutRemainingGuests();
        VoidCancelsTheRound();
        SeededGateSamples();
        ChipBalanceLimits();
        NpcTargetPriority();
        NpcBetsFromGuestSession();
        NpcCompletionAtTarget();
        NpcFailurePreservesLockedReturn();
        NpcVoidCancelsLockedReturns();
        ForceCloseTargetsTheCurrentCrossing();
        ForceCloseAndDelayDoNotOverrideEachOther();
        ForceCloseAtTheDecisionBoundary();
        ForceClosePreservesSettlementsAndSeededSamples();
        Console.WriteLine("PASS: " + checks + " Neon Shuttle checks");
    }

    static void BettingAndPreparation()
    {
        var game = new NeonShuttleGame(5);
        Check(NeonShuttleGame.StepsPerSecond == 50 && NeonShuttleGame.StepSeconds == 0.02 &&
            NeonShuttleGame.PreparationTicks == 150 && NeonShuttleGame.CrossingTicks == 165,
            "Use the specified fixed tick rate and windows");
        Check(!game.TryStart() && !game.TryLockBets() && !game.TryDelayGate(1) && !game.TryVoid(),
            "A new round waits for three wagers");
        Check(!game.TryPlaceBet(" ", 10, 100) && !game.TryPlaceBet("a", 9, 100) &&
            !game.TryPlaceBet("a", 101, 200) && !game.TryPlaceBet("a", 10, 9),
            "Reject invalid IDs, unaffordable bets, and amounts outside 10-100");
        Check(game.TryPlaceBet("a", 100, 100) && !game.TryPlaceBet("a", 10, 100) &&
            !game.TryLockBets(), "Each guest can place one affordable wager");
        Check(game.TryPlaceBet("b", 13, 100) && game.TryPlaceBet("c", 17, 100) &&
            !game.TryPlaceBet("d", 10, 100), "One shuttle carries three entrants");
        Check(game.TryLockBets() && !game.TryLockBets() && !game.TryPlaceBet("d", 10, 100) &&
            !game.TryDelayGate(1), "The locked state rejects further wagers and delay input");
        game.AdvanceStep();
        Check(game.Phase == NeonShuttlePhase.BetsLocked && game.PhaseTicks == 0, "Locking does not start the clock");
        Check(game.TryStart() && !game.TryStart() && game.Phase == NeonShuttlePhase.Preparing &&
            game.CurrentGateNumber == 1 && game.PhaseTicks == 0 && !game.TryCashOut("a", 0),
            "Starting opens gate one's preparation without a cash-out option");
        Check(!game.TryDelayGate(0) && !game.TryDelayGate(2) && !game.DelayedGateNumber.HasValue,
            "A delay must target the upcoming gate");
    }

    static void DelayRescuesAtLastPreparationTick()
    {
        var samples = new[] { NeonShuttleGame.RecoverableCloseTick, NeonShuttleGame.RecoverableCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick };
        NeonShuttleGame game = Start(samples);
        samples[0] = 35;
        Advance(game, 149);
        Check(game.Phase == NeonShuttlePhase.Preparing && game.PhaseTicks == 149 &&
            game.GetEffectiveGateCloseTick(1) == NeonShuttleGame.RecoverableCloseTick, "The last preparation tick uses the copied sample");
        Check(game.TryDelayGate(1) && game.DelayedGateNumber == 1 &&
            !game.TryDelayGate(1) && game.GetEffectiveGateCloseTick(1) == NeonShuttleGame.RecoverableCloseTick + NeonShuttleGame.DelayTicks, "The recoverable sample is delayed exactly once");
        game.AdvanceStep();
        Check(game.Phase == NeonShuttlePhase.Running && game.PhaseTicks == 0 &&
            !game.TryDelayGate(1), "Preparation tick 150 launches the shuttle");
        Advance(game, NeonShuttleGame.CrossingTicks - 1);
        Check(game.Phase == NeonShuttlePhase.Running && game.ClearedGateCount == 0,
            "The shuttle has not fully crossed on the preceding tick");
        game.AdvanceStep();
        Check(game.Phase == NeonShuttlePhase.Preparing && game.CurrentGateNumber == 2 &&
            game.ClearedGateCount == 1 && game.PhaseTicks == 0, "The delayed recoverable sample clears on the crossing tick");
        Check(!game.TryDelayGate(2) && game.GetEffectiveGateCloseTick(2) == NeonShuttleGame.RecoverableCloseTick,
            "The used delay cannot be repeated in a later preparation window");
        RunGate(game);
        Check(game.Phase == NeonShuttlePhase.Failed && game.ClearedGateCount == 1,
            "A recoverable closure without delay fails for the shared shuttle");
    }

    static void ClosingOnCrossingTickFails()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Check(game.TryDelayGate(1) && game.GetEffectiveGateCloseTick(1) == NeonShuttleGame.CrossingTicks, "The delay moves the hard closure to the crossing tick");
        Advance(game, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks - 1);
        Check(game.Phase == NeonShuttlePhase.Running && game.PhaseTicks == NeonShuttleGame.CrossingTicks - 1, "Resolve the gate at full crossing");
        game.AdvanceStep();
        Check(game.Phase == NeonShuttlePhase.Failed && game.PhaseTicks == NeonShuttleGame.CrossingTicks &&
            game.ClearedGateCount == 0, "A gate closes first when both ticks coincide");
        Check(game.Settlements.All(s => s.Outcome == GuestRoundOutcome.Loss) &&
            game.Settlements.Select(s => s.ChipDelta).SequenceEqual(new[] { -11, -13, -17 }) &&
            game.HouseNetChips == 41, "All three active wagers lose together");
    }

    static void LateDelayDoesNotSpendOrCarryOver()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.RecoverableCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Advance(game, 150);
        Check(!game.TryDelayGate(1) && !game.DelayedGateNumber.HasValue, "Tick 150 is outside the preparation window");
        Advance(game, NeonShuttleGame.CrossingTicks);
        Check(!game.TryDelayGate(1) && !game.DelayedGateNumber.HasValue, "A stale input cannot affect the next gate");
        Check(game.TryDelayGate(2), "The next gate accepts the still available delay");
        RunGate(game);
        Check(game.ClearedGateCount == 2 && game.CurrentGateNumber == 3, "The accepted delay rescues its own gate");
    }

    static void LockedCashOutSurvivesLaterFailure()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick);
        RunGate(game);
        Check(!game.TryCashOut("missing", 1) && !game.TryCashOut("a", 2) &&
            game.TryCashOut("a", 1) && !game.TryCashOut("a", 1), "Only an active guest can lock the cleared multiplier");
        Advance(game, 150);
        Check(!game.TryCashOut("b", 1), "Cash-out closes when the shuttle launches");
        Advance(game, NeonShuttleGame.CrossingTicks);
        Check(!game.TryCashOut("b", 1) && !game.TryCashOut("a", 2) && game.TryCashOut("b", 2) &&
            game.Bets[0].CashOutGateNumber == 1 && game.Settlements.Count == 0,
            "Cash-out locks independently at each guest's chosen gate");
        RunGate(game);
        Check(game.Phase == NeonShuttlePhase.Failed && game.ClearedGateCount == 2 &&
            game.Settlements.Select(s => s.Outcome).SequenceEqual(new[]
            {
                GuestRoundOutcome.Win, GuestRoundOutcome.Win, GuestRoundOutcome.Loss
            }) && game.Settlements.Select(s => s.ChipDelta).SequenceEqual(new[] { 2, 10, -17 }) &&
            game.HouseNetChips == 5, "A later failure keeps locked 1.25x and 1.80x returns");
    }

    static void EveryoneCanCashOutEarly()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.HardCloseTick);
        RunGate(game);
        Check(game.TryCashOut("a", 1) && game.TryCashOut("b", 1) &&
            game.Phase == NeonShuttlePhase.Preparing && game.TryCashOut("c", 1),
            "The last active guest can lock a cash-out before the next launch");
        Advance(game, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks);
        Check(game.Phase == NeonShuttlePhase.Completed && game.ClearedGateCount == 1 && game.PhaseTicks == 0 &&
            game.Settlements.Select(s => s.ChipDelta).SequenceEqual(new[] { 2, 3, 4 }) &&
            !game.TryCashOut("c", 1) && !game.TryDelayGate(2) && !game.TryStart() && !game.TryVoid(),
            "An early completion settles once and never launches the next gate");
    }

    static void FinalGateCashesOutRemainingGuests()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        for (int gate = 1; gate <= 3; gate++) RunGate(game);
        Check(game.TryCashOut("a", 3), "A guest can cash out at 3.00x before the final gate");
        RunGate(game);
        Check(game.Phase == NeonShuttlePhase.Completed && game.ClearedGateCount == 4 &&
            game.Bets.Select(b => b.CashOutGateNumber).SequenceEqual(new int?[] { 3, 4, 4 }) &&
            game.Settlements.Select(s => s.ChipDelta).SequenceEqual(new[] { 22, 52, 68 }) &&
            game.HouseNetChips == -142, "Gate four automatically locks everyone still riding at 5.00x");
        Check(Enumerable.Range(1, 4).Select(NeonShuttleGame.GetCashOutMultiplier)
            .SequenceEqual(new[] { 1.25m, 1.80m, 3.00m, 5.00m }), "Expose every gross multiplier");
    }

    static void VoidCancelsTheRound()
    {
        NeonShuttleGame game = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        RunGate(game);
        Check(game.TryCashOut("a", 1) && game.TryDelayGate(2), "Set up a pending cash-out and a delay");
        Advance(game, 163);
        Check(game.TryVoid() && !game.TryVoid(), "An active round can be voided only once");
        Advance(game, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks);
        Check(game.Phase == NeonShuttlePhase.Voided && game.PhaseTicks == 13 &&
            game.Bets.All(b => !b.CashOutGateNumber.HasValue) && game.Settlements.Count == 0 &&
            game.HouseNetChips == 0 && !game.TryCashOut("b", 1) && !game.TryDelayGate(2),
            "Voiding freezes the shuttle and cancels all wager commitments");
    }

    static void SeededGateSamples()
    {
        const int seed = -58;
        var first = new NeonShuttleGame(seed);
        var replay = new NeonShuttleGame(seed);
        Check(Enumerable.Range(1, 4).All(gate => first.GetEffectiveGateCloseTick(gate) ==
            replay.GetEffectiveGateCloseTick(gate)), "A seed fixes all four pre-generated samples");

        const int samples = 4096;
        var naturalPass = new int[4];
        var recoverable = new int[4];
        for (int i = 0; i < samples; i++)
        {
            var game = new NeonShuttleGame(i);
            for (int gate = 1; gate <= 4; gate++)
            {
                int tick = game.GetEffectiveGateCloseTick(gate);
                if (tick == NeonShuttleGame.NaturalPassTick) naturalPass[gate - 1]++;
                else if (tick == NeonShuttleGame.RecoverableCloseTick) recoverable[gate - 1]++;
                else if (tick != NeonShuttleGame.HardCloseTick) throw new Exception("Unexpected gate sample: " + tick);
            }
        }

        int[] expectedPass = { 76, 70, 60, 59 };
        int[] expectedRecoverable = { 7, 8, 9, 10 };
        for (int i = 0; i < 4; i++)
        {
            Check(Math.Abs(100.0 * naturalPass[i] / samples - expectedPass[i]) < 2 &&
                Math.Abs(100.0 * recoverable[i] / samples - expectedRecoverable[i]) < 2,
                "Seeded sample rates for gate " + (i + 1));
        }
    }

    static void ChipBalanceLimits()
    {
        var game = new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });
        Check(game.TryPlaceBet("a", 100, int.MaxValue - 2) &&
            game.TryPlaceBet("b", 100, int.MaxValue) &&
            game.TryPlaceBet("c", 100, int.MaxValue) && game.TryLockBets() && game.TryStart(),
            "Set up wagers near the chip limit");
        RunGate(game);
        Check(game.TryCashOut("a", 1), "The first guest locks a win");
        RunGate(game);
        Check(game.Results[0].ReturnChips == 102 && game.Settlements[0].ChipDelta == 2 && game.HouseNetChips == 198,
            "The representable chip balance cap is reflected in the return and net settlement");
    }

    static void NpcTargetPriority()
    {
        Check(TargetFor(Decision("a", WagerTraits.Cautious | WagerTraits.Gambler, willingness: 35, losses: 2), "a") == 3,
            "A rare wish for this guest overrides conservative traits, low willingness, and losses");
        Check(TargetFor(Decision("a", WagerTraits.Cautious | WagerTraits.Gambler, willingness: 85), "other") == 1 &&
            TargetFor(Decision("a", WagerTraits.Miser | WagerTraits.Greedy, willingness: 85)) == 1 &&
            TargetFor(Decision("a", WagerTraits.Content | WagerTraits.Bold, willingness: 85)) == 1,
            "Every conservative trait takes precedence over an aggressive trait and another guest's wish");
        Check(TargetFor(Decision("a", WagerTraits.Bold, willingness: 35)) == 1 &&
            TargetFor(Decision("a", WagerTraits.Gambler, willingness: 100, losses: 2)) == 1,
            "Willingness 35 and two consecutive losses independently force gate one");
        Check(TargetFor(Decision("a", WagerTraits.Gambler, willingness: 85, chips: 80, amount: 20)) == 4 &&
            TargetFor(Decision("a", WagerTraits.Greedy, willingness: 85, chips: 80, amount: 21)) == 3,
            "An aggressive guest qualifies at exactly 25% of the round opening balance, using the accepted stake");
        Check(TargetFor(Decision("a", WagerTraits.Greedy, willingness: 84)) == 3 &&
            TargetFor(Decision("a", WagerTraits.Bold, willingness: 85, losses: 1)) == 3 &&
            TargetFor(Decision("a", WagerTraits.Follower, willingness: 100)) == 2,
            "Other aggressive guests choose gate three and neutral guests choose gate two");
    }

    static void NpcBetsFromGuestSession()
    {
        var identities = new[]
        {
            Identity(1, 400, "\u8c28\u614e", "\u8d2a\u5fc3"), // Cautious and Greedy
            Identity(2, 700, "\u8d2a\u5fc3", "\u80c6\u5927"), // Greedy and Bold
            Identity(3, 1000, "\u968f\u5927\u6d41", "\u8f7b\u4fe1") // Follower and Trusting
        };
        var catalog = new GuestCatalog(new GuestCatalogData
        {
            identities = identities,
            names = new[] { "Alex", "Bo", "Casey" },
            relationships = Array.Empty<GuestCatalogData.Relationship>()
        });
        var options = new[] { new BetOption(NeonShuttleGame.BetOptionId, BetRisk.Standard) };
        var table = new GuestTableSession("neon-shuttle-test", catalog, 3, options, 13);
        GuestState emptySeat = table.GetSnapshot().Guests.Single(guest => guest.IdentityId == 3);
        table.SettleRound("prior-round", new[] { new RoundSettlement(emptySeat.Id, GuestRoundOutcome.Loss, -991) });
        var before = table.GetSnapshot().Guests;
        var recommendations = table.GetBetDecisions(new BetContext(10, options)).Where(decision => decision.ShouldBet).ToArray();
        Check(recommendations.Length == 2 && recommendations.Any(decision => decision.Amount > 100),
            "The session supplies two wagering guests and a recommendation above the cap");

        var game = new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });
        Check(game.TryLockBets(table) && !game.TryLockBets(table, recommendations[0].Guest.Id) &&
            game.Bets.Select(bet => bet.GuestId).SequenceEqual(recommendations.Select(decision => decision.Guest.Id)) &&
            game.Bets.Select(bet => bet.Amount).SequenceEqual(recommendations.Select(decision => Math.Min(100, decision.Amount))),
            "Lock the existing recommendations, clamp them, and skip the non-betting seat");
        string boldId = before.Single(guest => guest.IdentityId == 2).Id;
        NeonShuttleBet boldBet = game.Bets.Single(bet => bet.GuestId == boldId);
        Check(boldBet.TargetGateNumber == 3 && table.Encourage(boldId, 5) &&
            table.GetSnapshot().Guests.Single(guest => guest.Id == boldId).BettingWillingness == 85 &&
            boldBet.TargetGateNumber == 3, "Later changes to willingness leave the locked target unchanged");
        Check(game.TryStart(), "Two wagers plus a skipped seat can launch");
        RunGate(game);
        RunGate(game);
        var skipped = game.Results.Single(result => result.GuestId == emptySeat.Id);
        Check(game.Phase == NeonShuttlePhase.Failed && game.Results.Select(result => result.GuestId)
            .SequenceEqual(before.Select(guest => guest.Id)) && !skipped.TargetGateNumber.HasValue &&
            !skipped.CashOutGateNumber.HasValue && skipped.BetChips == 0 && skipped.ReturnChips == 0 &&
            skipped.NetChips == 0 && skipped.Settlement.Outcome == GuestRoundOutcome.DidNotPlay,
            "The non-betting seat receives a zero DidNotPlay result in seat order");
        table.SettleRound("shuttle-round", game.Settlements);
        var after = table.GetSnapshot().Guests;
        Check(after.Select(guest => guest.Chips).SequenceEqual(before.Zip(game.Results,
            (guest, result) => guest.Chips + result.NetChips)),
            "GuestTableSession accepts the generated settlements and leaves the skipped seat unchanged");

        var lowStakes = new NeonShuttleGame(13);
        Check(lowStakes.TryLockBets(new[] { Decision("short", amount: 80, chips: 12), Decision("low", amount: 4) }) &&
            lowStakes.Bets.Select(bet => bet.Amount).SequenceEqual(new[] { 12, 10 }),
            "Wagers respect both the opening balance and the minimum");
        var noBets = new NeonShuttleGame(13);
        Check(!noBets.TryLockBets(new[] { Decision("passes", amount: 0), Decision("short", chips: 9) }) &&
            !noBets.TryStart() && noBets.Bets.Count == 0, "A round with no wagers cannot launch");
    }

    static void NpcCompletionAtTarget()
    {
        var game = new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick });
        Check(game.TryLockBets(new[]
        {
            Decision("cautious", WagerTraits.Cautious, amount: 21),
            Decision("ordinary", amount: 23),
            Decision("rare", WagerTraits.Content, amount: 21)
        }, "rare") && game.TryStart(), "Set up NPCs with targets one, two, and three");
        RunGate(game);
        Check(!game.TryCashOut("ordinary", 1), "A rider with a locked target waits for that target");
        RunGate(game);
        RunGate(game);
        Check(game.Phase == NeonShuttlePhase.Completed && game.CurrentGateNumber == 3 && game.ClearedGateCount == 3 &&
            game.Results.Select(result => result.CashOutGateNumber).SequenceEqual(new int?[] { 1, 2, 3 }) &&
            game.Results.Select(result => result.ReturnChips).SequenceEqual(new[] { 26, 41, 63 }),
            "Round fractional returns down and finish immediately when the last rider cashes out");

        var final = new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });
        Check(final.TryLockBets(new[] { Decision("bold", WagerTraits.Bold, willingness: 85) }) &&
            final.Bets[0].TargetGateNumber == 4 && final.TryStart(), "Set up an NPC with a final-gate target");
        for (int i = 0; i < 4; i++) RunGate(final);
        Check(final.Phase == NeonShuttlePhase.Completed && final.Results[0].CashOutGateNumber == 4 &&
            final.Results[0].ReturnChips == 100, "An NPC riding to gate four receives the 5.00x gross return");
    }

    static void NpcFailurePreservesLockedReturn()
    {
        NeonShuttleGame game = StartPolicyExample();
        RunGate(game);
        Check(game.Bets[0].CashOutGateNumber == 1 && game.Bets[0].ReturnChips == 25 &&
            game.Results.Count == 0 && game.Settlements.Count == 0 &&
            game.Bets.Skip(1).All(bet => !bet.CashOutGateNumber.HasValue),
            "Gate one immediately locks the 25-chip gross return for the first NPC");
        RunGate(game);
        Check(game.Phase == NeonShuttlePhase.Failed && game.Results.Count == 3 &&
            game.Results.Select(result => result.CashOutGateNumber).SequenceEqual(new int?[] { 1, null, null }) &&
            game.Results.Select(result => result.ReturnChips).SequenceEqual(new[] { 25, 0, 0 }) &&
            game.Results.Select(result => result.NetChips).SequenceEqual(new[] { 5, -30, -40 }) &&
            game.Settlements.SequenceEqual(game.Results.Select(result => result.Settlement)) &&
            game.Settlements.Select(settlement => settlement.Outcome)
                .SequenceEqual(new[] { GuestRoundOutcome.Win, GuestRoundOutcome.Loss, GuestRoundOutcome.Loss }) &&
            game.Settlements.Select(settlement => settlement.ChipDelta).SequenceEqual(new[] { 5, -30, -40 }) &&
            game.HouseNetChips == 65, "Stakes 20/30/40 minus the locked 25-chip return give a house net of 65");

        foreach (NeonShuttleGuestResult result in game.Results)
            Console.WriteLine("{0}: bet={1}, target={2}, locked={3}, return={4}, net={5}, RoundSettlement={6}/{7}",
                result.GuestId, result.BetChips, result.TargetGateNumber, result.CashOutGateNumber?.ToString() ?? "-",
                result.ReturnChips, result.NetChips, result.Settlement.Outcome, result.Settlement.ChipDelta);
        Console.WriteLine("House net: " + game.HouseNetChips);
    }

    static void NpcVoidCancelsLockedReturns()
    {
        NeonShuttleGame game = StartPolicyExample();
        RunGate(game);
        Check(game.Bets[0].ReturnChips == 25 && game.TryVoid() && !game.TryVoid(), "Void after the first NPC locks a return");
        Advance(game, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks);
        Check(game.Phase == NeonShuttlePhase.Voided && game.Bets.All(bet => bet.ReturnChips == 0) &&
            game.Results.Select(result => result.ReturnChips).SequenceEqual(new[] { 20, 30, 40 }) &&
            game.Results.All(result => !result.CashOutGateNumber.HasValue && result.NetChips == 0 && result.Settlement == null) &&
            game.Settlements.Count == 0 && game.HouseNetChips == 0,
            "The void releases only the stakes, cancels locked cash-outs, and produces no settlement");
    }

    static NeonShuttleGame StartPolicyExample()
    {
        var game = new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });
        Check(game.TryLockBets(new[]
        {
            Decision("a", WagerTraits.Cautious, amount: 20),
            Decision("b", amount: 30),
            Decision("c", WagerTraits.Bold, amount: 40, willingness: 85)
        }) && game.TryStart(), "Lock wagers of 20, 30, and 40 with targets one, two, and four");
        return game;
    }

    static void ForceCloseTargetsTheCurrentCrossing()
    {
        var betting = new NeonShuttleGame(1);
        Check(!betting.CanForceClose && !betting.TryForceClose(1), "Force Close waits for launch");
        foreach (int target in new[] { 1, 3, 4, 1 })
        {
            NeonShuttleGame game = Start(int.MaxValue - 15, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
            for (int gate = 1; gate < target; gate++) RunGate(game);
            Check(!game.HasUsedForceClose && !game.CanForceClose && !game.TryForceClose(target),
                "Fresh rounds and preparations do not spend Force Close");
            Advance(game, NeonShuttleGame.PreparationTicks + 7);
            Check(game.CanForceClose && !game.TryForceClose(target - 1) && !game.TryForceClose(target + 1) &&
                game.TryForceClose(target) && !game.TryForceClose(target), "Lock only the current gate, once");
            Check(game.ForcedCloseGateNumber == target && game.Phase == NeonShuttlePhase.Running &&
                game.PhaseTicks == 7 && game.Results.Count == 0, "Activation does not move the simulation or settle wagers");
            Advance(game, NeonShuttleGame.CrossingTicks - 8);
            Check(game.Phase == NeonShuttlePhase.Running && game.ClearedGateCount == target - 1 &&
                game.Settlements.Count == 0, "Keep the crossing open until the decision tick");
            game.AdvanceStep();
            Check(game.Phase == NeonShuttlePhase.Failed && game.CurrentGateNumber == target &&
                game.ClearedGateCount == target - 1 && game.Settlements.Count == 3 && !game.CanForceClose,
                "Force Close beats any natural sample, including a guaranteed pass");
        }
    }

    static void ForceCloseAndDelayDoNotOverrideEachOther()
    {
        var game = Start(NeonShuttleGame.RecoverableCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Check(game.TryDelayGate(1), "Delay the recoverable first gate");
        Advance(game, 150);
        Check(game.ForceCloseBlock(1) == NeonShuttleSkillBlock.GateDelayed &&
            !game.TryForceClose(1) && !game.HasUsedForceClose, "Delayed target blocks Force Close without spending it");
        Advance(game, NeonShuttleGame.CrossingTicks + NeonShuttleGame.PreparationTicks);
        Check(game.TryForceClose(2) && game.DelayBlock(2) == NeonShuttleSkillBlock.GateForcedClosed &&
            !game.TryDelayGate(2) && game.DelayedGateNumber == 1, "Lock gate two independently after a successful delay");

        var forcedFirst = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Advance(forcedFirst, 150);
        Check(forcedFirst.TryForceClose(1) && !forcedFirst.TryDelayGate(1) && !forcedFirst.DelayedGateNumber.HasValue,
            "A forced target blocks delay without using it");
        Check(forcedFirst.TryVoid() && !forcedFirst.ForcedCloseGateNumber.HasValue && !forcedFirst.CanForceClose,
            "Void clears the force lock and blocks input");
    }

    static void ForceCloseAtTheDecisionBoundary()
    {
        var allowed = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Advance(allowed, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks - 1);
        Check(allowed.TryForceClose(1) && allowed.Results.Count == 0, "The last running tick still accepts the skill");
        allowed.AdvanceStep();
        Check(allowed.Phase == NeonShuttlePhase.Failed && !allowed.TryForceClose(1), "Resolution closes the skill window");

        var stale = Start(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        RunGate(stale);
        Advance(stale, 150);
        Check(!stale.TryForceClose(1) && !stale.HasUsedForceClose && stale.TryForceClose(2),
            "Stale input never retargets and spends nothing");

        var naturalClose = Start(NeonShuttleGame.HardCloseTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick);
        Advance(naturalClose, NeonShuttleGame.PreparationTicks + NeonShuttleGame.HardCloseTick + 3);
        Check(naturalClose.TryForceClose(1) && naturalClose.GetEffectiveGateCloseTick(1) == NeonShuttleGame.HardCloseTick,
            "An already visible natural drop keeps its timing");
        Advance(naturalClose, 12);
        var settlements = naturalClose.Settlements;
        Advance(naturalClose, 100);
        Check(naturalClose.Phase == NeonShuttlePhase.Failed && ReferenceEquals(settlements, naturalClose.Settlements),
            "A naturally closing gate still settles exactly once");
    }

    static void ForceClosePreservesSettlementsAndSeededSamples()
    {
        var game = StartPolicyExample();
        RunGate(game);
        Advance(game, 150);
        Check(game.TryForceClose(2), "Intervene with an NPC return already locked");
        Advance(game, NeonShuttleGame.CrossingTicks);
        Check(game.Results.Select(result => result.ReturnChips).SequenceEqual(new[] { 25, 0, 0 }) &&
            game.Settlements.Select(settlement => settlement.ChipDelta).SequenceEqual(new[] { 5, -30, -40 }),
            "Keep the paid return and use the normal loss settlement for the other riders");

        int seed = Enumerable.Range(0, 100).First(value => new NeonShuttleGame(value).GetEffectiveGateCloseTick(1) > NeonShuttleGame.CrossingTicks);
        var seeded = new NeonShuttleGame(seed);
        var untouched = new NeonShuttleGame(seed);
        Check(seeded.TryLockBets(new[] { Decision("rider", WagerTraits.Bold) }) && seeded.TryStart(), "Start a seeded round");
        Advance(seeded, 150);
        Check(seeded.TryForceClose(1) && Enumerable.Range(2, 3).All(gate =>
            seeded.GetEffectiveGateCloseTick(gate) == untouched.GetEffectiveGateCloseTick(gate)) &&
            NeonShuttleGame.GetNaturalPassPercent(1) == 76 && untouched.GetEffectiveGateCloseTick(1) == NeonShuttleGame.NaturalPassTick,
            "Only the target result is overridden and the original probability and seeded samples survive");
    }

    static GuestCatalogData.Identity Identity(int id, int chips, string firstTrait, string secondTrait) =>
        new GuestCatalogData.Identity
        {
            id = id,
            name = "Identity " + id,
            startingChips = chips,
            traits = new[] { firstTrait, secondTrait },
            introductions = new[] { "One", "Two", "Three" }
        };

    static BetDecision Decision(string id, WagerTraits traits = WagerTraits.None, int amount = 20,
        int willingness = 80, int losses = 0, int chips = 400)
    {
        var profile = new GuestProfile(id, 1, id, id, "", "", (GuestTrait)traits, 400, 1, null, null);
        var guest = new GuestState(profile, chips, willingness, 0, losses, 0, false);
        return new BetDecision(guest, amount, NeonShuttleGame.BetOptionId, null);
    }

    static int TargetFor(BetDecision decision, string rareWishGuestId = null)
    {
        var game = new NeonShuttleGame(7);
        if (!game.TryLockBets(new[] { decision }, rareWishGuestId)) throw new Exception("Could not lock NPC target");
        return game.Bets.Single().TargetGateNumber.Value;
    }

    static NeonShuttleGame Start(params int[] closeTicks)
    {
        var game = new NeonShuttleGame(closeTicks);
        Check(game.TryPlaceBet("a", 11, 100) && game.TryPlaceBet("b", 13, 100) &&
            game.TryPlaceBet("c", 17, 100) && game.TryLockBets() && game.TryStart(), "Start a three-guest round");
        return game;
    }

    static void RunGate(NeonShuttleGame game) => Advance(game, NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks);

    static void Advance(NeonShuttleGame game, int steps)
    {
        for (int i = 0; i < steps; i++) game.AdvanceStep();
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
}
