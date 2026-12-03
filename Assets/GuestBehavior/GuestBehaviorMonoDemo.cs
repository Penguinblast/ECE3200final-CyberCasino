#if GUEST_BEHAVIOR_MONO_DEMO
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using CyberCasino.GuestBehavior;

internal static class GuestBehaviorMonoDemo
{
    private static readonly BetOption Red = new BetOption("red", BetRisk.Standard);
    private static readonly BetOption Zero = new BetOption("zero", BetRisk.High);
    private static readonly BetOption Black = new BetOption("black", BetRisk.Standard);
    private static readonly BetOption[] Options = { Red, Zero, Black };
    private static GuestCatalog catalog;

    public static void Main(string[] args)
    {
        string path = args[0];
        var data = new JavaScriptSerializer().Deserialize<GuestCatalogData>(File.ReadAllText(path));
        catalog = new GuestCatalog(data);
        Run("All identities, seeded draws and reentry", () => CheckCatalog(data));
        Run("Fixed relationships with the other guest absent", () => CheckRelationships(data));
        Run("Cautious contractor and greedy threshold", CheckContractor);
        Run("Superstitious night-market vendor and stake caps", CheckSuperstition);
        Run("Bold racer and strict public majority", CheckRacer);
        Run("Willingness, wins and bankroll limits", CheckSettlements);
        Run("Observed risk, half points and inspection", CheckObservations);
        Run("Atomic settlement and event IDs", CheckEventIds);
        Run("Roulette public betting, payouts, inspection and guests leaving", CheckRoulette);
    }

    private static GuestTableSession Open(int seatCount = 29, int seed = 1)
    {
        return new GuestTableSession("table-1", catalog, seatCount, Options, seed);
    }

    private static GuestState Guest(GuestTableSession table, int identityId)
    {
        return table.GetSnapshot().Guests.Single(guest => guest.IdentityId == identityId);
    }

    private static BetDecision Bet(GuestTableSession table, int identityId, int minimum = 10,
        IReadOnlyList<BetOption> options = null, IReadOnlyList<PublicBet> publicBets = null)
    {
        return table.GetBetDecision(Guest(table, identityId).Id, new BetContext(minimum, options ?? Options, publicBets));
    }

    private static IReadOnlyList<GuestReaction> Settle(GuestTableSession table, string roundId, int identityId,
        GuestRoundOutcome outcome, int delta = 0)
    {
        return table.SettleRound(roundId, new[] { new RoundSettlement(Guest(table, identityId).Id, outcome, delta) });
    }

