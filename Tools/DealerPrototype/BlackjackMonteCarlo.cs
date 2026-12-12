using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

static partial class BlackjackMonteCarlo
{
    const int Wager = 10;
    const double Confidence = 1.96;
    static readonly string[] Personalities = { "", "谨慎", "胆大" };

    enum Dealer { Stand17, HitSoft17, Stand16 }

    readonly struct Decision
    {
        internal readonly int Key, Seat;
        internal readonly bool Hit, Fallback;

        internal Decision(int key, int seat, bool hit, bool fallback)
        {
            Key = key;
            Seat = seat;
            Hit = hit;
            Fallback = fallback;
        }
    }

    internal struct RoundSample
    {
        internal int Count, CurrentHits, Fallbacks;
        internal double Hit, Stand, Current;

        internal void Add(bool hit, bool fallback, double current, double alternate)
        {
            Count++;
            if (hit) CurrentHits++;
            if (fallback) Fallbacks++;
            Hit += hit ? current : alternate;
            Stand += hit ? alternate : current;
            Current += current;
        }
    }

    struct PairedDifference
    {
        int samples, clusters;
        double total, sumSquared, sumTimesCount, sumCountSquared;

        internal double Mean => samples == 0 ? double.NaN : total / samples;
        internal double Error
        {
            get
            {
                if (clusters < 2) return double.PositiveInfinity;
                double mean = Mean;
                double residual = sumSquared - 2 * mean * sumTimesCount + mean * mean * sumCountSquared;
                return Math.Sqrt(Math.Max(0, residual) * clusters / (clusters - 1)) / samples;
            }
        }

        internal void Add(double difference, int count = 1)
        {
            samples += count;
            clusters++;
            total += difference;
            sumSquared += difference * difference;
            sumTimesCount += difference * count;
            sumCountSquared += (double)count * count;
        }
    }

    internal sealed class Estimate
    {
        internal int Pairs, Rounds, CurrentHits, Fallbacks;
        internal double Hit, Stand, Current;
        PairedDifference contrast, hitGain, standGain;

        internal double Difference => contrast.Mean;
        internal double Error => contrast.Error;
        internal double Gain(bool hit) => hit ? hitGain.Mean : standGain.Mean;
        internal double GainError(bool hit) => hit ? hitGain.Error : standGain.Error;

        internal void AddRound(RoundSample sample)
        {
            Pairs += sample.Count;
            Rounds++;
            CurrentHits += sample.CurrentHits;
            Fallbacks += sample.Fallbacks;
            Hit += sample.Hit;
            Stand += sample.Stand;
            Current += sample.Current;
            // Decisions in the same round share a deck.
            contrast.Add(sample.Hit - sample.Stand, sample.Count);
            hitGain.Add(sample.Hit - sample.Current, sample.Count);
            standGain.Add(sample.Stand - sample.Current, sample.Count);
        }

        internal char Choose(int minimumRounds, double near)
        {
            if (Rounds < minimumRounds) return '\0';
            double margin = Confidence * Error;
            double delta = Difference;
            char preferred = delta > 0 ? 'H' : 'S';
            if (Math.Abs(delta) + margin <= near) return char.ToLowerInvariant(preferred);
            return Math.Abs(delta) > margin ? preferred : '\0';
        }
    }

    struct Metrics
    {
        internal int Rounds, Hands, Busts, Hits, DivertWindows, RoundsWithDivert;
        internal long Net, InitialWagers;

        internal void Record(BlackjackGame game, int hits, int divertWindows)
        {
            Rounds++;
            Hits += hits;
            DivertWindows += divertWindows;
            if (divertWindows != 0) RoundsWithDivert++;
            Net -= game.HouseNetChips;
            foreach (BlackjackSeat seat in game.Seats)
            {
                InitialWagers += seat.Wager;
                foreach (BlackjackHand hand in seat.Hands)
                {
                    Hands++;
                    if (hand.Value.IsBust) Busts++;
                }
            }
        }

