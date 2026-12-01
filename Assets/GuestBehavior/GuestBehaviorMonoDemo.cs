#if GUEST_BEHAVIOR_MONO_DEMO
using System;
using System.Linq;
using CyberCasino.GuestBehavior;

internal static class GuestBehaviorMonoDemo
{
    private const string Tycoon = "cautious-tycoon";
    private const string Novice = "gambling-novice";

    private static void Main()
    {
        Run("three identical losses produce different decisions", ThreeLossesSeparateTheRoles);
        Run("wins reset losses; pushes, skipped rounds and the minimum bet", RoundOutcomesAndMinimumBet);
        Run("invalid batches leave balances unchanged and can be retried", RoundUpdatesAreAtomic);
        Run("observer-only alert, deduplication, clearance, rearm and failure", InspectionLifecycle);
        Run("simultaneous observers have a deterministic initiator", SimultaneousObservers);
        Run("re-entering the same table creates independent state", ReentryIsIndependent);
        Console.WriteLine("6 guest behavior checks passed.");
    }

    private static void ThreeLossesSeparateTheRoles()
    {
        var table = new GuestTableSession("table-1");
        var initial = table.GetSnapshot();
        var openingBets = table.GetBetDecisions(10);
        Require(initial.Guests[0].Chips > initial.Guests[1].Chips &&
            openingBets[0].Amount > openingBets[1].Amount, "The tycoon should start richer and bet more.");

        var losses = new[]
        {
            new RoundSettlement(Tycoon, GuestRoundOutcome.Loss, -20),
            new RoundSettlement(Novice, GuestRoundOutcome.Loss, -20)
        };
        Require(table.SettleRound("round-1", losses).Count == 0, "Nobody should leave after one loss.");
        Require(table.SettleRound("round-2", losses).Count == 0, "Nobody should leave after two losses.");
        var departure = table.SettleRound("round-3", losses).Single();
        Require(departure.Type == GuestReactionType.LeftTable && departure.Guest.Id == Tycoon &&
            departure.Guest.HasLeft && departure.Line.Length > 0, "The third loss should emit a tycoon departure.");
        Require(table.SettleRound("round-3", losses).Count == 0, "Replayed rounds should emit no reactions.");

        var decisions = table.GetBetDecisions(10);
        GuestState tycoon = decisions[0].Guest;
        GuestState novice = decisions[1].Guest;
        Require(tycoon.Chips == 940 && novice.Chips == 340 &&
            tycoon.ConsecutiveLosses == 3 && novice.ConsecutiveLosses == 3, "Each loss should settle once.");
        Require(80 - tycoon.BettingWillingness > 85 - novice.BettingWillingness,
            "The novice's willingness should fall less.");
        Require(!decisions[0].ShouldBet && decisions[1].ShouldBet && !novice.HasLeft &&
            decisions[1].Reaction.Type == GuestReactionType.ContinueBetting &&
            decisions[1].Reaction.Line.Length > 0, "Only the novice should keep betting.");
        Require(table.ObserveAction("after-departure", new[] { Tycoon }, 100).Reactions.Count == 0 &&
            table.GetSnapshot().Guests[0].Alertness == 0, "A departed observer should be ignored.");
        Require(initial.Guests[0].Chips == 1000 && !initial.Guests[0].HasLeft,
            "Snapshots should retain their original values.");
    }

