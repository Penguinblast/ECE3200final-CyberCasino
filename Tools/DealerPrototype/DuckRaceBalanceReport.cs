using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using CyberCasino.GuestBehavior;

static class DuckRaceBalanceReport
{
    const int SampleSize = 4096;
    const int InterventionTick = 4 * DuckRaceGame.StepsPerSecond;
    const double CloseGap = 0.025;

    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var data = new JavaScriptSerializer().Deserialize<GuestCatalogData>(File.ReadAllText(args[0]));
        var catalog = new GuestCatalog(data);
        var wins = new int[DuckRaceGame.DuckCount];
        var revenue = new long[3];
        double totalSeconds = 0;
        int close = 0, limiterChanges = 0, capacitorChanges = 0;
        var thresholds = new[] { 60, 65, 68, 72 };
        var inspectionCounts = new int[thresholds.Length];

        for (int seed = 0; seed < SampleSize; seed++)
        {
            var baseline = Start(seed, 40, 40, 2);
            Advance(baseline, InterventionTick);
            int[] leaders = Enumerable.Range(1, DuckRaceGame.DuckCount).OrderByDescending(baseline.GetProgress).Take(2).ToArray();
            bool closeRace = baseline.GetProgress(leaders[0]) - baseline.GetProgress(leaders[1]) <= CloseGap;
            Finish(baseline);
            int winner = baseline.WinningDuckNumber.Value;
            wins[winner - 1]++;
            totalSeconds += baseline.ElapsedSeconds;
            revenue[0] += baseline.HouseNetChips;

            var uneven = Start(seed, 100, 40, 2);
            Finish(uneven);
            revenue[1] += uneven.HouseNetChips;
            var concentrated = Start(seed, 60, 40, 1);
            Finish(concentrated);
            revenue[2] += concentrated.HouseNetChips;

            if (closeRace)
            {
                close++;
                if (WithSkill(seed, DuckRaceSkill.MotorLimiter, leaders[0]) != winner) limiterChanges++;
                if (WithSkill(seed, DuckRaceSkill.SpareCapacitor, leaders[1]) != winner) capacitorChanges++;
            }

            for (int i = 0; i < thresholds.Length; i++)
                if (TriggersInspection(catalog, seed, thresholds[i])) inspectionCounts[i]++;
        }

        Console.WriteLine("Seeds: 0..{0} ({1}); mean race duration: {2:F6} s", SampleSize - 1, SampleSize, totalSeconds / SampleSize);
        Console.WriteLine("Lane wins: " + string.Join(" | ", wins.Select(count => $"{count} ({Share(count, SampleSize)})")));
        Console.WriteLine("Close at 4.0 s (gap <= 2.5% of track): {0}; limiter changes {1} ({2}); capacitor changes {3} ({4})",
            close, limiterChanges, Share(limiterChanges, close), capacitorChanges, Share(capacitorChanges, close));
        var wagers = new[] { "40 @ lane 1 + 40 @ lane 2", "100 @ lane 1 + 40 @ lane 2", "60 + 40 @ lane 1" };
        for (int i = 0; i < wagers.Length; i++)
            Console.WriteLine("House net {0}: {1:+0;-0;0} total, {2:+0.000;-0.000;0.000} chips per race",
                wagers[i], revenue[i], revenue[i] / (double)SampleSize);
        for (int i = 0; i < thresholds.Length; i++)
            Console.WriteLine("Inspection at threshold {0} with both skills and fresh guests: {1} ({2})",
                thresholds[i], inspectionCounts[i], Share(inspectionCounts[i], SampleSize));
    }

    static int WithSkill(int seed, DuckRaceSkill skill, int duck)
    {
        var race = Start(seed, 40, 40, 2);
        Advance(race, InterventionTick);
        if (!race.TryUseSkill(skill, duck)) throw new InvalidOperationException("Could not apply the intervention at four seconds.");
        Finish(race);
        return race.WinningDuckNumber.Value;
    }

    static DuckRaceGame Start(int seed, int first, int second, int secondLane)
    {
        var race = new DuckRaceGame(seed);
        if (!race.TryPlaceBet("first", 1, first, 400) || !race.TryPlaceBet("second", secondLane, second, 400) ||
            !race.TryLockBets() || !race.TryStart()) throw new InvalidOperationException("Could not start the fixture race.");
        return race;
    }

    static void Advance(DuckRaceGame race, int steps)
    {
        for (int step = 0; step < steps && race.Phase == DuckRacePhase.Racing; step++) race.AdvanceStep();
    }

    static void Finish(DuckRaceGame race)
    {
        Advance(race, 12 * DuckRaceGame.StepsPerSecond);
        if (!race.TrySettle()) throw new InvalidOperationException("Race did not settle.");
    }

    static bool TriggersInspection(GuestCatalog catalog, int seed, int threshold)
    {
        var options = new[] { new BetOption("duck-1", BetRisk.Standard) };
        var guests = new GuestTableSession(DuckRaceGame.AnchorId, catalog, 2, options, seed, threshold);
        string[] observers = guests.GetSnapshot().Guests.Select(guest => guest.Id).ToArray();
        guests.ObserveAction("limiter", observers, DuckRaceGame.MotorLimiterExposure);
        guests.ObserveAction("capacitor", observers, DuckRaceGame.SpareCapacitorExposure);
        return guests.GetSnapshot().PendingInspection != null;
    }

    static string Share(int count, int total) => (count / (double)total).ToString("P2");
}
