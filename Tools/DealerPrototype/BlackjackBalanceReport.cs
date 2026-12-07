#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Copy into Assets of a BlackjackValidation-* project and run with
// -batchmode -executeMethod BlackjackBalanceReport.Run.
public static class BlackjackBalanceReport
{
    const int SeriesCount = 32;
    const int RoundsPerSeries = 24;
    const float Step = .05f;
    const float InspectionDelay = 1f;
    static readonly FieldInfo GameField = typeof(BlackjackTable).GetField("game", BindingFlags.Instance | BindingFlags.NonPublic);

    sealed class Series
    {
        internal long HouseNet, Committed;
        internal int Uses, Inspections;
        internal double Seconds;
    }

    public static void Run()
    {
        try
        {
            Require(Application.productName.StartsWith("BlackjackValidation-", StringComparison.Ordinal), "Use an isolated Blackjack validation project");
            Debug.Log($"BLACKJACK_BALANCE_SETUP series={SeriesCount} roundsPerSeries={RoundsPerSeries} " +
                "seed=19005+997*i tick=0.05s inspectionDelay=1s upgrades=off inspection=purge dealer=stand17");
            Series[] baseline = Enumerable.Range(0, SeriesCount).Select(i => PlaySeries(i, null)).ToArray();
            Print("none", baseline, baseline);
            Print("divert", Enumerable.Range(0, SeriesCount).Select(i => PlaySeries(i, BlackjackSkill.DivertHit)).ToArray(), baseline);
            Print("bury", Enumerable.Range(0, SeriesCount).Select(i => PlaySeries(i, BlackjackSkill.BuryTop)).ToArray(), baseline);
            Debug.Log("BLACKJACK_BALANCE_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    static Series PlaySeries(int index, BlackjackSkill? skill)
    {
        int seed = 19005 + 997 * index;
        string savePath = Path.Combine(Application.persistentDataPath, "blackjack-balance-" + Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(savePath, "{\"version\":1,\"credits\":10000}");
        try
        {
            var session = new CasinoSession(savePath);
            session.EnterTable(BlackjackGame.AnchorId);
            var table = new BlackjackTable(seed);
            table.Open(session);
            var summary = new Series();
            for (int round = 0; round < RoundsPerSeries; round++)
            {
                Require(table.LockBets(), "A seeded round requires an eligible wager");
                var game = (BlackjackGame)GameField.GetValue(table);
                bool used = false;
                int ticks = 0;
                while (!table.IsShowingResult)
                {
                    Require(++ticks <= 1800, "The live round did not finish within 90 simulated seconds");
                    if (table.HasInspection)
                    {
                        summary.Inspections++;
                        summary.Seconds += InspectionDelay;
                        Require(table.TryPurgeInspection(), "A benchmark inspection must clear");
                    }
                    if (table.CanStandDealer)
                    {
                        bool hit = new BlackjackHandValue(game.VisibleDealerCards).Total < 17;
                        Require(hit ? table.TryRequestDealerHit() : table.TryStandDealer(), "The scripted dealer decision must succeed");
                    }
                    if (skill.HasValue && !used && table.TryStartSkill(skill.Value))
                    {
                        used = true;
                        summary.Uses++;
                    }
                    if (table.CanDealNext) Require(table.TryDealNext(), "An available deal must issue one card");
                    table.Tick(Step);
                }

                Require(game.Phase == BlackjackPhase.Settled && game.HasValidCardInventory() && session.Run.HasOffer,
                    "Every tested round settles with an intact shoe and exactly one offer");
                summary.Seconds += ticks * (double)Step;
                summary.HouseNet += game.HouseNetChips;
                summary.Committed += game.Seats.Sum(seat => (long)seat.CommittedWager);

                // Keep ranks equal across policies while retaining the live session and surveillance curve.
                session.Run.choices = Array.Empty<UpgradeId>();
                table.ContinueAfterReward();
            }

            Require(summary.HouseNet == session.HouseProfit, "The benchmark result must match the actual casino ledger");
            return summary;
        }
        finally
        {
            foreach (string suffix in new[] { "", ".bak", ".tmp" }) File.Delete(savePath + suffix);
        }
    }

    static void Print(string label, Series[] sample, Series[] baseline)
    {
        int rounds = sample.Length * RoundsPerSeries;
        long net = sample.Sum(series => series.HouseNet);
        long wagers = sample.Sum(series => series.Committed);
        double[] paired = sample.Zip(baseline, (series, control) =>
            (series.HouseNet - control.HouseNet) / (double)RoundsPerSeries).ToArray();
        double meanDifference = paired.Average();
        double standardError = Math.Sqrt(paired.Sum(value => Math.Pow(value - meanDifference, 2)) /
            (paired.Length * (paired.Length - 1)));
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "BLACKJACK_BALANCE_RESULT mode={0} rounds={1} uses={2} net={3} wagered={4} netPerRound={5:F3} " +
            "netPctWagered={6:F3} inspections={7} secondsPerRound={8:F3} pairedDelta={9:F3} pairedSE={10:F3}",
            label, rounds, sample.Sum(series => series.Uses), net, wagers, (double)net / rounds, 100d * net / wagers,
            sample.Sum(series => series.Inspections), sample.Sum(series => series.Seconds) / rounds, meanDifference, standardError));
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