    private static void RoundOutcomesAndMinimumBet()
    {
        var table = new GuestTableSession("table-1");
        table.SettleRound("loss", new[] { new RoundSettlement(Novice, GuestRoundOutcome.Loss, -395) });
        GuestState afterLoss = table.GetSnapshot().Guests[1];
        table.SettleRound("push", new[] { new RoundSettlement(Novice, GuestRoundOutcome.Push, 0) });
        table.SettleRound("skipped", new[] { new RoundSettlement(Novice, GuestRoundOutcome.DidNotPlay, 0) });
        table.SettleRound("omitted", Array.Empty<RoundSettlement>());
        GuestState beforeWin = table.GetSnapshot().Guests[1];
        Require(beforeWin.Chips == 5 && beforeWin.ConsecutiveLosses == 1 &&
            beforeWin.BettingWillingness == afterLoss.BettingWillingness,
            "A push, skip, or omitted guest should preserve the state.");
        Require(!table.GetBetDecisions(10)[1].ShouldBet && table.GetBetDecisions(5)[1].Amount == 5,
            "A guest should skip below the minimum and may wager the full balance at the minimum.");
        table.SettleRound("win", new[] { new RoundSettlement(Novice, GuestRoundOutcome.Win, 30) });
        var novice = table.GetBetDecisions(10)[1];
        Require(novice.ShouldBet && novice.Guest.Chips == 35 && novice.Guest.ConsecutiveLosses == 0,
            "A win should restore the balance above the minimum and clear the loss streak.");
    }

    private static void RoundUpdatesAreAtomic()
    {
        var table = new GuestTableSession("table-1");
        var win = new RoundSettlement(Tycoon, GuestRoundOutcome.Win, 20);
        try
        {
            table.SettleRound("round-1", new[]
            {
                win, new RoundSettlement(Novice, GuestRoundOutcome.Loss, -401)
            });
            throw new InvalidOperationException("An overdrawn balance should be rejected.");
        }
        catch (ArgumentOutOfRangeException)
        {
            Require(table.GetSnapshot().Guests[0].Chips == 1000, "The earlier guest must remain untouched.");
        }

        table.SettleRound("round-1", new[] { win, new RoundSettlement(Novice, GuestRoundOutcome.Loss, -1) });
        var guests = table.GetSnapshot().Guests;
        Require(guests[0].Chips == 1020 && guests[1].Chips == 399, "Retry should apply the corrected batch.");
    }

    private static void InspectionLifecycle()
    {
        var table = new GuestTableSession("table-1");
        var alert = table.ObserveAction("action-1", new[] { Novice, Novice }, 59);
        var suspicion = alert.Reactions.Single();
        Require(alert.NewInspection == null && suspicion.Type == GuestReactionType.Suspicious &&
            suspicion.Guest.Id == Novice && suspicion.Guest.Alertness == 59 && suspicion.Line.Length > 0 &&
            table.GetSnapshot().Guests[0].Alertness == 0, "Only the active observer should gain risk once.");
        Require(table.ObserveAction("action-1", new[] { Tycoon, Novice }, 50).Reactions.Count == 0 &&
            table.GetSnapshot().Guests[0].Alertness == 0, "A repeated action should be ignored for everyone.");

        var crossing = table.ObserveAction("action-2", new[] { Novice }, 1);
        InspectionRequest first = crossing.NewInspection;
        var request = crossing.Reactions.Single(reaction => reaction.Type == GuestReactionType.InspectionRequested);
        Require(first.ActionId == "action-2" && first.InitiatorGuestId == Novice && request.Line.Length > 0 &&
            request.Guest.Alertness == 60, "Exactly 60 should start an inspection for the observer.");
        var during = table.ObserveAction("action-3", new[] { Novice }, int.MaxValue);
        Require(table.ObserveAction("action-2", new[] { Novice }, 1).NewInspection == null &&
            during.NewInspection == null && during.Reactions.Single().Guest.Alertness == 100,
            "Pending inspections should block new requests while alertness still rises to its cap.");
        Require(table.ResolveInspection(Guid.Empty, true).Status == InspectionStatus.Ignored &&
            table.GetSnapshot().PendingInspection.Id == first.Id, "An unrelated verdict should leave the check pending.");

        var cleared = table.ResolveInspection(first.Id, false);
        Require(cleared.Status == InspectionStatus.Cleared && cleared.Failure == null &&
            cleared.Reaction.Guest.Alertness == 35 && table.GetSnapshot().PendingInspection == null,
            "An unconfirmed check should clear the pending request and reset the initiator to 35.");
        Require(table.ResolveInspection(first.Id, true).Status == InspectionStatus.Ignored &&
            table.ObserveAction("action-4", new[] { Novice }, 24).NewInspection == null,
            "Replayed verdicts and below-threshold actions should emit no requests.");
        InspectionRequest second = table.ObserveAction("action-5", new[] { Novice }, 1).NewInspection;
        Require(second.Id != first.Id && table.ResolveInspection(first.Id, true).Status == InspectionStatus.Ignored,
            "Another crossing should start a distinct inspection.");
        var confirmed = table.ResolveInspection(second.Id, true);
        Require(confirmed.Status == InspectionStatus.Confirmed &&
            confirmed.Failure.Reason == TableFailureReason.CheatingConfirmed &&
            table.GetSnapshot().Failure.Inspection.Id == second.Id &&
            table.GetSnapshot().PendingInspection == null, "A confirmed check should fail the table.");
        Require(table.ResolveInspection(second.Id, true).Failure == null &&
            table.ObserveAction("action-6", new[] { Tycoon }, 60).NewInspection == null &&
            table.SettleRound("after-failure", new[] { new RoundSettlement(Tycoon, GuestRoundOutcome.Win, 20) }).Count == 0 &&
            table.GetSnapshot().Guests[0].Chips == 1000 &&
            table.GetBetDecisions(10).All(decision => !decision.ShouldBet), "Failure should be terminal and emitted once.");
    }

