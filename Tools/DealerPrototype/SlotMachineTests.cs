using System;
using System.Collections.Generic;
using System.Linq;

static class SlotMachineTests
{
    static readonly int[] Multipliers = { 0, 1, 2, 5, 10 };
    static int checks;

    public static void Main(string[] args)
    {
        if (args.Contains("--balance")) { ReportContractBalance(); return; }
        LeverPaysOnce();
        RatesAndReturnTable();
        SeededPayoutsAndSettlement();
        TrafficRespondsToEdgeChanges();
        MiddleEdgesEarnMoreOverTime();
        FramePartitionsProduceTheSameSpins();
        RecentMetricsFollowOperatingTime();
        SkillsUseSharedOddsAndTraffic();
        SkillsAndInspectionFollowTheirClocks();
        Console.WriteLine("PASS: " + checks + " slot machine checks");
    }

    static void LeverPaysOnce()
    {
        var lever = new SlotLever();
        var random = new Random(27);
        int wins = 0;
        for (int i = 0; i < 60000; i++)
        {
            if (!lever.Pull(random) || lever.Pull(random) || lever.Tick(0) != 0 || lever.Tick(1.5f) != 0 || lever.Stopped != 1)
                throw new Exception("Invalid lever timing or overlapping pulls");
            bool match = lever.left == lever.middle && lever.middle == lever.right;
            int paid = lever.Tick(2f);
            if (paid != (match ? 300 : 0) || lever.Stopped != 3 || lever.Busy != match || lever.Tick(4f) != 0)
                throw new Exception("Manual prize must pay exactly once on a triple");
            if (match) wins++;
        }
        Check(wins > 850 && wins < 1150, "Manual jackpot approximately 1 in 60");
    }

    static void RatesAndReturnTable()
    {
        var game = new SlotMachineGame(seed: 1);
        Check(game.HouseEdgePercent == 10 && Close(game.CurrentTraffic, 8.0 / 9),
            "Start open at the default edge and traffic");
        Check(!game.TrySetHouseEdge(4) && !game.TrySetHouseEdge(31) && game.HouseEdgePercent == 10,
            "Reject rates outside the supported range");

        for (int edge = 5; edge <= 30; edge++)
        {
            Check(game.TrySetHouseEdge(edge), "Accept every whole percentage point, including " + edge);
            int[] chances = Multipliers.Select(game.GetPayoutChancePercent).ToArray();
            Check(chances.SequenceEqual(new[] { 43 + edge, 37 - edge, 14, 5, 1 }) && chances.Sum() == 100,
                "Use the configured payout table at " + edge);
            int weightedPayout = Multipliers.Select((multiplier, index) => multiplier * chances[index]).Sum();
            Check(weightedPayout == 100 - edge && Close(game.ExpectedReturnRate, weightedPayout / 100.0),
                "Match the expected return rate at " + edge);
        }
    }

    static void SeededPayoutsAndSettlement()
    {
        const int seed = 12345;
        var game = new SlotMachineGame(seed);
        var random = new Random(seed);
        var spins = game.Tick(1125);
        Check(spins.Count == 1000 && Close(game.BetProgress, 0), "Accumulate one wager per full traffic-second");
        Check(spins.Select(spin => spin.PayoutMultiplier).SequenceEqual(Enumerable.Range(0, spins.Count)
            .Select(_ => ExpectedMultiplier(random.Next(100)))), "Use the seed and payout weights on actual spins");
        Check(spins.Select(spin => spin.PayoutMultiplier).Distinct().Count() == Multipliers.Length,
            "The settlement sample covers every payout");
        Check(spins.All(spin => spin.WagerChips == 2 && spin.PayoutChips == 2 * spin.PayoutMultiplier
            && spin.HouseNetChips == 2 - spin.PayoutChips), "Settle the actual wager minus the full payout");
        Check(spins.First(spin => spin.PayoutMultiplier == 1).HouseNetChips == 0
            && spins.First(spin => spin.PayoutMultiplier == 10).HouseNetChips == -18,
            "Refunded stakes break even and jackpots post losses");
    }

    static int ExpectedMultiplier(int roll, int houseEdge = 10)
    {
        if (roll < 43 + houseEdge) return 0;
        if (roll < 80) return 1;
        if (roll < 94) return 2;
        if (roll < 99) return 5;
        return 10;
    }