    private static void CheckCatalog(GuestCatalogData data)
    {
        var expected = Enumerable.Range(1, 30).Where(id => id != 23);
        Require(data.identities.Select(entry => entry.id).SequenceEqual(expected) && data.names.Length == 36 &&
            data.relationships.Length == 4 && data.identities.Sum(entry => entry.introductions.Length) == 87,
            "Catalog content counts and identity IDs");
        var seats = Open().GetSnapshot().Guests;
        Require(seats.Select(g => g.IdentityId).OrderBy(id => id).SequenceEqual(expected) &&
            seats.Select(g => g.Name).Distinct().Count() == 29 &&
            seats.Select(g => g.Id).Distinct().Count() == 29 &&
            seats.Select(g => g.Seat).SequenceEqual(Enumerable.Range(1, 29)), "Sampling without replacement");

        var seenIntroductions = new HashSet<string>();
        for (int seed = 0; seed < 25; seed++)
        {
            foreach (GuestState guest in Open(seed: seed).GetSnapshot().Guests)
            {
                var entry = data.identities.Single(e => e.id == guest.IdentityId);
                string introduction = guest.Introduction.Split('\n')[0];
                seenIntroductions.Add(introduction);
                Require(entry.introductions.Contains(introduction) &&
                    guest.Identity == entry.name && guest.Personality == string.Join("、", entry.traits) &&
                    guest.Chips == entry.startingChips && guest.StartingChips == entry.startingChips &&
                    guest.BettingWillingness == (entry.traits.Contains("好赌") ? 85 : 80) &&
                    guest.Alertness == 0 && guest.Wins == 0 && guest.ConsecutiveLosses == 0 && !guest.HasLeft,
                    "Initial state must match the sampled catalog identity");
                Require(entry.traits.Contains("迷信")
                    ? guest.LuckySeat >= 1 && guest.LuckySeat <= 29 && Options.Any(o => o.Id == guest.LuckyOptionId)
                    : !guest.LuckySeat.HasValue && guest.LuckyOptionId == null, "Lucky values are set only for superstition");
            }
        }
        Require(seenIntroductions.Count == 87, "Every introduction is reachable");

        var first = Open(2, 11);
        var firstSnapshot = first.GetSnapshot();
        var replay = Open(2, 11).GetSnapshot();
        for (int i = 0; i < replay.Guests.Count; i++)
        {
            var a = firstSnapshot.Guests[i];
            var b = replay.Guests[i];
            Require(a.Id != b.Id && a.IdentityId == b.IdentityId && a.Name == b.Name &&
                a.Introduction == b.Introduction && a.LuckySeat == b.LuckySeat && a.LuckyOptionId == b.LuckyOptionId,
                "Same seed reproduces content, separate entry IDs");
        }
        Require(firstSnapshot.SessionId != replay.SessionId && firstSnapshot.TableId == replay.TableId,
            "Table ID and session ID have separate lifetimes");

        var aGuest = firstSnapshot.Guests[0];
        var request = first.ObserveAction("shared-action", new[] { aGuest.Id }, 120).NewInspection;
        first.ResolveInspection(request.Id, true);
        var second = Open(2, 12);
        var newRoster = second.GetSnapshot();
        Require(!newRoster.Guests.Select(g => g.IdentityId).SequenceEqual(firstSnapshot.Guests.Select(g => g.IdentityId)) &&
            !newRoster.Guests.Select(g => g.Name).SequenceEqual(firstSnapshot.Guests.Select(g => g.Name)) &&
            newRoster.Failure == null, "A new entry rerolls the roster and resets table failure");
        var next = second.ObserveAction("shared-action", new[] { newRoster.Guests[0].Id }, 120).NewInspection;
        Require(next != null && second.ResolveInspection(request.Id, true).Status == InspectionStatus.Ignored,
            "Action IDs can be reused and old inspections cannot resolve new ones");
        Expect<ArgumentOutOfRangeException>(() => Open(30));
    }

    private static void CheckRelationships(GuestCatalogData data)
    {
        var found = new HashSet<string>();
        var members = data.relationships.SelectMany(group => group.members).ToDictionary(member => member.name);
        for (int seed = 0; seed < 350 && found.Count < members.Count; seed++)
        {
            var guests = Open(2, seed).GetSnapshot().Guests;
            foreach (var group in data.relationships)
            {
                foreach (var member in group.members)
                {
                    GuestState guest = guests.SingleOrDefault(g => g.Name == member.name);
                    if (guest == null || guests.Count(g => group.members.Any(m => m.name == g.Name)) != 1)
                        continue;
                    Require(guest.Introduction.Split('\n')[1] == member.introductionSuffix, "Exact relationship line");
                    found.Add(guest.Name);
                }
            }
            Require(guests.Where(g => !members.ContainsKey(g.Name)).All(g => !g.Introduction.Contains("\n")),
                "Unrelated names get only the original text");
        }
        Require(found.Count == 8, "Every relationship member can appear without the other");
    }

