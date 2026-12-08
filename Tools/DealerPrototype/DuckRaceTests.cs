using System;
using System.Linq;
using CyberCasino.GuestBehavior;

static class DuckRaceTests
{
    static int checks;

    public static void Main()
    {
        BettingPhases();
        SeededReplay();
        CrossingTimes();
        Interventions();
        InterventionsCanChangeWinner();
        VoidedRace();
        NoWinningBets();
        MultipleWinningBets();
        ChipBalanceLimits();
        CheckRaceDuration();
        Console.WriteLine("PASS: " + checks + " duck race checks");
    }

    static void BettingPhases()
    {
        var race = new DuckRaceGame(5);
        Check(!race.TryStart() && !race.TrySettle(), "Cannot start or settle during betting");
        race.AdvanceStep();
        Check(race.ElapsedSeconds == 0 && race.GetProgress(1) == 0, "Ducks wait for the start");
        Check(!race.TryPlaceBet("guest", 0, 10, 100) && !race.TryPlaceBet("guest", 5, 10, 100),
            "Only ducks 1 through 4 are available");
        Check(!race.TryPlaceBet("guest", 1, 0, 100) && !race.TryPlaceBet("guest", 1, 101, 100),
            "A wager must be positive and affordable");
        Check(!race.TryPlaceBet(" ", 1, 10, 100), "A wager must identify the guest");
        Check(race.TryPlaceBet("guest", 4, 100, 100), "Accept an affordable wager");
        Check(!race.TryPlaceBet("guest", 1, 20, 100), "Each guest can make only one wager");
        Check(race.TryLockBets() && !race.TryLockBets(), "Bets lock only once");
        Check(!race.TryPlaceBet("new guest", 1, 20, 100), "No new wagers after locking");
        Check(race.Bets.Count == 1 && race.Bets[0].DuckNumber == 4 && race.Bets[0].Amount == 100,
            "Rejected wagers must not modify the confirmed wager");
        Check(!race.TrySettle() && race.TryStart() && !race.TrySettle(), "Settle only after the finish");
        race.AdvanceStep();
        Check(race.ElapsedSeconds == DuckRaceGame.StepSeconds && race.GetProgress(1) > 0,
            "Each advance takes one fixed step");
    }

    static void SeededReplay()
    {
        var first = new DuckRaceGame(-58);
        var second = new DuckRaceGame(-58);
        Check(first.TryPlaceBet("guest", 2, 23, 400) && second.TryPlaceBet("guest", 2, 23, 400),
            "Set up identical wagers");
        Start(first);
        Start(second);
        bool sameProgress = true;
        while (first.Phase == DuckRacePhase.Racing && first.ElapsedSeconds < 10)
        {
            first.AdvanceStep();
            second.AdvanceStep();
            for (int duck = 1; duck <= DuckRaceGame.DuckCount; duck++)
                sameProgress &= first.GetProgress(duck) == second.GetProgress(duck);
        }
        Check(sameProgress && first.WinningDuckNumber.HasValue &&
            first.WinningDuckNumber == second.WinningDuckNumber && first.ElapsedSeconds == second.ElapsedSeconds,
            "The same seed must reproduce the full race and interpolated finish time");
        Check(first.TrySettle() && second.TrySettle() && first.HouseNetChips == second.HouseNetChips,
            "The same race and wagers must reproduce settlement");
    }

    static void CrossingTimes()
    {
        const int finish = DuckRaceGame.FinishDistance;
        int[] distances = { 120, 80, 80, 80 };
        int[] order = { 0, 1, 2, 3 };
        int[] positions = { finish - 65, finish - 40, finish - 100, finish - 100 };
        int earlier = DuckRaceGame.FindFirstCrossing(positions, distances, order, out double fraction);
        Check(earlier == 1 && fraction == 0.5, "Award the earlier crossing even if the other duck ends the step farther ahead");

        positions[0] = finish - 60;
        int[] firstOrder = DuckRaceGame.CreateTieOrder(new Random(23));
        Check(firstOrder.SequenceEqual(DuckRaceGame.CreateTieOrder(new Random(23))), "The seed fixes the tie order");
        bool followsSeededOrder = true;
        var winners = new bool[2];
        for (int seed = 0; seed < 32; seed++)
        {
            int[] seededOrder = DuckRaceGame.CreateTieOrder(new Random(seed));
            int winner = DuckRaceGame.FindFirstCrossing(positions, distances, seededOrder, out fraction);
            followsSeededOrder &= winner == seededOrder.First(duck => duck < 2) && fraction == 0.5;
            if (winner == 0 || winner == 1) winners[winner] = true;
        }
        Check(followsSeededOrder && winners.All(won => won), "The seeded order chooses only between the tied ducks");
    }

