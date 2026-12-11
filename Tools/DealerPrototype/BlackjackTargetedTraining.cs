using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

static partial class BlackjackMonteCarlo
{
    const int DiscoveryRounds = 40000;
    const int RefinementRounds = 160000;
    const int HoldoutRounds = 3000;
    // Leave the seed indices used by the original generator out of the default experiment.
    const int TargetedStart = 1000000;

    static void RunTargeted(string[] args)
    {
        string baselinePath = args[1], candidatePath = args[2], reportPath = args[3], releasePath = args[4];
        int seed = int.Parse(args[5]), minimumRounds = int.Parse(args[6]);
        double near = double.Parse(args[7]), minGain = double.Parse(args[8]), maxDivertLoss = double.Parse(args[10]);
        int targetLimit = int.Parse(args[9]);
        var baseline = BlackjackHitStrategy.Parse(File.ReadAllText(baselinePath));
        Require(baseline != null, "Supply a valid, frozen strategy table.");
        Require(minimumRounds >= 2 && targetLimit >= 1, "Training needs at least two rounds per cell and one target.");

        Console.WriteLine("Targeted training: {0:N0} discovery rounds.", DiscoveryRounds);
        Estimate[] discovery = Evaluate(seed, TargetedStart, DiscoveryRounds, baseline, Dealer.Stand17, true);
        bool[] targets = SelectTargets(discovery, minimumRounds, minGain, targetLimit);
        Console.WriteLine("Selected {0} states. Starting {1:N0} refinement rounds.",
            targets.Count(selected => selected), RefinementRounds);
        Estimate[] refinement = Evaluate(seed, TargetedStart + DiscoveryRounds, RefinementRounds,
            baseline, Dealer.Stand17, true, targets);

        var candidate = new BlackjackHitStrategy();
        var changed = new bool[refinement.Length];
        for (int key = 0; key < refinement.Length; key++)
        {
            char previous = baseline.Choice(key);
            char choice = UpdatedChoice(previous, refinement[key], targets[key], minimumRounds, near, minGain);
            candidate.Set(key, choice);
            changed[key] = choice != previous;
        }

        string serialized = candidate.Serialize();
        var frozenCandidate = BlackjackHitStrategy.Parse(serialized);
        Require(frozenCandidate != null && frozenCandidate.Serialize() == serialized,
            "The candidate must round trip in the Unity resource format.");
        var encoding = new UTF8Encoding(false);
        File.WriteAllText(candidatePath, serialized, encoding);

        int holdoutStart = TargetedStart + DiscoveryRounds + RefinementRounds;
        Console.WriteLine("Frozen candidate changes {0} states. Starting {1:N0} holdout rounds.",
            changed.Count(value => value), HoldoutRounds);
        Validation validation = ComparePolicies(seed, holdoutStart, HoldoutRounds, baseline, frozenCandidate);
        double per100 = 100d * HoldoutRounds / validation.Before.InitialWagers;
        double netLower = validation.Net.Mean - Confidence * validation.Net.Error;
        double divertLower = validation.DivertWindows.Mean - Confidence * validation.DivertWindows.Error;
        double minDivertDelta = -maxDivertLoss * validation.Before.DivertWindows / HoldoutRounds;
        bool release = CanPromote(netLower, divertLower, minDivertDelta);
        string releaseDecision = release ? "promote" : "keep-current";
        bool alreadyReleased = false;
        if (release)
        {
            string current = BlackjackHitStrategy.Parse(File.ReadAllText(releasePath))?.Serialize();
            alreadyReleased = current == serialized;
            Require(alreadyReleased || current == baseline.Serialize(),
                "The default table differs from the frozen baseline and candidate. Review it before replacing it.");
        }

        using (var report = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" })
        {
            report.WriteLine("Blackjack targeted training");
            report.WriteLine("seed={0} discoverySeedIndex={1} refinementSeedIndex={2} holdoutSeedIndex={3}",
                seed, TargetedStart, TargetedStart + DiscoveryRounds, holdoutStart);
            report.WriteLine("configuredSeats={0} initialBet={1} dealer=stand17 skills=off personalities=rotating " +
                "minimumCellRounds={2} minimumGain={3} near={4} targetLimit={5} maxDivertLoss={6:P1}",
                BlackjackGame.SeatCount, Wager, minimumRounds, minGain, near, targetLimit, maxDivertLoss);
            report.WriteLine("discovery baseRounds={0} branchReplays={1}", DiscoveryRounds, discovery.Sum(row => row.Pairs));
            report.WriteLine("refinement baseRounds={0} branchReplays={1} targetCells={2} changedCells={3}",
                RefinementRounds, refinement.Sum(row => row.Pairs), targets.Count(value => value), changed.Count(value => value));

            validation.Before.Write(report, "holdout baseline");
            validation.After.Write(report, "holdout candidate");
            report.WriteLine("holdout pairedNetPer100={0:F5} SE={1:F5} CI95=[{2:F5}, {3:F5}]",
                per100 * validation.Net.Mean, per100 * validation.Net.Error, per100 * netLower,
                per100 * (validation.Net.Mean + Confidence * validation.Net.Error));
            report.WriteLine("holdout pairedDivertPerRound={0:F5} CI95=[{1:F5}, {2:F5}] minimumAllowedDelta={3:F5}",
                validation.DivertWindows.Mean, divertLower,
                validation.DivertWindows.Mean + Confidence * validation.DivertWindows.Error, minDivertDelta);
            report.WriteLine("release={0}", releaseDecision);
            WriteChangedCells(report, discovery, refinement, baseline, candidate, changed);
            WriteTargetedSensitivity(report, seed, holdoutStart, baseline, candidate, changed, minimumRounds);
            WriteTargetedEstimates(report, discovery, refinement, targets);
            File.WriteAllText(reportPath, report.ToString(), encoding);
        }

        if (release && !alreadyReleased) ReplaceReleaseTable(releasePath, serialized, encoding);
        Console.WriteLine("Holdout paired net per 100={0:F5} CI95=[{1:F5}, {2:F5}]. Release: {3}.",
            per100 * validation.Net.Mean, per100 * netLower,
            per100 * (validation.Net.Mean + Confidence * validation.Net.Error), releaseDecision);
        Console.WriteLine("Report: " + reportPath);
    }

    internal static bool[] SelectTargets(Estimate[] estimates, int minimumRounds, double minGain, int limit)
    {
        var ranked = Enumerable.Range(0, estimates.Length)
            .Where(key => estimates[key].Rounds >= minimumRounds)
            .OrderByDescending(key => Priority(estimates[key])).ToArray();
        // Keep space to investigate common fallbacks whose plausible gain clears the minimum.
        int fallbackSlots = Math.Max(1, limit / 4);
        var uncertainFallbacks = ranked.Where(key =>
        {
            Estimate row = estimates[key];
            return row.Fallbacks > 0 && (
                row.Gain(true) + Confidence * row.GainError(true) >= minGain ||
                row.Gain(false) + Confidence * row.GainError(false) >= minGain);
        }).OrderByDescending(key => estimates[key].Fallbacks);

        var chosen = ranked.Where(key => Priority(estimates[key]) > 0).Take(limit - fallbackSlots)
            .Concat(uncertainFallbacks)
            .Concat(ranked.Where(key => Priority(estimates[key]) > 0))
            .Distinct().Take(limit);
        var targets = new bool[estimates.Length];
        foreach (int key in chosen) targets[key] = true;
        return targets;
    }

    static double Priority(Estimate row) => row.Pairs * Math.Max(0,
        Math.Max(row.Gain(true) - row.GainError(true), row.Gain(false) - row.GainError(false)));

    internal static char UpdatedChoice(char previous, Estimate row, bool target, int minimumRounds, double near, double minGain)
    {
        if (!target || row.Rounds < minimumRounds) return previous;
        double advantage = Math.Abs(row.Difference);
        double margin = Confidence * row.Error;
        if (advantage <= margin || advantage + margin <= near) return previous;

        bool hit = row.Difference > 0;
        double gain = row.Gain(hit);
        if (gain < minGain || gain <= Confidence * row.GainError(hit)) return previous;
        return hit ? 'H' : 'S';
    }

    internal static bool CanPromote(double netLower, double divertLower, double minDivertDelta) =>
        netLower > 0 && divertLower >= minDivertDelta;

    static void WriteChangedCells(TextWriter report, Estimate[] discovery, Estimate[] refinement,
        BlackjackHitStrategy baseline, BlackjackHitStrategy candidate, bool[] changed)
    {
        report.WriteLine("changed_hand,total,upcard,visits_per_100_discovery_rounds,old,new,pairs,rounds," +
            "hit_minus_stand,contrast_ci95_low,contrast_ci95_high,gain_vs_baseline,gain_ci95_low,gain_ci95_high");
        foreach (int key in Enumerable.Range(0, changed.Length).Where(key => changed[key])
            .OrderByDescending(key => discovery[key].Pairs * refinement[key].Gain(candidate.Choice(key) == 'H')))
        {
            Estimate row = refinement[key];
            bool hit = candidate.Choice(key) == 'H';
            double margin = Confidence * row.Error, gainMargin = Confidence * row.GainError(hit);
            report.WriteLine("{0},{1:F4},{2},{3},{4},{5},{6:F5},{7:F5},{8:F5},{9:F5},{10:F5},{11:F5}",
                BlackjackHitStrategy.Describe(key), 100d * discovery[key].Pairs / DiscoveryRounds,
                Label(baseline.Choice(key)), candidate.Choice(key), row.Pairs, row.Rounds, row.Difference,
                row.Difference - margin, row.Difference + margin, row.Gain(hit),
                row.Gain(hit) - gainMargin, row.Gain(hit) + gainMargin);
        }
    }

    static void WriteTargetedEstimates(TextWriter report, Estimate[] discovery, Estimate[] refinement, bool[] targets)
    {
        report.WriteLine("phase,hand,total,upcard,decisions,rounds,current_hits,current_stands,fallbacks," +
            "hit_ev,stand_ev,current_ev,hit_minus_stand,paired_se,gain_if_hit,gain_if_stand,priority,target");
        foreach (int key in Enumerable.Range(0, discovery.Length).Where(key => discovery[key].Pairs > 0)
            .OrderByDescending(key => Priority(discovery[key])))
        {
            WriteEstimate(report, "discovery", key, discovery[key], targets[key]);
            if (targets[key]) WriteEstimate(report, "refinement", key, refinement[key], true);
        }
    }

    static void WriteEstimate(TextWriter report, string phase, int key, Estimate row, bool selected)
    {
        report.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7:F5},{8:F5},{9:F5},{10:F5},{11:F5},{12:F5},{13:F5},{14:F5},{15}",
            phase, BlackjackHitStrategy.Describe(key), row.Pairs, row.Rounds, row.CurrentHits,
            row.Pairs - row.CurrentHits, row.Fallbacks, row.Hit / row.Pairs, row.Stand / row.Pairs,
            row.Current / row.Pairs, row.Difference, row.Error, row.Gain(true), row.Gain(false), Priority(row), selected);
    }

    static void WriteTargetedSensitivity(TextWriter report, int seed, int start, BlackjackHitStrategy baseline,
        BlackjackHitStrategy candidate, bool[] changed, int minimumRounds)
    {
        report.WriteLine("sensitivity uses the holdout deck seeds and replays only changed states");
        if (!changed.Any(value => value)) return;
        Estimate[] reference = Evaluate(seed, start, HoldoutRounds, baseline, Dealer.Stand17, true, changed);
        report.WriteLine("sensitivity Stand17 branchReplays={0}", reference.Sum(row => row.Pairs));
        foreach (Dealer dealer in new[] { Dealer.HitSoft17, Dealer.Stand16 })
        {
            Estimate[] variant = Evaluate(seed, start, HoldoutRounds, baseline, dealer, true, changed);
            report.WriteLine("sensitivity {0} branchReplays={1}", dealer, variant.Sum(row => row.Pairs));
            for (int key = 0; key < changed.Length; key++)
            {
                if (!changed[key]) continue;
                Estimate left = reference[key], right = variant[key];
                double leftMargin = Confidence * left.Error, rightMargin = Confidence * right.Error;
                bool hasVariantDirection = right.Pairs > 0 && right.Difference != 0;
                bool oppositeCandidate = hasVariantDirection && (right.Difference > 0) != (candidate.Choice(key) == 'H');
                bool reversesHoldout = hasVariantDirection && left.Pairs > 0 && right.Difference * left.Difference < 0;
                bool supported = right.Rounds >= minimumRounds && Math.Abs(right.Difference) > rightMargin;
                report.WriteLine("{0} {1} candidate={2} oppositeCandidate={3} reversesHoldout={4} reliableVariant={5} " +
                    "stand17={6:F5} +/- {7:F5} variant={8:F5} +/- {9:F5} rounds={10}/{11}",
                    dealer, BlackjackHitStrategy.Describe(key), candidate.Choice(key),
                    hasVariantDirection ? oppositeCandidate.ToString() : "unresolved", reversesHoldout, supported,
                    left.Difference, leftMargin, right.Difference, rightMargin, left.Rounds, right.Rounds);
            }
        }
    }

    static string Label(char choice) => choice == '\0' ? "fallback" : choice.ToString();

    static void ReplaceReleaseTable(string path, string text, Encoding encoding)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, text, encoding);
            File.Replace(temporary, path, null);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