    private static void CheckContractor()
    {
        var table = Open();
        Require(Bet(table, 16).Amount == 100, "Contractor base stake");
        Settle(table, "win-1", 16, GuestRoundOutcome.Win, 199);
        Require(Bet(table, 16).Amount == 100, "Just below greedy threshold");
        Settle(table, "win-2", 16, GuestRoundOutcome.Win, 1);
        Require(Bet(table, 16).Amount == 125, "Greedy threshold is inclusive");
        Settle(table, "loss-1", 16, GuestRoundOutcome.Loss, -1);
        Require(Bet(table, 16).Amount == 75, "Profit below the line removes greedy multiplier");
        Settle(table, "win-3", 16, GuestRoundOutcome.Win, 1);
        Require(Guest(table, 16).ConsecutiveLosses == 0 && Bet(table, 16).Amount == 93, "Win clears streak and restores multiplier");
        Settle(table, "loss-2", 16, GuestRoundOutcome.Loss, -10);
        Settle(table, "push", 16, GuestRoundOutcome.Push);
        Settle(table, "skip", 16, GuestRoundOutcome.DidNotPlay);
        table.SettleRound("omitted", Array.Empty<RoundSettlement>());
        Require(Guest(table, 16).ConsecutiveLosses == 1 && !Guest(table, 16).HasLeft, "Push, skip and omitted preserve streak");
        var reactions = Settle(table, "loss-3", 16, GuestRoundOutcome.Loss, -10);
        Require(reactions.Single().Type == GuestReactionType.LeftTable && Guest(table, 16).HasLeft &&
            !Bet(table, 16).ShouldBet && Settle(table, "loss-3", 16, GuestRoundOutcome.Loss, -10).Count == 0,
            "Second consecutive loss exits exactly once");
        var observer = table.ObserveAction("left", new[] { Guest(table, 16).Id }, 100);
        Require(observer.Reactions.Count == 0, "Departed guests cannot observe");

        Settle(table, "executive-profit", 1, GuestRoundOutcome.Win, 200);
        Require(Bet(table, 1).Amount == 187, "Bold and greedy multiply the same base stake");
    }

    private static void CheckSuperstition()
    {
        var luckyTable = Enumerable.Range(0, 300).Select(seed => Open(4, seed)).First(table =>
            table.GetSnapshot().Guests.Any(g => g.IdentityId == 5 && g.Seat == g.LuckySeat));
        GuestState vendor = Guest(luckyTable, 5);
        var luckyOption = Options.Single(o => o.Id == vendor.LuckyOptionId);
        Require(Bet(luckyTable, 5, options: new[] { luckyOption }).Amount == 20, "Miser cap follows lucky multiplier");
        Require(Bet(luckyTable, 5, 30, new[] { luckyOption }).Amount == 30, "Minimum overrides five-percent cap");
        Settle(luckyTable, "loss", 5, GuestRoundOutcome.Loss, -57);
        Require(Bet(luckyTable, 5, options: new[] { luckyOption }).Amount == 17, "Cap uses the current bankroll and rounds down");
        Require(!Bet(luckyTable, 5, 344).ShouldBet, "Below minimum skips betting");

        var sameSeat = Enumerable.Range(0, 300).Select(seed => Open(seed: seed))
            .First(table => Guest(table, 30).Seat == Guest(table, 30).LuckySeat);
        GuestState fortuneTeller = Guest(sameSeat, 30);
        var match = Options.Single(o => o.Id == fortuneTeller.LuckyOptionId);
        var mismatch = Options.First(o => o.Id != match.Id);
        Require(Bet(sameSeat, 30, options: new[] { match }).Amount == 50 &&
            Bet(sameSeat, 30, options: new[] { mismatch }).Amount == 50,
            "Two lucky matches count once, and the seat alone is enough");

        var otherSeat = Open();
        if (Guest(otherSeat, 30).Seat == Guest(otherSeat, 30).LuckySeat)
            otherSeat = Open(seed: 2);
        GuestState other = Guest(otherSeat, 30);
        Require(other.Seat != other.LuckySeat, "Fixture has different seats");
        match = Options.Single(o => o.Id == other.LuckyOptionId);
        mismatch = Options.First(o => o.Id != match.Id);
        var first = Bet(otherSeat, 30, options: new[] { match });
        Require(first.Amount == 50 && Bet(otherSeat, 30, options: new[] { mismatch }).Amount == 36 &&
            Bet(otherSeat, 30, options: new[] { match }).Amount == first.Amount &&
            Guest(otherSeat, 30).Chips == 400 && Guest(otherSeat, 30).LuckyOptionId == other.LuckyOptionId,
            "Option-only match, neither match, and previews leave state unchanged");
    }