    static void NoWinningBets()
    {
        const int seed = 104;
        int losingDuck = WinnerForSeed(seed) % DuckRaceGame.DuckCount + 1;
        var race = new DuckRaceGame(seed);
        Check(race.TryPlaceBet("guest-a", losingDuck, 11, 400) && race.TryPlaceBet("guest-b", losingDuck, 20, 400),
            "Set up wagers on a losing duck");
        Start(race);
        Finish(race);
        Check(race.TrySettle() && race.HouseNetChips == 31 &&
            race.Settlements.All(settlement => settlement.Outcome == GuestRoundOutcome.Loss),
            "The house keeps all wagers if nobody backs the winner");
    }

    static void Interventions()
    {
        var baseline = new DuckRaceGame(77);
        var race = new DuckRaceGame(77);
        Check(!race.TryUseSkill(DuckRaceSkill.MotorLimiter, 1), "Skills are unavailable before the start");
        Start(baseline);
        Start(race);
        Check(!race.TryUseSkill(DuckRaceSkill.SpareCapacitor, 0) && race.InterventionsLeft == 2,
            "An invalid target must not consume an intervention");
        Check(race.TryUseSkill(DuckRaceSkill.MotorLimiter, 1) && race.TryUseSkill(DuckRaceSkill.SpareCapacitor, 2) &&
            race.InterventionsLeft == 0, "Each skill spends one of the two interventions");
        Check(!race.TryUseSkill(DuckRaceSkill.MotorLimiter, 3) && !race.TryUseSkill(DuckRaceSkill.SpareCapacitor, 4),
            "Repeated clicks cannot add or retarget an intervention");
        DuckRaceIntervention limiter = race.GetIntervention(DuckRaceSkill.MotorLimiter);
        Check(limiter.DuckNumber == 1 && race.RemainingSeconds(limiter) == 2, "The original target and duration are retained");

        int effectSteps = DuckRaceGame.StepsPerSecond * 2;
        for (int step = 0; step < effectSteps - 1; step++)
        {
            baseline.AdvanceStep();
            race.AdvanceStep();
        }
        Check(race.RemainingSeconds(limiter) == DuckRaceGame.StepSeconds, "The effect still has one tick at the end of its last second");
        baseline.AdvanceStep();
        race.AdvanceStep();
        Check(race.RemainingSeconds(limiter) == 0 && Near(race.GetProgress(1), baseline.GetProgress(1) * 0.8) &&
            Near(race.GetProgress(2), baseline.GetProgress(2) * 1.15) && race.GetProgress(3) == baseline.GetProgress(3),
            "Both speed modifiers last exactly 120 ticks and leave other ducks unchanged");
        double limitedProgress = race.GetProgress(1);
        double normalProgress = baseline.GetProgress(1);
        race.AdvanceStep();
        baseline.AdvanceStep();
        Check(Near(race.GetProgress(1) - limitedProgress, baseline.GetProgress(1) - normalProgress) &&
            !race.TryUseSkill(DuckRaceSkill.MotorLimiter, 1), "After expiry the duck resumes normal speed and the skill stays spent");

        var overlap = new DuckRaceGame(77);
        var control = new DuckRaceGame(77);
        Start(overlap);
        Start(control);
        Check(overlap.TryUseSkill(DuckRaceSkill.MotorLimiter, 1) && overlap.TryUseSkill(DuckRaceSkill.SpareCapacitor, 1),
            "Both skills can affect the same duck");
        overlap.AdvanceStep();
        control.AdvanceStep();
        Check(Near(overlap.GetProgress(1), control.GetProgress(1) * 0.92), "Overlapping speed changes stack multiplicatively");
    }

    static void InterventionsCanChangeWinner()
    {
        bool changed = false;
        for (int seed = 0; seed < 32 && !changed; seed++)
        {
            int winner = WinnerForSeed(seed);
            var race = new DuckRaceGame(seed);
            Start(race);
            race.TryUseSkill(DuckRaceSkill.MotorLimiter, winner);
            race.TryUseSkill(DuckRaceSkill.SpareCapacitor, winner % DuckRaceGame.DuckCount + 1);
            Finish(race);
            changed = race.WinningDuckNumber != winner;
            Check(race.GetProgress(race.WinningDuckNumber.Value) == 1.0, "An intervention race is won by reaching the finish");
        }
        Check(changed, "Real changes in distance can alter the winner for the same seed");
    }

    static void VoidedRace()
    {
        var race = new DuckRaceGame(4);
        Check(race.TryPlaceBet("guest", 1, 10, 400) && !race.TryVoid(), "Only a running race can be voided");
        Start(race);
        race.AdvanceStep();
        Check(race.TryVoid() && !race.TryVoid(), "A race can be voided only once");
        double stoppedAt = race.ElapsedSeconds;
        race.AdvanceStep();
        Check(race.ElapsedSeconds == stoppedAt && !race.TrySettle() && race.Settlements.Count == 0 &&
            race.HouseNetChips == 0 && race.WinningDuckNumber == null, "A void race stays stopped and produces no payout");
    }

    static bool Near(double left, double right) => Math.Abs(left - right) < 1e-12;