    static void TrafficRespondsToEdgeChanges()
    {
        var game = new SlotMachineGame(seed: 2);
        game.Tick(0.5);
        double progress = game.BetProgress;
        game.TrySetHouseEdge(20);
        Check(Close(game.CurrentTraffic, 5.0 / 9), "A higher edge immediately limits traffic");
        game.TrySetHouseEdge(30);
        Check(game.CurrentTraffic == 0 && game.TargetTraffic == 0 && game.Tick(600).Count == 0
            && game.BetProgress == progress, "Full edge draws no new bets and freezes partial progress");

        game.TrySetHouseEdge(5);
        Check(game.CurrentTraffic == 0 && Close(game.TargetTraffic, 35.0 / 36),
            "Lowering the edge changes the target before the crowd returns");
        Check(new[] { 0, -1, double.NaN, double.NegativeInfinity, double.PositiveInfinity }
            .All(seconds => game.Tick(seconds).Count == 0) && game.CurrentTraffic == 0 && game.BetProgress == progress,
            "Nonpositive and nonfinite time leave the simulation unchanged");
        Check(game.Tick(1).Count == 0 && Close(game.CurrentTraffic, 0.20) && Close(game.BetProgress, progress + 0.10),
            "Accumulate the area under recovering traffic rather than its ending rate");
        game.Tick(10);
        Check(Close(game.CurrentTraffic, game.TargetTraffic), "Recover up to the new target");
    }

    static void MiddleEdgesEarnMoreOverTime()
    {
        double low = NetPerSecond(5);
        double middle = NetPerSecond(17);
        double high = NetPerSecond(25);
        double full = NetPerSecond(30);
        Check(middle > low && middle > high && middle > full && full == 0,
            "Middle edge earns more than both ends, and the maximum edge earns nothing");
        Console.WriteLine(FormattableString.Invariant(
            $"Net chips/second (seed 7391): 5%={low:F3}, 17%={middle:F3}, 25%={high:F3}, 30%={full:F3}"));
    }

    static double NetPerSecond(int edge)
    {
        const int sampleSeconds = 120000;
        var game = new SlotMachineGame(seed: 7391);
        game.TrySetHouseEdge(edge);
        game.Tick(10); // Let traffic reach the target before the measurement.
        return game.Tick(sampleSeconds).Sum(spin => spin.HouseNetChips) / (double)sampleSeconds;
    }

    static void FramePartitionsProduceTheSameSpins()
    {
        var largeFrames = new SlotMachineGame(seed: 777);
        var smallFrames = new SlotMachineGame(seed: 777);
        int[] framePattern = { 7, 16, 33, 1, 87 };
        int[] edges = { 10, 5, 30, 15, 25, 5, 12 };
        int[] durations = { 1125, 1750, 7500, 400, 2460, 37500, 360000 };

        for (int segment = 0; segment < edges.Length; segment++)
        {
            largeFrames.TrySetHouseEdge(edges[segment]);
            smallFrames.TrySetHouseEdge(edges[segment]);

            var largeSpins = largeFrames.Tick(durations[segment] / 1000.0);
            var smallSpins = new List<SlotMachineSpin>();
            int remaining = durations[segment];
            for (int frame = 0; remaining > 0; frame++)
            {
                int milliseconds = Math.Min(remaining, framePattern[frame % framePattern.Length]);
                smallSpins.AddRange(smallFrames.Tick(milliseconds / 1000.0));
                remaining -= milliseconds;
            }

            Check(largeSpins.Select(spin => spin.PayoutMultiplier).SequenceEqual(smallSpins.Select(spin => spin.PayoutMultiplier)),
                "Frame partitions emit the same seeded spin sequence in segment " + segment);
            Check(Close(largeFrames.CurrentTraffic, smallFrames.CurrentTraffic) && Close(largeFrames.BetProgress, smallFrames.BetProgress),
                "Frame partitions preserve traffic and bet progress in segment " + segment);
            Check(largeFrames.RecentNetChips == smallFrames.RecentNetChips,
                "Frame partitions preserve the rolling net in segment " + segment);
        }
    }