    private static void CheckRacer()
    {
        var table = Open();
        GuestState racer = Guest(table, 24);
        var others = table.GetSnapshot().Guests.Where(g => g.Id != racer.Id).Take(4).ToArray();
        Require(Bet(table, 24).OptionId == Zero.Id && Bet(table, 24).Amount == 105, "Bold fallback and amount");
        var red = new PublicBet(others[0].Id, Red.Id);
        var black = new PublicBet(others[1].Id, Black.Id);
        Require(Bet(table, 24, publicBets: new[] { red, black }).OptionId == Zero.Id, "A tie falls back to bold");
        Require(Bet(table, 24, publicBets: new[] { red, black, new PublicBet(others[2].Id, Zero.Id) })
            .OptionId == Zero.Id, "No majority falls back to bold");
        var decision = Bet(table, 24, publicBets: new[]
        {
            red, black, new PublicBet(others[2].Id, Red.Id), new PublicBet(others[3].Id, "unavailable"),
            new PublicBet(racer.Id, Zero.Id)
        });
        Require(decision.OptionId == Red.Id && decision.Amount == 105, "Only other legal votes count; majority preserves bold stake");
        var ordinary = table.GetBetDecisions(10).Single(d => d.Guest.Id == racer.Id);
        Require(Bet(table, 24, options: new[] { Red }).Amount == 105 &&
            ordinary.OptionId == "default" && ordinary.Amount == 105, "Bold stake works with one option and ordinary calls");

        Require(Bet(table, 3).OptionId == Red.Id &&
            Bet(table, 3, publicBets: new[] { new PublicBet(others[3].Id, Zero.Id) }).OptionId == Zero.Id,
            "Follower without bold has a standard fallback and follows visible bets");
    }

    private static void CheckSettlements()
    {
        var table = Open();
        Settle(table, "gambler-loss", 3, GuestRoundOutcome.Loss, -1);
        Settle(table, "ordinary-loss", 9, GuestRoundOutcome.Loss, -1);
        Require(Guest(table, 3).BettingWillingness == 77 && Guest(table, 9).BettingWillingness == 60 &&
            Bet(table, 3).Amount == 36 && Bet(table, 9).Amount == 30, "Loss costs 8 or 20 and scales the stake");
        for (int i = 0; i < 12; i++)
        {
            Settle(table, "gambler-" + i, 3, GuestRoundOutcome.Loss, -1);
            Settle(table, "ordinary-" + i, 9, GuestRoundOutcome.Loss, -1);
        }
        Require(Guest(table, 3).BettingWillingness == 25 && Guest(table, 9).BettingWillingness == 20,
            "Both willingness floors");

        Settle(table, "content-loss", 10, GuestRoundOutcome.Loss, -30);
        for (int i = 0; i < 3; i++)
            Require(Settle(table, "content-" + i, 10, GuestRoundOutcome.Win, 10).Count == 0, "Three wins at break-even stay");
        Require(Guest(table, 10).Wins == 3 && Guest(table, 10).NetProfit == 0 &&
            Settle(table, "content-positive", 10, GuestRoundOutcome.Win, 1).Single().Guest.HasLeft,
            "Content leaves immediately once both conditions hold");
        Settle(table, "other-win-1", 21, GuestRoundOutcome.Win, 10);
        Settle(table, "other-win-2", 21, GuestRoundOutcome.Win, 10);
        Require(!Guest(table, 21).HasLeft &&
            Settle(table, "other-win-3", 21, GuestRoundOutcome.Win, 10).Single().Guest.HasLeft,
            "Profit alone does not send a content guest away before the third win");

        var normal = Guest(table, 9);
        Settle(table, "almost-empty", 9, GuestRoundOutcome.Loss, 5 - normal.Chips);
        Require(!Bet(table, 9).ShouldBet && Bet(table, 9, 5).Amount == 5 &&
            Bet(table, 9, 1).Amount == 5 && !Guest(table, 9).HasLeft, "Balance binds; below minimum does not imply leaving");
        Settle(table, "empty", 9, GuestRoundOutcome.Loss, -5);
        Expect<ArgumentOutOfRangeException>(() => Settle(table, "underflow", 9, GuestRoundOutcome.Loss, -1));
        Settle(table, "full", 9, GuestRoundOutcome.Win, int.MaxValue);
        Expect<ArgumentOutOfRangeException>(() => Settle(table, "overflow", 9, GuestRoundOutcome.Win, 1));
        Require(Guest(table, 9).Chips == int.MaxValue, "Balances fit in a nonnegative int");
    }

