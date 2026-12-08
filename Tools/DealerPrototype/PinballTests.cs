using System;
using System.Linq;
using CyberCasino.GuestBehavior;

static class PinballTests
{
    static int checks;

    public static void Main()
    {
        BettingAndLaunch();
        SlotMappingAndPayouts();
        PreviewMatchesGuestSettlement();
        VoidBeforeSettlement();
        BalanceLimits();
        Console.WriteLine("PASS: " + checks + " pinball checks");
    }

    static void BettingAndLaunch()
    {
        var game = new PinballGame();
        Check(PinballGame.AnchorId == "table.pinball" && game.Phase == PinballPhase.Betting, "Start at the pinball betting phase");
        Check(!game.TryLockBets() && !game.TryLaunch() && !game.TrySettle(), "An empty round cannot lock, launch or settle");
        Check(game.GetProjectedHouseNet(PinballRegion.Left) == 0, "An empty table has no projected net");
        Check(!game.TryPlaceBet("guest", PinballRegion.Left, 101, 100), "Reject wagers above the guest's balance");
        Check(!game.TryPlaceBet("guest", PinballRegion.Left, 9, 100), "Reject wagers below the minimum");
        Check(!game.TryPlaceBet("guest", (PinballRegion)3, 10, 100), "Reject invalid regions");
        Check(!game.TryPlaceBet(" ", PinballRegion.Left, 10, 100), "Require a guest ID");
        Check(game.TryPlaceBet("a", PinballRegion.Left, 10, 10), "Accept an affordable minimum wager");
        Check(!game.TryPlaceBet("a", PinballRegion.Right, 10, 100), "Accept at most one wager per guest");
        Check(game.TryPlaceBet("b", PinballRegion.Center, 20, 100) && !game.TryPlaceBet("c", PinballRegion.Left, 10, 100),
            "The table accepts at most two guests");
        Check(!game.TryRecordLanding(1) && game.TryLockBets() && !game.TryLockBets() && game.Phase == PinballPhase.BetsLocked,
            "Lock wagers once before launch");
        Check(!game.TryPlaceBet("c", PinballRegion.Right, 10, 100) && !game.TryRecordLanding(1) && !game.TryVoid(),
            "A locked round waits for launch");
        Check(game.TryLaunch() && !game.TryLaunch() && !game.TrySettle(), "Launch once and wait for a landing");
        Check(!game.TryRecordLanding(0) && !game.TryRecordLanding(6) && !game.LandedSlot.HasValue &&
            game.Phase == PinballPhase.BallInPlay, "Ignore out-of-range slot events");
        Check(game.TryRecordLanding(5) && !game.TryRecordLanding(1) && game.LandedSlot == 5 && game.LandedRegion == PinballRegion.Right,
            "Keep the first valid landing");
        Check(game.Settlements.Count == 0 && game.HouseNetChips == 0, "Landing does not settle the round");
        Check(game.TrySettle() && game.Phase == PinballPhase.Settled && game.HouseNetChips == 30 &&
            game.Settlements.All(result => result.Outcome == GuestRoundOutcome.Loss), "The house keeps both wagers when the region has no bets");
        Check(!game.TrySettle() && !game.TryRecordLanding(1) && !game.TryVoid() && game.HouseNetChips == 30,
            "A settled round is final");
    }

    static void SlotMappingAndPayouts()
    {
        VerifyPayout(1, PinballRegion.Left, 18, 34);
        VerifyPayout(2, PinballRegion.Left, 18, 34);
        VerifyPayout(3, PinballRegion.Center, 23, 42);
        VerifyPayout(4, PinballRegion.Right, 18, 34);
        VerifyPayout(5, PinballRegion.Right, 18, 34);
    }

    static void VerifyPayout(int slot, PinballRegion region, int firstProfit, int secondProfit)
    {
        var game = new PinballGame();
        Check(game.TryPlaceBet("a", region, 11, 100) && game.TryPlaceBet("b", region, 20, 100), "Set up two bets for slot " + slot);
        Check(game.TryLockBets() && game.TryLaunch() && game.TryRecordLanding(slot) && game.LandedRegion == region && game.TrySettle(),
            "Map slot " + slot + " to " + region + " and settle");
        Check(game.Settlements.All(result => result.Outcome == GuestRoundOutcome.Win) &&
            game.Settlements.Select(result => result.ChipDelta).SequenceEqual(new[] { firstProfit, secondProfit }) &&
            game.HouseNetChips == -firstProfit - secondProfit, "Pay each winner their rounded net profit for slot " + slot);
    }