    static void RecentMetricsFollowOperatingTime()
    {
        var game = new SlotMachineGame(seed: 12345);
        var spins = game.Tick(45);
        int expectedNet = spins.Skip(13).Sum(spin => spin.HouseNetChips); // Spins are 1.125 s apart. The first 13 precede the cutoff at 15 s.
        Check(Close(game.ExpectedNetChipsPerSecond, 2 * 0.10 * 8 / 9), "Forecast uses the current traffic and house edge");
        Check(game.RecentNetChips == expectedNet && game.RecentPayoutCount == 5, "Use actual payouts only from the past 30 operating seconds");
        Check(Enumerable.Range(0, 5).Select(i => game.GetRecentPayout(i).PayoutMultiplier)
            .SequenceEqual(spins.Reverse().Take(5).Select(spin => spin.PayoutMultiplier)), "Display recent payouts newest first");

        game = new SlotMachineGame(game.Capture());
        Check(game.RecentNetChips == expectedNet && game.RecentPayoutCount == 5, "Preserve recent metrics on save and reload");
        game.TrySetHouseEdge(30);
        game.Tick(30);
        Check(game.RecentNetChips == 0 && game.RecentPayoutCount == 5 && game.ExpectedNetChipsPerSecond == 0,
            "Recent net expires after 30 operating seconds without guests, while the last payouts remain visible");
    }

    static void SkillsUseSharedOddsAndTraffic()
    {
        var settings = new SlotMachineSkillSettings();
        const int seed = 12345;
        var game = new SlotMachineGame(seed);
        var rolls = new Random(seed);
        Check(game.TryActivate(SlotMachineSkill.PayoutSkim, settings.payoutSkim) && game.HouseEdgePercent == 10 &&
            game.EffectiveHouseEdgePercent == 14 && Close(game.ExpectedReturnRate, 0.86) &&
            Close(game.TargetTraffic, 1 - 14.0 * 14 / 900) && Close(game.CurrentTraffic, game.TargetTraffic),
            "Skim raises only the effective edge and uses it for return and target traffic");
        Check(!game.TryActivate(SlotMachineSkill.PlantGuests, settings.plantGuests), "Skill effects cannot overlap");

        var active = game.Tick(19);
        Check(active.Select(spin => spin.PayoutMultiplier).SequenceEqual(Enumerable.Range(0, active.Count)
            .Select(_ => ExpectedMultiplier(rolls.Next(100), 14))), "The payout roll uses the displayed effective edge throughout the skill");
        var saved = new SlotMachineGame(game.Capture());
        Check(saved.ActiveSkill == SlotMachineSkill.PayoutSkim && Close(saved.EffectSecondsRemaining, 1) &&
            Close(saved.Cooldown(SlotMachineSkill.PayoutSkim), 16), "Restoring a running effect preserves duration and cooldown");
        var finalBoosted = saved.Tick(1);
        Check(finalBoosted.Select(spin => spin.PayoutMultiplier).SequenceEqual(Enumerable.Range(0, finalBoosted.Count)
            .Select(_ => ExpectedMultiplier(rolls.Next(100), 14))) && saved.EffectiveHouseEdgePercent == 10 &&
            Close(saved.ExpectedReturnRate, 0.90), "At expiry the effective edge and return display reset together");
        var baseline = saved.Tick(10);
        Check(baseline.Select(spin => spin.PayoutMultiplier).SequenceEqual(Enumerable.Range(0, baseline.Count)
            .Select(_ => ExpectedMultiplier(rolls.Next(100)))) &&
            !saved.TryActivate(SlotMachineSkill.PayoutSkim, settings.payoutSkim), "Baseline rolls resume immediately and reuse remains on cooldown");
        saved.Tick(5);
        Check(saved.TryActivate(SlotMachineSkill.PayoutSkim, settings.payoutSkim), "Skim can be reused when its cooldown expires");

        var planted = new SlotMachineGame(seed);
        planted.TrySetHouseEdge(20);
        Check(planted.TryActivate(SlotMachineSkill.PlantGuests, settings.plantGuests) &&
            Close(planted.TargetTraffic, 1.25 * (1 - 20.0 * 20 / 900)) && planted.GetPayoutChancePercent(0) == 63,
            "Planting multiplies target traffic and leaves the payout odds alone");
        planted.TrySetHouseEdge(5);
        Check(planted.TargetTraffic == 1, "Planting caps traffic at one hundred percent");
        planted.Tick(20);
        Check(Close(planted.CurrentTraffic, planted.TargetTraffic) && planted.CurrentTraffic < 1,
            "Boosted traffic is capped back to normal when the effect expires");

        var capped = new SlotMachineGame(seed);
        capped.TrySetHouseEdge(28);
        Check(capped.TryActivate(SlotMachineSkill.PayoutSkim, settings.payoutSkim) && capped.EffectiveHouseEdgePercent == 30 &&
            capped.TargetTraffic == 0 && capped.GetPayoutChancePercent(0) == 73 && capped.Tick(20).Count == 0,
            "Skim respects the edge cap, including its effect on traffic and actual wagers");
    }

