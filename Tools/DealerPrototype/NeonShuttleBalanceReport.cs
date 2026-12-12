using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CyberCasino.GuestBehavior;

static class NeonShuttleBalanceReport
{
    const int SeedCount = 100;
    const int MaximumSteps = NeonShuttleGame.GateCount * (NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks);
    static readonly int[] DelayGates = { 0, 3, 4 };
    static readonly string[] Policies = { "No delay", "Save for gate 3", "Save for gate 4" };
    static readonly int[][] ExpectedWeights =
    {
        new[] { 76, 7, 17 }, new[] { 70, 8, 22 }, new[] { 60, 9, 31 }, new[] { 59, 10, 31 }
    };

    sealed class Totals
    {
        internal decimal Bets, Returns, EmptyGuests, Guests, SignatureRounds, HouseNet;

        internal void Add(NeonShuttleGame game, decimal probability)
        {
            Bets += probability * game.Results.Sum(result => result.BetChips);
            Returns += probability * game.Results.Sum(result => result.ReturnChips);
            EmptyGuests += probability * game.Results.Count(result => result.ReturnChips == 0);
            Guests += probability * game.Results.Count;
            if (game.Results.Any(result => result.CashOutGateNumber >= 3)) SignatureRounds += probability;
            HouseNet += probability * game.HouseNetChips;
        }
    }