    private static void CheckObservations()
    {
        var table = Open();
        string normal = Guest(table, 16).Id;
        string suspicious = Guest(table, 2).Id;
        string trusting = Guest(table, 9).Id;
        var risk = table.ObserveAction("action-1", new[] { normal, suspicious, suspicious, trusting }, 40);
        Require(risk.NewInspection.InitiatorGuestId == suspicious && risk.Reactions.Count == 4 &&
            Guest(table, 16).Alertness == 40 && Guest(table, 2).Alertness == 60 && Guest(table, 9).Alertness == 20 &&
            Guest(table, 7).Alertness == 0, "Only observers react; same base risk yields 40, 60 and 20");
        Require(table.ObserveAction("action-1", new[] { trusting }, 50).Reactions.Count == 0, "Action replay ignored");
        var half = table.ObserveAction("action-2", new[] { trusting }, 1);
        Require(half.NewInspection == null && Guest(table, 9).Alertness == 20.5m, "Half-point retained during inspection");
        var cleared = table.ResolveInspection(risk.NewInspection.Id, false);
        Require(cleared.Status == InspectionStatus.Cleared && Guest(table, 2).Alertness == 35 &&
            Guest(table, 16).Alertness == 40 && Guest(table, 9).Alertness == 20.5m &&
            table.ResolveInspection(risk.NewInspection.Id, true).Status == InspectionStatus.Ignored, "Clearing affects only initiator");
        var threshold = table.ObserveAction("action-3", new[] { trusting }, 79).NewInspection;
        Require(threshold.InitiatorGuestId == trusting && Guest(table, 9).Alertness == 60, "Half-points accumulate to threshold");
        table.ObserveAction("action-4", new[] { suspicious }, int.MaxValue);
        Require(Guest(table, 2).Alertness == 100, "Alertness ceiling even with large increments");
        Require(table.ResolveInspection(threshold.Id, true).Failure != null &&
            table.GetBetDecisions(10).All(bet => !bet.ShouldBet) &&
            table.ObserveAction("after-failure", new[] { normal }, 100).Reactions.Count == 0 &&
            Settle(table, "after-failure", 16, GuestRoundOutcome.Win, 25).Count == 0 &&
            Guest(table, 16).Chips == 1000, "Confirmed failure is terminal");

        var simultaneous = Open();
        var eligible = simultaneous.GetSnapshot().Guests.Where(g => g.IdentityId == 2 || g.IdentityId == 7).ToArray();
        var request = simultaneous.ObserveAction("same", eligible.Reverse().Select(g => g.Id).ToArray(), 40);
        Require(request.NewInspection.InitiatorGuestId == eligible[0].Id && request.Reactions.Count == 3,
            "Inspection selects first eligible seat regardless of observer order");
        simultaneous.ResolveInspection(request.NewInspection.Id, false);
        Require(simultaneous.ObserveAction("zero", new[] { eligible[1].Id }, 0).NewInspection == null &&
            simultaneous.ObserveAction("later", new[] { eligible[1].Id }, 1).NewInspection.InitiatorGuestId == eligible[1].Id,
            "Another eligible observer can request a new inspection after a distinct positive action");
    }

    private static void CheckEventIds()
    {
        var table = Open();
        string guest = Guest(table, 5).Id;
        var win = new RoundSettlement(guest, GuestRoundOutcome.Win, 20);
        Expect<ArgumentException>(() => table.SettleRound("retry", new[] { win, win }));
        Expect<ArgumentException>(() => table.SettleRound("retry", new[] { win, new RoundSettlement("unknown", GuestRoundOutcome.Win, 5) }));
        Expect<ArgumentException>(() => Settle(table, "retry", 5, GuestRoundOutcome.Push, 1));
        Require(Guest(table, 5).Chips == 400 && Guest(table, 5).Wins == 0, "An invalid batch leaves all state intact");
        table.SettleRound("retry", new[] { win });
        table.SettleRound("retry", new[] { win });
        Require(Guest(table, 5).Chips == 420 && Guest(table, 5).Wins == 1, "Valid retry commits just once");
        Expect<ArgumentException>(() => table.ObserveAction("retry", new[] { guest, "unknown" }, 5));
        Require(Guest(table, 5).Alertness == 0, "Invalid observers do not partly update risk");
        table.ObserveAction("retry", new[] { guest, guest }, 5);
        table.ObserveAction("retry", new[] { guest }, 20);
        Require(Guest(table, 5).Alertness == 5, "Action and round IDs are independently deduplicated");
    }