    static void SkillsAndInspectionFollowTheirClocks()
    {
        const int seed = 777;
        var tuning = new SlotMachineSkillTuning(3, 100, 35);
        var game = new SlotMachineGame(seed);
        game.Tick(0.5);
        double progress = game.BetProgress;
        Check(game.TryActivate(SlotMachineSkill.PayoutSkim, tuning) && game.IsInspecting && game.Exposure == 100,
            "Reaching the exposure limit starts an inspection");
        Check(game.Tick(6).Count == 0 && game.InspectionSecondsRemaining == 9 && game.BetProgress == progress &&
            game.EffectSecondsRemaining == 20 && game.Cooldown(SlotMachineSkill.PayoutSkim) == 35 && game.ExpectedNetChipsPerSecond == 0,
            "Inspection advances on foreground time, while bets, effect and cooldown remain frozen");
        var restored = new SlotMachineGame(game.Capture());
        Check(restored.InspectionSecondsRemaining == 9 && restored.Tick(9).Count == 0 && !restored.IsInspecting &&
            restored.Exposure == 0 && restored.EffectSecondsRemaining == 20, "Reloading a partial inspection resumes its timer and clears exposure on completion");
        var resumed = restored.Tick(21);
        var uninterrupted = game.Tick(30);
        Check(resumed.Select(spin => spin.PayoutMultiplier).SequenceEqual(uninterrupted.Select(spin => spin.PayoutMultiplier)) &&
            resumed.Count > 0 && restored.ActiveSkill == SlotMachineSkill.None && Close(restored.BetProgress, game.BetProgress),
            "Returning from inspection and expiring the effect mid-frame preserves deterministic settlement");
    }

    static void ReportContractBalance()
    {
        const int samples = 4096;
        const int firstSeed = 7391;
        const int duration = 90;
        const int goal = 60;
        Console.WriteLine($"90-second net profit in chips, seeds {firstSeed} through {firstSeed + samples - 1}, starting traffic at target");
        Console.WriteLine("Edge,Mean,StdDev,P10,P90,ContractHitPercent");
        for (int edge = 5; edge <= 30; edge++)
        {
            var results = new int[samples];
            int completed = 0;
            for (int i = 0; i < samples; i++)
            {
                var game = CreateAtTarget(firstSeed + i, edge);
                int net = 0;
                int peak = 0;
                foreach (var spin in game.Tick(duration))
                {
                    net += spin.HouseNetChips;
                    peak = Math.Max(peak, net);
                }
                results[i] = net;
                if (peak >= goal) completed++;
            }

            double mean = results.Average();
            double deviation = Math.Sqrt(results.Average(net => (net - mean) * (net - mean)));
            Array.Sort(results);
            int p10 = results[(samples - 1) / 10];
            int p90 = results[(samples - 1) * 9 / 10];
            Console.WriteLine(FormattableString.Invariant($"{edge},{mean:F2},{deviation:F2},{p10},{p90},{100.0 * completed / samples:F3}"));
        }

        var settings = new SlotMachineSkillSettings();
        Console.WriteLine("One activation at the start, paired mean change in HOUSE chips over the same seeds");
        foreach (int edge in new[] { 10, 17 })
        {
            foreach (var skill in new[] { SlotMachineSkill.PayoutSkim, SlotMachineSkill.PlantGuests })
            {
                int change = 0;
                for (int i = 0; i < samples; i++)
                {
                    var baseline = CreateAtTarget(firstSeed + i, edge);
                    var active = CreateAtTarget(firstSeed + i, edge);
                    if (!active.TryActivate(skill, settings.For(skill))) throw new InvalidOperationException("Balance skill could not activate");
                    change += active.Tick(duration).Sum(spin => spin.HouseNetChips) - baseline.Tick(duration).Sum(spin => spin.HouseNetChips);
                }
                Console.WriteLine(FormattableString.Invariant($"{edge}%,{skill},{(double)change / samples:+0.00;-0.00;0.00}"));
            }
        }
    }

    static SlotMachineGame CreateAtTarget(int seed, int edge)
    {
        var game = new SlotMachineGame(seed);
        game.TrySetHouseEdge(edge);
        var state = game.Capture();
        state.traffic = game.TargetTraffic;
        return new SlotMachineGame(state);
    }

    static bool Close(double first, double second) => Math.Abs(first - second) < 1e-9;

    static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
        checks++;
    }
}