    static void MultipleWinningBets()
    {
        const int seed = 37;
        int winner = WinnerForSeed(seed);
        var identities = Enumerable.Range(1, 3).Select(id => new GuestCatalogData.Identity
        {
            id = id,
            name = "Identity " + id,
            startingChips = 400,
            traits = new[] { "\u80c6\u5927", "\u8d2a\u5fc3" }, // Bold and Greedy
            introductions = new[] { "One", "Two", "Three" }
        }).ToArray();
        var catalog = new GuestCatalog(new GuestCatalogData
        {
            identities = identities,
            names = new[] { "Alex", "Bo", "Casey" },
            relationships = Array.Empty<GuestCatalogData.Relationship>()
        });
        var table = new GuestTableSession("duck-race-test", catalog, 3, new[] { new BetOption("duck", BetRisk.Standard) }, seed);
        var before = table.GetSnapshot().Guests;

        var race = new DuckRaceGame(seed);
        Check(race.TryPlaceBet(before[0].Id, winner, 11, before[0].Chips) &&
            race.TryPlaceBet(before[1].Id, winner, 20, before[1].Chips) &&
            race.TryPlaceBet(before[2].Id, winner % DuckRaceGame.DuckCount + 1, 30, before[2].Chips),
            "Set up two winners and one loser");
        Start(race);
        Finish(race);
        Check(race.TrySettle(), "Settle the completed race");
        Check(race.Settlements.Select(result => result.ChipDelta).SequenceEqual(new[] { 27, 50, -30 }),
            "Pay each winner separately and round odd wagers down");
        table.SettleRound("race-1", race.Settlements);
        var balances = table.GetSnapshot().Guests.Select(guest => guest.Chips).ToArray();
        Check(balances.SequenceEqual(new[] { 427, 450, 370 }), "Apply net payouts without charging the winning stake twice");
        Check(race.HouseNetChips == -47 && race.HouseNetChips == before.Sum(guest => guest.Chips) - balances.Sum(),
            "House net must reverse the actual guest balance changes");
        Check(!race.TrySettle() && !race.TryStart() && race.Settlements.Count == 3 && race.HouseNetChips == -47,
            "Settlement and restart cannot run twice on the same race");
        table.SettleRound("race-1", race.Settlements);
        Check(table.GetSnapshot().Guests.Select(guest => guest.Chips).SequenceEqual(balances),
            "The shared guest session also rejects the duplicate settlement ID");
    }

    static void ChipBalanceLimits()
    {
        const int seed = 4;
        int winner = WinnerForSeed(seed);
        int loser = winner % DuckRaceGame.DuckCount + 1;
        var race = new DuckRaceGame(seed);
        Check(race.TryPlaceBet("winner", winner, int.MaxValue - 2, int.MaxValue - 2) &&
            race.TryPlaceBet("loser-1", loser, int.MaxValue, int.MaxValue) &&
            race.TryPlaceBet("loser-2", loser, int.MaxValue, int.MaxValue), "Set up chip balance limits");
        Start(race);
        Finish(race);
        Check(race.TrySettle() && race.Settlements[0].ChipDelta == 2 &&
            race.HouseNetChips == (long)int.MaxValue * 2 - 2,
            "Respect the guest balance cap and compute aggregate chips without overflow");
    }

    static void CheckRaceDuration()
    {
        const int races = 1024;
        var wins = new int[DuckRaceGame.DuckCount];
        double totalSeconds = 0;
        bool finishPositionsValid = true;
        for (int seed = 0; seed < races; seed++)
        {
            var race = new DuckRaceGame(seed);
            Start(race);
            Finish(race);
            int winner = race.WinningDuckNumber.Value;
            totalSeconds += race.ElapsedSeconds;
            wins[winner - 1]++;
            finishPositionsValid &= race.GetProgress(winner) == 1.0;
        }

        double mean = totalSeconds / races;
        Check(finishPositionsValid, "The winner's progress reaches the finish at the crossing time");
        Check(mean >= 6.7 && mean <= 7.3, "Average race length stays close to seven seconds");
        Check(wins.All(count => count >= races * 0.20 && count <= races * 0.30), "Unmodified lanes have similar win rates");
        Console.WriteLine("{0} seeds: mean {1:F3} s, lane wins {2}", races, mean, string.Join(", ", wins));
    }

    static int WinnerForSeed(int seed)
    {
        var race = new DuckRaceGame(seed);
        Start(race);
        Finish(race);
        return race.WinningDuckNumber.Value;
    }

    static void Start(DuckRaceGame race)
    {
        if (!race.TryLockBets() || !race.TryStart()) throw new InvalidOperationException("Could not start the race");
    }

    static void Finish(DuckRaceGame race)
    {
        for (int step = 0; step < 10 * DuckRaceGame.StepsPerSecond && race.Phase == DuckRacePhase.Racing; step++)
            race.AdvanceStep();
        if (race.Phase != DuckRacePhase.AwaitingSettlement) throw new InvalidOperationException("The race did not finish");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
}