    private static void CheckRoulette()
    {
        var colors = Enumerable.Range(0, RouletteGame.PocketCount).Select(RouletteGame.PocketColor).ToArray();
        Require(colors.Length == 33 && colors.Count(c => c == RouletteGame.Red) == 12 &&
            colors.Count(c => c == RouletteGame.Black) == 12 && colors.Count(c => c == RouletteGame.Gray) == 8 &&
            colors.Count(c => c == RouletteGame.Zero) == 1, "Wheel has 33 correctly distributed pockets");
        Require(RouletteGame.NetPayout(RouletteGame.Red, 12, Array.IndexOf(colors, RouletteGame.Red), 100) == 20 &&
            RouletteGame.NetPayout(RouletteGame.Gray, 12, Array.IndexOf(colors, RouletteGame.Gray), 100) == 36 &&
            RouletteGame.NetPayout(RouletteGame.Zero, 12, 0, 100) == 372 &&
            RouletteGame.NetPayout("number-17", 12, 17, 100) == 372, "Color and straight-up odds pay as configured");

        var game = Enumerable.Range(0, 1000).Select(seed => new RouletteGame(catalog, seed)).First(
            entry => entry.Snapshot.Guests[1].IdentityId == 24 && !entry.Snapshot.Guests[0].Personality.Contains("\u80c6\u5927"));
        Require(game.CanConfirmBet && !game.BeginSpin() && !game.SettleSpin(17), "Wagers are required before the wheel can settle");
        game.ConfirmNextBet();
        var first = game.ConfirmedBets.Single();
        game.ConfirmNextBet();
        var locked = game.ConfirmedBets.ToArray();
        Require(game.BeginSpin() && locked[1].OptionId == first.OptionId && !game.CanConfirmBet && !game.BeginSpin(),
            "Second seat follows a public wager and spin locks the betting board");
        int number = colors[17] == first.OptionId ? 17 : 0;
        Require(!game.SettleSpin(33) && game.SettleSpin(number) && !game.SettleSpin(number) &&
            game.CompletedSpins == 1 && game.BetweenSpins &&
            game.LastSettlements.Select(result => result.ChipDelta).SequenceEqual(locked.Select(bet =>
                RouletteGame.NetPayout(bet.OptionId, bet.Amount, number, bet.Guest.Chips))), "Each locked stake is paid once");
        for (int spin = 2; spin <= 3; spin++)
        {
            Require(game.OpenBetting(), "Betting opens between spins");
            while (game.CanConfirmBet) game.ConfirmNextBet();
            Require(game.BeginSpin() && game.SettleSpin(0) && game.CompletedSpins == spin, "Each stage has its own spin and payout");
        }
        Require(game.SeriesComplete && !game.CanSpin && game.OpenBetting() && game.CompletedSpins == 0,
            "Three-spin series resets only when the next round opens");

        var inspection = new RouletteGame(catalog, 4);
        for (int i = 0; i < 3 && inspection.Snapshot.PendingInspection == null; i++)
            inspection.ObserveAction(false, false);
        Require(inspection.Snapshot.PendingInspection != null && !inspection.CanConfirmBet && !inspection.CanSpin, "Inspection pauses play");
        inspection.ConfirmNextBet();
        Require(inspection.ConfirmedBets.Count == 0, "Cannot confirm during inspection");
        inspection.ResolveInspection();
        Require(inspection.CanConfirmBet && inspection.Snapshot.Failure == null, "Lawful action clears the inspection");
        for (int i = 0; i < 3 && inspection.Snapshot.PendingInspection == null; i++)
            inspection.ObserveAction(true, true);
        Require(inspection.Snapshot.PendingInspection.InitiatorGuestId == inspection.Snapshot.Guests[0].Id,
            "Only the guest who saw the action can request inspection");
        inspection.ResolveInspection();
        Require(inspection.Snapshot.Failure != null && !inspection.CanConfirmBet, "Illegal action ends the table when confirmed");
    }

    private static void Run(string name, Action check)
    {
        check();
        Console.WriteLine("PASS " + name);
    }

    private static void Expect<T>(Action check) where T : Exception
    {
        try { check(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
#endif