    static void PreviewMatchesGuestSettlement()
    {
        var catalog = new GuestCatalog(new GuestCatalogData
        {
            identities = new[] { 1, 2 }.Select(id => new GuestCatalogData.Identity
            {
                id = id,
                name = "Identity " + id,
                startingChips = 400,
                traits = new[] { "\u80c6\u5927", "\u8d2a\u5fc3" },
                introductions = new[] { "One", "Two", "Three" }
            }).ToArray(),
            names = new[] { "Alex", "Bo" },
            relationships = Array.Empty<GuestCatalogData.Relationship>()
        });
        var options = new[] { new BetOption("left", BetRisk.Standard), new BetOption("right", BetRisk.Standard) };
        var table = new GuestTableSession(PinballGame.AnchorId, catalog, PinballGame.SeatCount, options, seed: 1);
        var before = table.GetSnapshot().Guests;
        var game = new PinballGame();
        Check(game.TryPlaceBet(before[0].Id, PinballRegion.Left, 11, before[0].Chips) &&
            game.TryPlaceBet(before[1].Id, PinballRegion.Right, 19, before[1].Chips) && game.TryLockBets(), "Lock two guest wagers");
        Check(game.GetProjectedHouseNet(PinballRegion.Left) == 1 && game.GetProjectedHouseNet(PinballRegion.Center) == 30 &&
            game.GetProjectedHouseNet(PinballRegion.Right) == -21, "Preview all three possible house nets");
        Check(game.TryLaunch() && game.TryRecordLanding(4) && game.TrySettle() && game.HouseNetChips == -21,
            "The actual house net matches the winning region's preview");
        Check(table.GetSnapshot().Guests.Select(guest => guest.Chips).SequenceEqual(new[] { 400, 400 }),
            "Calculating a settlement does not change the guest balances");
        table.SettleRound("pinball-1", game.Settlements);
        var balances = new[] { 389, 432 };
        Check(table.GetSnapshot().Guests.Select(guest => guest.Chips).SequenceEqual(balances) &&
            before.Sum(guest => guest.Chips) - balances.Sum() == game.HouseNetChips, "The guest session applies the exact net deltas");
        table.SettleRound("pinball-1", game.Settlements);
        Check(!game.TrySettle() && table.GetSnapshot().Guests.Select(guest => guest.Chips).SequenceEqual(balances),
            "Repeating the settlement and round ID leaves balances intact");
    }

    static void VoidBeforeSettlement()
    {
        foreach (bool hasLanded in new[] { false, true })
        {
            var game = new PinballGame();
            Check(!game.TryVoid() && game.TryPlaceBet("a", PinballRegion.Center, 10, 100) &&
                game.TryLockBets() && game.TryLaunch(), "A single guest can launch");
            if (hasLanded) Check(game.TryRecordLanding(3), "Capture a landing before voiding it");
            Check(game.TryVoid() && !game.TryVoid() && game.Phase == PinballPhase.Voided, "Void an in-flight or landed ball once");
            Check(!game.TryRecordLanding(3) && !game.TrySettle() && !game.TryLaunch() && game.Settlements.Count == 0 &&
                game.HouseNetChips == 0 && !game.LandedSlot.HasValue && !game.LandedRegion.HasValue,
                "A void round has no payable result");
        }
    }

    static void BalanceLimits()
    {
        var game = new PinballGame();
        Check(!game.TryPlaceBet("a", PinballRegion.Center, 10, int.MaxValue - 20) &&
            game.TryPlaceBet("a", PinballRegion.Center, 10, int.MaxValue - 21), "Require room for the full winning profit");
        Check(game.TryLockBets() && game.TryLaunch() && game.TryRecordLanding(3) && game.TrySettle() &&
            game.Settlements[0].ChipDelta == 21, "A winning balance may reach int.MaxValue");

        var large = new PinballGame();
        const int wager = 650_000_000;
        Check(large.TryPlaceBet("a", PinballRegion.Center, wager, wager) && large.TryPlaceBet("b", PinballRegion.Center, wager, wager) &&
            large.GetProjectedHouseNet(PinballRegion.Center) == -2_730_000_000L && large.TryLockBets() && large.TryLaunch() &&
            large.TryRecordLanding(3) && large.TrySettle() && large.HouseNetChips == -2_730_000_000L,
            "Payout calculations and aggregated projections can exceed the int range");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
}