    public static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var guests = CreateGuests();
        var distributions = Enumerable.Range(1, NeonShuttleGame.GateCount).Select(gate =>
            Enumerable.Range(0, 100).GroupBy(roll => NeonShuttleGame.GetSampleCloseTick(gate, roll))
                .Select(group => (Tick: group.Key, Weight: group.Count())).ToArray()).ToArray();
        for (int gate = 0; gate < distributions.Length; gate++)
        {
            Require(distributions[gate].Select(sample => sample.Tick).SequenceEqual(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.RecoverableCloseTick, NeonShuttleGame.HardCloseTick }) &&
                distributions[gate].Select(sample => sample.Weight).SequenceEqual(ExpectedWeights[gate]),
                "Unexpected closing tick distribution for gate " + (gate + 1));
        }

        var totals = DelayGates.Select(_ => new Totals()).ToArray();
        var outcomes = new Dictionary<string, string[]>();
        decimal totalProbability = 0;
        foreach (var first in distributions[0])
        foreach (var second in distributions[1])
        foreach (var third in distributions[2])
        foreach (var fourth in distributions[3])
        {
            var ticks = new[] { first.Tick, second.Tick, third.Tick, fourth.Tick };
            decimal probability = first.Weight * second.Weight * third.Weight * fourth.Weight / 100000000m;
            totalProbability += probability;
            var signatures = new string[DelayGates.Length];
            for (int policy = 0; policy < DelayGates.Length; policy++)
            {
                var game = new NeonShuttleGame(ticks);
                Run(game, guests, DelayGates[policy]);
                totals[policy].Add(game, probability);
                signatures[policy] = DescribeResult(game);
            }
            outcomes.Add(string.Join(",", ticks), signatures);
        }
        Require(outcomes.Count == 81 && totalProbability == 1m, "The 81 combinations must carry all probability mass.");

        var roster = new NeonShuttleGame(0);
        Require(roster.TryLockBets(guests), "The balance roster must lock three wagers.");
        Console.WriteLine("Roster (target gate / stake): " +
            string.Join(", ", roster.Bets.OrderBy(bet => bet.TargetGateNumber).Select(bet => bet.TargetGateNumber + "/" + bet.Amount)));
        Console.WriteLine("| Policy | Return / stakes | Empty-handed wagers | Rounds with 3x+ | Mean house chips |");
        Console.WriteLine("|---|---:|---:|---:|---:|");
        for (int i = 0; i < Policies.Length; i++)
        {
            Totals total = totals[i];
            Console.WriteLine("| {0} | {1:P2} | {2:P2} | {3:P2} | {4:+0.00;-0.00;0.00} |",
                Policies[i], total.Returns / total.Bets, total.EmptyGuests / total.Guests, total.SignatureRounds, total.HouseNet);
        }

        CheckSeeds(guests, outcomes);
    }

    static void CheckSeeds(GuestTableSession guests, Dictionary<string, string[]> outcomes)
    {
        int failures = 0;
        for (int seed = 0; seed < SeedCount; seed++)
        {
            var random = new Random(seed);
            int[] expected = ExpectedWeights.Select(weights => ExpectedTick(random.Next(100), weights)).ToArray();
            for (int i = 0; i < DelayGates.Length; i++)
            {
                try
                {
                    var game = new NeonShuttleGame(seed);
                    var sampled = Enumerable.Range(1, NeonShuttleGame.GateCount).Select(game.GetEffectiveGateCloseTick).ToArray();
                    Require(sampled.SequenceEqual(expected), "sampled ticks " + string.Join(",", sampled) +
                        " differ from " + string.Join(",", expected));
                    Run(game, guests, DelayGates[i]);
                    Require(DescribeResult(game) == outcomes[string.Join(",", expected)][i], "seeded result differs from injected result");
                }
                catch (InvalidOperationException error)
                {
                    failures++;
                    Console.Error.WriteLine("Seed {0}, {1}: {2}", seed, Policies[i], error.Message);
                }
            }
        }
        if (failures > 0) throw new InvalidOperationException(failures + " seeded policy runs failed.");
    }

    static int ExpectedTick(int roll, int[] weights) => roll < weights[0] ? NeonShuttleGame.NaturalPassTick : roll < weights[0] + weights[1] ? NeonShuttleGame.RecoverableCloseTick : NeonShuttleGame.HardCloseTick;

    static void Run(NeonShuttleGame game, GuestTableSession guests, int delayGate)
    {
        Require(game.TryLockBets(guests) && game.TryStart() && game.Bets.Count == 3, "Could not start a three-wager round.");
        for (int step = 0; step < MaximumSteps; step++)
        {
            if (game.Phase == NeonShuttlePhase.Preparing && game.PhaseTicks == 0 && game.CurrentGateNumber == delayGate)
                Require(game.TryDelayGate(delayGate), "The planned delay was rejected during preparation.");
            game.AdvanceStep();
            if (game.Phase == NeonShuttlePhase.Completed || game.Phase == NeonShuttlePhase.Failed) break;
        }
        Require((game.Phase == NeonShuttlePhase.Completed || game.Phase == NeonShuttlePhase.Failed) &&
            game.Results.Count == game.Bets.Count && game.Results.Count == game.Settlements.Count, "Round did not settle all wagers.");
        Require(game.HouseNetChips == -game.Results.Sum(result => (long)result.NetChips) &&
            game.Results.All(result => result.Settlement.ChipDelta == result.NetChips &&
                (result.CashOutGateNumber.HasValue
                    ? result.CashOutGateNumber <= game.ClearedGateCount && result.CashOutGateNumber == result.TargetGateNumber &&
                      result.Settlement.Outcome == GuestRoundOutcome.Win
                    : result.ReturnChips == 0 && result.Settlement.Outcome == GuestRoundOutcome.Loss)),
            "Guest settlement and house net disagree.");
    }

    static string DescribeResult(NeonShuttleGame game) => game.Phase + "/" + game.ClearedGateCount + "/" +
        game.DelayedGateNumber + "/" + game.HouseNetChips + "/" + string.Join(";",
            game.Results.Select(result => result.TargetGateNumber + "," + result.CashOutGateNumber + "," + result.ReturnChips));

    static GuestTableSession CreateGuests()
    {
        var catalog = new GuestCatalog(new GuestCatalogData
        {
            names = new[] { "Lin", "Morgan", "Rui" },
            identities = new[]
            {
                Identity(1, 400, "\u8c28\u614e", "\u77e5\u8db3"), // Cautious, content
                Identity(2, 400, "\u968f\u5927\u6d41", "\u8d2a\u5fc3"), // Follower, greedy
                Identity(3, 700, "\u597d\u8d4c", "\u80c6\u5927") // Gambler, bold
            },
            relationships = Array.Empty<GuestCatalogData.Relationship>()
        });
        return new GuestTableSession(NeonShuttleGame.AnchorId, catalog, NeonShuttleGame.GuestCount,
            new[] { new BetOption(NeonShuttleGame.BetOptionId, BetRisk.Standard) }, seed: 14);
    }

    static GuestCatalogData.Identity Identity(int id, int chips, string firstTrait, string secondTrait) =>
        new GuestCatalogData.Identity
        {
            id = id,
            name = "Balance rider " + id,
            startingChips = chips,
            traits = new[] { firstTrait, secondTrait },
            introductions = new[] { "One", "Two", "Three" }
        };

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
