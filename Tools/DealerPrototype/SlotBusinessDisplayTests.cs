using System;
using System.Reflection;
using Feedback = SlotCabinetLights.Feedback;
using Playback = SlotCabinetAnimation.Playback;

// Compile alongside Assembly-CSharp with this class as the console entry point.
// Practice sessions have no save path. Inject a common seed only in this test.
internal static class SlotBusinessDisplayTests
{
    const int Seed = 7391;

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
    }

    static CasinoSession Session()
    {
        var session = CasinoSession.CreatePractice();
        typeof(CasinoSession).GetField("<SlotMachine>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, new SlotMachineGame(Seed));
        return session;
    }

    static void TestPrinter()
    {
        var game = new SlotMachineGame(Seed);
        var printer = new SlotReceiptPrinter();
        printer.Sync(game);
        Check(printer.RowCount == 0 && printer.Offset == 0, "empty paper");
        int previous = -1, signs = 0, repeats = 0;
        for (int n = 0; n < 100; n++)
        {
            int oldest = game.RecentPayoutCount == 5 ? game.GetRecentPayout(4).PayoutMultiplier : -1;
            while (game.Tick(.1).Count == 0) { }
            Check(printer.Tick(game, .01f) && printer.Offset == -21, "one feed");
            var newest = game.GetRecentPayout(0);
            if (newest.PayoutMultiplier == previous) repeats++;
            previous = newest.PayoutMultiplier;
            signs |= 1 << (1 + Math.Sign(newest.HouseNetChips));
            if (oldest >= 0)
                Check(printer.RowCount == 6 && printer.Row(5).PayoutMultiplier == oldest, "outgoing");
            Check(!printer.Tick(game, .1f) && Math.Abs(printer.Offset + 10.5f) < .01f, "half feed");
            Check(!printer.Tick(game, .11f) && printer.Offset == 0 && printer.RowCount == game.RecentPayoutCount, "aligned");
            Check(printer.Highlighted(0) == (newest.HouseNetChips != 0), "net highlight");
            printer.Tick(game, .46f);
            Check(!printer.Highlighted(0), "ink restored");
        }
        Check(signs == 7 && repeats > 0, "profit, loss, zero and duplicate outcomes");
        for (int n = 0; n < 100; n++)
        {
            printer.Close();
            game.Tick(20);
            printer.Sync(game);
            Check(!printer.Tick(game, .01f) && printer.Offset == 0 && !printer.Highlighted(0), "silent reentry");
        }
        game.TrySetHouseEdge(SlotMachineGame.MaxHouseEdgePercent);
        game.Tick(120);
        Check(!printer.Tick(game, 120), "no traffic");
        Console.WriteLine($"PASS: 100 feeds, {repeats} consecutive equal payouts, 100 reentries, no traffic");
    }

    static void Main()
    {
        TestPrinter();
        var display = new SlotBusinessDisplay();
        var lights = new SlotCabinetLights();
        var animation = lights.Animation;
        int pulls = 0, finishes = 0;
        animation.LeverStarted += () => pulls++;
        animation.Finished += () => finishes++;
        int[] payouts = { 0, 1, 2, 5, 10 };
        for (int i = 0; i < 500; i++)
        {
            display.Update(lights, payouts[i % 5], true);
            Check(animation.Mode == Playback.BusinessDisplay && animation.IsPlaying, "auto start");
            lights.Tick(.91f, true);
            Check(lights.Result == (Feedback)(i % 5), "payout mapping");
            lights.Tick(.2f, true);
            Check(!animation.IsPlaying, "auto duration");
            lights.Reset();
        }
        Check(pulls == 0 && finishes == 500, "auto lever");
        display.Update(lights, 2, true);
        lights.Tick(.45f, true);
        Check(animation.TryPreview() && !animation.TryPreview(), "priority");
        for (int i = 0; i < 10000; i++) display.Update(lights, payouts[i % 5], true);
        Check(display.Pending == 10 && finishes == 500 && pulls == 1, "single pending jackpot");
        lights.Tick(1.79f, true);
        Check(animation.IsPlaying && animation.Mode == Playback.Preview, "preview duration");
        lights.Tick(1.3f, true);
        display.Update(lights, null, true);
        Check(!display.Pending.HasValue && animation.IsPlaying, "resume");
        lights.Tick(.91f, true);
        Check(lights.Result == Feedback.Jackpot, "pending consumed");
        display.Update(lights, 5, true);
        display.Update(lights, null, false);
        Check(!display.Pending.HasValue, "stopped");
        display.Clear();
        lights.Reset();
        display.Update(lights, null, true);
        Check(!lights.Active, "no replay");

        var off = Session();
        var on = Session();
        var reference = new SlotMachineGame(Seed);
        var printer = new SlotReceiptPrinter();
        printer.Sync(on.SlotMachine);
        int feeds = 0, duringPreview = 0;
        int count = 0, profit = 0, cycle = 0;
        for (int frame = 0; frame < 6000; frame++)
        {
            float dt = frame % 101 == 0 ? 90f : frame % 7 == 0 ? 2f : 1f / 60;
            lights.Tick(1f / 60, true);
            off.Tick(dt);
            on.Tick(dt);
            int? highest = null;
            foreach (var spin in reference.Tick(dt))
            {
                count++;
                profit += spin.HouseNetChips;
                if (count <= CasinoSession.SlotCycleLength) cycle += spin.HouseNetChips;
                highest = Math.Max(highest ?? -1, spin.PayoutMultiplier);
            }
            Check(on.HighestSlotMultiplierThisTick == highest, "fresh batch");
            if (printer.Tick(on.SlotMachine, 1f / 60))
            {
                Check(highest.HasValue, "only real spins print");
                feeds++;
                if (animation.IsPlaying && animation.Mode == Playback.Preview) duringPreview++;
            }
            Check(printer.RowCount <= 6 && printer.RowCount >= reference.RecentPayoutCount, "bounded paper");
            for (int i = 0; i < reference.RecentPayoutCount; i++)
                Check(printer.Row(i).PayoutMultiplier == reference.GetRecentPayout(i).PayoutMultiplier, "printed order");
            display.Update(lights, on.HighestSlotMultiplierThisTick, true);
            if (frame % 3 == 0) animation.TryPreview();
            Check(off.HouseProfit == on.HouseProfit && on.HouseProfit == profit, "profit");
            Check(off.Credits == on.Credits && off.SlotCycleNet == on.SlotCycleNet &&
                on.SlotCycleNet == cycle && on.SlotCycleProgress == Math.Min(count, CasinoSession.SlotCycleLength), "cycle");
            foreach (var game in new[] { on.SlotMachine, off.SlotMachine })
            {
                Check(game.Capture().spinsSettled == count && game.BetProgress == reference.BetProgress &&
                    game.RecentNetChips == reference.RecentNetChips && game.Exposure == reference.Exposure &&
                    game.RecentPayoutCount == reference.RecentPayoutCount, "operating state");
                for (int i = 0; i < game.RecentPayoutCount; i++)
                    Check(game.GetRecentPayout(i).PayoutMultiplier == reference.GetRecentPayout(i).PayoutMultiplier, "history");
            }
        }
        on.Tick(0);
        printer.Tick(on.SlotMachine, 1);
        Check(printer.RowCount == 5 && printer.Offset == 0 && feeds < 500 && duringPreview > 0, "merged feeds");
        Console.WriteLine($"PASS: {feeds} feeds, {duringPreview} during previews");
        Check(!on.HighestSlotMultiplierThisTick.HasValue, "paused tick");
        Console.WriteLine($"PASS: 500 mappings, priority, backlog, reset, {count} spins, net {profit}, {pulls} previews");
    }
}