        internal void Print(string name)
        {
            Console.WriteLine("{0} rounds={1} netChipsPerRound={2:F4} bustPct={3:F3} " +
                "guestHitsPerRound={4:F4} divertWindows={5} roundsWithDivert={6}",
                name, Rounds, Net / (double)Rounds, 100d * Busts / Hands, Hits / (double)Rounds,
                DivertWindows, RoundsWithDivert);
        }

        internal void Write(TextWriter writer, string name) =>
            writer.WriteLine("{0} rounds={1} guestNetPer100={2:F5} bustPct={3:F3} guestHitsPerRound={4:F4} " +
                "divertWindows={5} roundsWithDivert={6}", name, Rounds, 100d * Net / InitialWagers,
                100d * Busts / Hands, Hits / (double)Rounds, DivertWindows, RoundsWithDivert);
    }

    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args[0] == "targeted")
        {
            RunTargeted(args);
            return;
        }
        string path = args[0];
        int seed = int.Parse(args[1]);
        int trainingRounds = int.Parse(args[2]);
        int iterations = int.Parse(args[3]);
        int validationRounds = int.Parse(args[4]);
        int sensitivityRounds = int.Parse(args[5]);
        int minimumRounds = int.Parse(args[6]);
        double near = double.Parse(args[7]);
        Console.WriteLine("seed={0} iterations={1} trainingRoundsPerIteration={2} validationRounds={3} " +
            "sensitivityRounds={4} minimumRoundsPerCell={5} near={6} seats=3 initialBet={7}",
            seed, iterations, trainingRounds, validationRounds, sensitivityRounds, minimumRounds, near, Wager);

        Estimate[] estimates = null;
        var strategy = new BlackjackHitStrategy();
        int start = 0;
        for (int iteration = 1; iteration <= iterations; iteration++)
        {
            estimates = Evaluate(seed, start, trainingRounds, strategy, Dealer.Stand17);
            start += trainingRounds;
            var updated = new BlackjackHitStrategy();
            int supported = 0, changed = 0;
            for (int key = 0; key < estimates.Length; key++)
            {
                char choice = estimates[key].Choose(minimumRounds, near);
                updated.Set(key, choice);
                if (choice != '\0') supported++;
                if (choice != strategy.Choice(key)) changed++;
            }
            strategy = updated;
            Console.WriteLine("iteration={0} supportedCells={1} changedCells={2}", iteration, supported, changed);
        }

        ValidatePairs(seed, start, validationRounds, strategy);
        start += validationRounds;
        ReportSensitivity(seed, start, sensitivityRounds, strategy, minimumRounds, near);
        Console.WriteLine("hand,total,upcard,pairs,rounds,hitEV,standEV,hitMinusStand,pairedSE,choice");
        for (int key = 0; key < estimates.Length; key++)
        {
            Estimate row = estimates[key];
            if (row.Pairs == 0) continue;
            Console.WriteLine("{0},{1},{2},{3:F5},{4:F5},{5:F5},{6:F5},{7}", BlackjackHitStrategy.Describe(key),
                row.Pairs, row.Rounds, row.Hit / row.Pairs, row.Stand / row.Pairs, row.Difference, row.Error,
                strategy.Choice(key) == '\0' ? "-" : strategy.Choice(key).ToString());
        }

        string serialized = strategy.Serialize();
        Require(BlackjackHitStrategy.Parse(serialized)?.Serialize() == serialized, "The generated strategy must round trip.");
        File.WriteAllText(path, serialized, new UTF8Encoding(false));
        Console.WriteLine("Saved " + path);
    }

    static int RoundSeed(int seed, int index) => unchecked(seed + 104729 * index);

    static Estimate[] Evaluate(int seed, int start, int count, BlackjackHitStrategy strategy, Dealer dealer,
        bool usePersonalities = false, bool[] targets = null)
    {
        int states = BlackjackHitStrategy.StateCount;
        var estimates = new Estimate[states];
        for (int key = 0; key < states; key++) estimates[key] = new Estimate();
        var decisions = new List<Decision>();
        var keys = new List<int>();
        var samples = new RoundSample[states];
        for (int index = 0; index < count; index++)
        {
            int roundSeed = RoundSeed(seed, start + index);
            decisions.Clear();
            BlackjackGame baseline = PlayRound(roundSeed, strategy, dealer, usePersonalities, decisions,
                -1, default, out _, out _);
            for (int ordinal = 0; ordinal < decisions.Count; ordinal++)
            {
                Decision decision = decisions[ordinal];
                int key = decision.Key;
                if (targets != null && !targets[key]) continue;
                // The baseline is one branch. Recreate its prefix to play the opposite action.
                BlackjackGame alternate = PlayRound(roundSeed, strategy, dealer, usePersonalities, null,
                    ordinal, decision, out _, out _);
                double baselinePayoff = Payoff(baseline, decision.Seat);
                double alternatePayoff = Payoff(alternate, decision.Seat);
                if (samples[key].Count == 0) keys.Add(key);
                samples[key].Add(decision.Hit, decision.Fallback, baselinePayoff, alternatePayoff);
            }
            foreach (int key in keys)
            {
                estimates[key].AddRound(samples[key]);
                samples[key] = default;
            }
            keys.Clear();
        }
        return estimates;
    }

    static double Payoff(BlackjackGame game, int seat) =>
        game.SeatSettlements[seat].ChipDelta / (double)game.Seats[seat].Wager;

    static BlackjackGame PlayRound(int seed, BlackjackHitStrategy strategy, Dealer dealer, bool usePersonalities,
        List<Decision> record, int forceAt, Decision original, out int hits, out int divertWindows)
    {
        var game = new BlackjackGame(seed);
        int rotation = (int)((uint)seed % BlackjackGame.SeatCount);
        for (int seat = 0; seat < BlackjackGame.SeatCount; seat++)
        {
            // Some guests have chips for their initial bet only.
            int chips = seat == rotation && (seed & 7) == 0 ? Wager : 4 * Wager;
            Require(game.TryPlaceBet(seat, Personalities[seat] + seat, Wager, chips), "The seeded wager is legal.");
        }
        Require(game.TryLockBets(), "The seeded wagers can be locked.");

        int ordinal = 0;
        bool forced = false;
        hits = divertWindows = 0;
        while (game.Phase != BlackjackPhase.Settled)
        {
            if (game.CanDealNext)
            {
                if (game.PendingDeal == BlackjackDealRequest.GuestHit)
                {
                    hits++;
                    if (game.GetSkillBlock(BlackjackSkill.DivertHit, false) == BlackjackSkillBlock.None)
                        divertWindows++;
                }
                Require(game.TryDealNext(), "The scheduled card is dealt.");
                continue;
            }

            if (game.Phase == BlackjackPhase.GuestTurns)
            {
                int seat = game.ActiveGuest.Seat;
                string personality = usePersonalities ? Personalities[(rotation + seat) % Personalities.Length] : "";
                if (BlackjackGuestPolicy.ApplyWagerAction(game, personality) != BlackjackDealRequest.None) continue;
                var hand = game.ActiveHand.Value;
                var upcard = game.VisibleDealerCards[0];
                bool hit = BlackjackGuestPolicy.ShouldHit(hand, upcard, personality, strategy);
                int key = BlackjackHitStrategy.Key(hand, upcard);
                record?.Add(new Decision(key, seat, hit, strategy == null || strategy.Choice(key) == '\0'));
                if (ordinal++ == forceAt)
                {
                    Require(key == original.Key && seat == original.Seat && hit == original.Hit,
                        "The counterfactual must replay the same decision before taking its alternate action.");
                    hit = !hit;
                    forced = true;
                }
                Require(hit ? game.TryRequestGuestHit(seat) : game.TryStand(seat), "The guest action is legal.");
                continue;
            }

            if (game.Phase == BlackjackPhase.DealerTurn)
            {
                var hand = new BlackjackHandValue(game.VisibleDealerCards);
                bool hit = hand.Total < (dealer == Dealer.Stand16 ? 16 : 17) ||
                    (dealer == Dealer.HitSoft17 && hand.Total == 17 && hand.IsSoft);
                Require(hit ? game.TryRequestDealerHit() : game.TryStandDealer(), "The scripted dealer action is legal.");
                continue;
            }

            Require(game.TrySettle(), "The round settles normally.");
        }
        Require(forceAt < 0 || forced, "The replay must reach the requested decision.");
        return game;
    }

    sealed class Validation
    {
        internal Metrics Before, After;
        internal PairedDifference Net, DivertWindows;
    }

    static Validation ComparePolicies(int seed, int start, int count, BlackjackHitStrategy baseline,
        BlackjackHitStrategy strategy)
    {
        var validation = new Validation();
        for (int index = 0; index < count; index++)
        {
            int roundSeed = RoundSeed(seed, start + index);
            BlackjackGame oldRound = PlayRound(roundSeed, baseline, Dealer.Stand17, true, null, -1,
                default, out int oldHits, out int oldWindows);
            BlackjackGame newRound = PlayRound(roundSeed, strategy, Dealer.Stand17, true, null, -1,
                default, out int newHits, out int newWindows);
            Require(oldRound.HasValidCardInventory() && newRound.HasValidCardInventory(), "Validation preserves the deck.");
            validation.Before.Record(oldRound, oldHits, oldWindows);
            validation.After.Record(newRound, newHits, newWindows);
            validation.Net.Add((double)oldRound.HouseNetChips - newRound.HouseNetChips);
            validation.DivertWindows.Add(newWindows - oldWindows);
        }
        return validation;
    }

    static void ValidatePairs(int seed, int start, int count, BlackjackHitStrategy strategy)
    {
        Validation validation = ComparePolicies(seed, start, count, null, strategy);
        validation.Before.Print("validation old");
        validation.After.Print("validation new");
        Console.WriteLine("validation paired guestNetDelta={0:F4} pairedSE={1:F4}", validation.Net.Mean, validation.Net.Error);
    }

    static void ReportSensitivity(int seed, int start, int count, BlackjackHitStrategy strategy, int minimum, double near)
    {
        Estimate[] baseline = Evaluate(seed, start, count, strategy, Dealer.Stand17);
        foreach (Dealer dealer in new[] { Dealer.HitSoft17, Dealer.Stand16 })
        {
            Estimate[] variant = Evaluate(seed, start, count, strategy, dealer);
            int reversals = 0, tentative = 0;
            for (int key = 0; key < baseline.Length; key++)
            {
                Estimate left = baseline[key], right = variant[key];
                if (left.Rounds < minimum || right.Rounds < minimum || left.Difference * right.Difference >= 0) continue;
                bool reliable = ReliableDirection(left, minimum, near) && ReliableDirection(right, minimum, near);
                if (reliable) reversals++;
                else tentative++;
                Console.WriteLine("sensitivity {0} {1} {2} stand17={3:F4} +/- {4:F4} alternative={5:F4} +/- {6:F4}",
                    dealer, BlackjackHitStrategy.Describe(key), reliable ? "reversal" : "tentative",
                    left.Difference, Confidence * left.Error, right.Difference, Confidence * right.Error);
            }
            Console.WriteLine("sensitivity {0} rounds={1} reversals={2} tentative={3}", dealer, count, reversals, tentative);
        }
    }

    static bool ReliableDirection(Estimate row, int minimum, double near)
    {
        char choice = row.Choose(minimum, near);
        return choice == 'H' || choice == 'S';
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