    private static void SimultaneousObservers()
    {
        var table = new GuestTableSession("table-1");
        var sameAction = table.ObserveAction("action-1", new[] { Novice, Tycoon }, 60);
        Require(sameAction.NewInspection.InitiatorGuestId == Tycoon && sameAction.Reactions.Count == 3,
            "Both observers should react, with the first seat chosen regardless of observer list order.");
        table.ObserveAction("action-2", new[] { Novice }, 10);
        table.ResolveInspection(sameAction.NewInspection.Id, false);
        Require(table.GetSnapshot().Guests[0].Alertness == 35 && table.GetSnapshot().Guests[1].Alertness == 70 &&
            table.GetSnapshot().PendingInspection == null, "Only the initiator's alertness should drop.");
        var next = table.ObserveAction("action-3", new[] { Novice }, 1);
        Require(next.NewInspection.InitiatorGuestId == Novice,
            "An already-alert guest should be eligible when observing a later distinct action.");
    }

    private static void ReentryIsIndependent()
    {
        var first = new GuestTableSession("same-table");
        var loss = new[] { new RoundSettlement(Tycoon, GuestRoundOutcome.Loss, -20) };
        first.SettleRound("round-1", loss);
        first.SettleRound("round-2", loss);
        first.SettleRound("round-3", loss);
        var firstInspection = first.ObserveAction("action-1", new[] { Novice }, 60).NewInspection;
        first.ResolveInspection(firstInspection.Id, true);

        var second = new GuestTableSession("same-table");
        var fresh = second.GetSnapshot();
        Require(fresh.SessionId != first.SessionId && fresh.TableId == first.TableId &&
            fresh.Guests[0].Id == first.GetSnapshot().Guests[0].Id && fresh.Guests[0].Chips == 1000 &&
            !fresh.Guests[0].HasLeft && fresh.Guests[1].Alertness == 0 &&
            fresh.Failure == null && fresh.PendingInspection == null, "A new entry should restore both guest profiles.");
        second.SettleRound("round-1", loss);
        var secondInspection = second.ObserveAction("action-1", new[] { Novice }, 60).NewInspection;
        Require(second.GetSnapshot().Guests[0].Chips == 980 && secondInspection.Id != firstInspection.Id &&
            second.ResolveInspection(firstInspection.Id, true).Status == InspectionStatus.Ignored &&
            first.GetSnapshot().Guests[0].Chips == 940, "Sessions should accept the same IDs and evolve independently.");
    }

    private static void Run(string name, Action check)
    {
        check();
        Console.WriteLine("PASS " + name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
#endif
