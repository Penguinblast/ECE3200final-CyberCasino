using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

public sealed class RouletteGame
{
    public const string AnchorId = "table.roulette";
    public const int SeatCount = 2;
    public const int MinimumBet = 10;
    public const string Red = "red";
    public const string Zero = "zero";

    public static IReadOnlyList<BetOption> Options { get; } = Array.AsReadOnly(new[]
    {
        new BetOption(Red, BetRisk.Standard),
        new BetOption(Zero, BetRisk.High)
    });

    private static readonly HashSet<int> RedNumbers = new HashSet<int>
    {
        1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36
    };

    private readonly Random wheel;
    private readonly GuestTableSession session;
    private readonly List<BetDecision> confirmedBets = new List<BetDecision>();
    private readonly List<PublicBet> publicBets = new List<PublicBet>();
    private int nextSeat;
    private int actionNumber;
    private bool pendingActionWasCheating;

    public GuestTableSnapshot Snapshot { get; private set; }
    public int RoundNumber { get; private set; } = 1;
    public bool CanConfirmBet => CanAct && nextSeat < Snapshot.Guests.Count;
    public bool CanSpin => CanAct && nextSeat == Snapshot.Guests.Count && confirmedBets.Count > 0;
    public bool CanAct => Snapshot.Failure == null && Snapshot.PendingInspection == null;
    public int? LastNumber { get; private set; }
    public IReadOnlyList<BetDecision> ConfirmedBets { get; }
    public IReadOnlyList<RoundSettlement> LastSettlements { get; private set; } = Array.Empty<RoundSettlement>();
    public IReadOnlyList<GuestReaction> Reactions { get; private set; } = Array.Empty<GuestReaction>();

    public RouletteGame(GuestCatalog catalog, int? seed = null)
    {
        wheel = new Random(seed ?? Guid.NewGuid().GetHashCode());
        session = new GuestTableSession(AnchorId, catalog, SeatCount, Options, wheel.Next());
        Snapshot = session.GetSnapshot();
        ConfirmedBets = confirmedBets.AsReadOnly();
        AdvanceToActiveSeat();
    }

    public void ConfirmNextBet()
    {
        if (!CanConfirmBet)
            return;

        LastNumber = null;
        LastSettlements = Array.Empty<RoundSettlement>();
        GuestState guest = Snapshot.Guests[nextSeat++];
        BetDecision decision = session.GetBetDecision(guest.Id, new BetContext(MinimumBet, Options, publicBets));
        Reactions = Array.Empty<GuestReaction>();
        if (decision.ShouldBet)
        {
            confirmedBets.Add(decision);
            publicBets.Add(new PublicBet(guest.Id, decision.OptionId));
            Reactions = Array.AsReadOnly(new[] { decision.Reaction });
        }
        AdvanceToActiveSeat();
    }

    public void Spin()
    {
        if (!CanSpin)
            return;

        int number = wheel.Next(37);
        var settlements = new List<RoundSettlement>();
        foreach (BetDecision bet in confirmedBets)
        {
            bool won = number == 0 ? bet.OptionId == Zero : IsRed(number) && bet.OptionId == Red;
            int profit = bet.Amount * (bet.OptionId == Zero ? 35 : 1);
            int delta = won ? Math.Min(profit, int.MaxValue - bet.Guest.Chips) : -bet.Amount;
            settlements.Add(new RoundSettlement(bet.Guest.Id,
                won ? GuestRoundOutcome.Win : GuestRoundOutcome.Loss, delta));
        }

        Reactions = session.SettleRound("round-" + RoundNumber, settlements);
        RoundNumber++;
        Snapshot = session.GetSnapshot();
        LastNumber = number;
        LastSettlements = settlements.AsReadOnly();
        confirmedBets.Clear();
        publicBets.Clear();
        nextSeat = 0;
        AdvanceToActiveSeat();
    }

    public void ObserveAction(bool cheating, bool firstSeatOnly)
    {
        if (!CanAct)
            return;

        var observers = new List<string>();
        foreach (GuestState guest in Snapshot.Guests)
        {
            if (!guest.HasLeft && (!firstSeatOnly || guest.Seat == 1))
                observers.Add(guest.Id);
        }
        var result = session.ObserveAction("action-" + ++actionNumber, observers, 40);
        if (result.NewInspection != null)
            pendingActionWasCheating = cheating;
        Reactions = result.Reactions;
        Snapshot = session.GetSnapshot();
    }

    public void ResolveInspection()
    {
        if (Snapshot.PendingInspection == null)
            return;

        var result = session.ResolveInspection(Snapshot.PendingInspection.Id, pendingActionWasCheating);
        Reactions = Array.AsReadOnly(new[] { result.Reaction });
        Snapshot = session.GetSnapshot();
    }

    public static bool IsRed(int number) => RedNumbers.Contains(number);

    private void AdvanceToActiveSeat()
    {
        while (nextSeat < Snapshot.Guests.Count)
        {
            GuestState guest = Snapshot.Guests[nextSeat];
            if (!guest.HasLeft && guest.Chips >= MinimumBet)
                return;
            nextSeat++;
        }
    }
}
