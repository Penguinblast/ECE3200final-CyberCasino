using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

public sealed class RouletteGame
{
    public const string AnchorId = "table.roulette";
    public const int SeatCount = 2;
    public const int MinimumBet = 10;
    public const int PocketCount = 33;
    public const int SpinsPerRound = 3;
    public const string Red = "red";
    public const string Black = "black";
    public const string Gray = "gray";
    public const string Zero = "zero";
    const string Straight = "number-";

    static readonly string[] Colors = CreateColors();
    static readonly BetOption[] CommonBets =
    {
        new BetOption(Red, BetRisk.Standard), new BetOption(Black, BetRisk.Standard),
        new BetOption(Gray, BetRisk.Standard)
    };
    public static IReadOnlyList<BetOption> Options { get; } = CreateOptions();

    readonly string reservedName;
    readonly Random random;
    readonly GuestCatalog catalog;
    GuestTableSession session;
    readonly List<BetDecision> confirmedBets = new List<BetDecision>();
    readonly List<PublicBet> publicBets = new List<PublicBet>();
    int nextSeat, actionNumber,encouragements;
    bool inspectingTamper;

    public GuestTableSnapshot Snapshot { get; private set; }
    public int RoundNumber { get; private set; } = 1;
    public int CompletedSpins { get; private set; }
    public bool WheelMoving { get; private set; }
    public bool BetweenSpins { get; private set; }
    public bool SeriesComplete => CompletedSpins == SpinsPerRound;
    public int? LastNumber { get; private set; }
    public IReadOnlyList<BetDecision> SettledBets { get; private set; } = Array.Empty<BetDecision>();
    public IReadOnlyList<BetDecision> ConfirmedBets { get; }
    public IReadOnlyList<RoundSettlement> LastSettlements { get; private set; } = Array.Empty<RoundSettlement>();
    public IReadOnlyList<GuestReaction> Reactions { get; private set; } = Array.Empty<GuestReaction>();
    public bool CanAct => Snapshot.Failure == null && Snapshot.PendingInspection == null;
    bool AcceptingBets => CanAct && !WheelMoving && !BetweenSpins;
    public bool CanConfirmBet => AcceptingBets && nextSeat < Snapshot.Guests.Count;
    public bool CanSpin => AcceptingBets && nextSeat == Snapshot.Guests.Count && confirmedBets.Count > 0;
    public bool NeedsGuests => AcceptingBets && !CanConfirmBet && !CanSpin;

    public RouletteGame(GuestCatalog catalog, int? seed = null, int previouslySettled = 0, string reservedName = null)
    {
        this.reservedName = reservedName;
        this.catalog = catalog;
        random = new Random(seed ?? Guid.NewGuid().GetHashCode());
        CompletedSpins = Math.Max(0, Math.Min(SpinsPerRound - 1, previouslySettled));
        RoundNumber += CompletedSpins;
        ConfirmedBets = confirmedBets.AsReadOnly();
        SeatGuests();
    }

    public void ConfirmNextBet()
    {
        if (!CanConfirmBet) return;
        GuestState guest = Snapshot.Guests[nextSeat++];
        var bets = OrderedBets(guest);
        var decision = session.GetBetDecision(guest.Id, new BetContext(MinimumBet, bets, publicBets));
        Reactions = Array.Empty<GuestReaction>();
        if (decision.ShouldBet)
        {
            confirmedBets.Add(decision);
            publicBets.Add(new PublicBet(guest.Id, decision.OptionId));
            Reactions = Array.AsReadOnly(new[] { decision.Reaction });
        }
        AdvanceToActiveSeat();
    }

    public bool EncourageGuest(int seat){if(!AcceptingBets||seat<nextSeat||seat>=Snapshot.Guests.Count||encouragements>=2)return false;bool accepted=session.Encourage(Snapshot.Guests[seat].Id);if(accepted){encouragements++;Snapshot=session.GetSnapshot();}return accepted;}

    public bool BeginSpin()
    {
        if (!CanSpin) return false;
        WheelMoving = true;
        return true;
    }

    public bool SettleSpin(int number)
    {
        if (!WheelMoving || !CanAct || number < 0 || number >= PocketCount) return false;

        var settlements = new List<RoundSettlement>(confirmedBets.Count);
        foreach (BetDecision bet in confirmedBets)
        {
            int delta = NetPayout(bet.OptionId, bet.Amount, number, bet.Guest.Chips);
            settlements.Add(new RoundSettlement(bet.Guest.Id,
                delta >= 0 ? GuestRoundOutcome.Win : GuestRoundOutcome.Loss, delta));
        }

        Reactions = session.SettleRound("spin-" + RoundNumber, settlements);
        RoundNumber++;
        CompletedSpins++;
        Snapshot = session.GetSnapshot();
        LastNumber = number;
        LastSettlements = settlements.AsReadOnly();
        SettledBets = confirmedBets.ToArray();
        confirmedBets.Clear();
        publicBets.Clear();
        WheelMoving = false;
        BetweenSpins = true;
        return true;
    }

    public bool OpenBetting()
    {
        if (!BetweenSpins || !CanAct) return false;
        if (SeriesComplete) CompletedSpins = 0;
        BetweenSpins = false;
        SettledBets = Array.Empty<BetDecision>();
        LastNumber = null;
        LastSettlements = Array.Empty<RoundSettlement>();
        Reactions = Array.Empty<GuestReaction>();
        nextSeat = 0;encouragements=0;
        AdvanceToActiveSeat();
        if (NeedsGuests) SeatGuests();
        return true;
    }

    public void NewReception(){if(WheelMoving)return;CompletedSpins=0;BetweenSpins=false;LastNumber=null;confirmedBets.Clear();publicBets.Clear();SeatGuests();}

    public void RefillSeats()
    {
        if (NeedsGuests) SeatGuests();
    }

    public void ObserveAction(bool cheating, bool firstSeatOnly, int exposure = 40)
    {
        if (!CanAct || BetweenSpins) return;
        var observers = new List<string>();
        foreach (GuestState guest in Snapshot.Guests)
        {
            if (!guest.HasLeft && (!firstSeatOnly || guest.Seat == 1))
                observers.Add(guest.Id);
        }
        var result = session.ObserveAction("action-" + ++actionNumber, observers, exposure);
        if (result.NewInspection != null) inspectingTamper = cheating;
        Reactions = result.Reactions;
        Snapshot = session.GetSnapshot();
    }

    public void ResolveInspection()
    {
        if (Snapshot.PendingInspection == null) return;
        var result = session.ResolveInspection(Snapshot.PendingInspection.Id, inspectingTamper);
        Reactions = Array.AsReadOnly(new[] { result.Reaction });
        Snapshot = session.GetSnapshot();
        if (Snapshot.Failure != null) WheelMoving = false;
    }

    public static string PocketColor(int number) => Colors[number];

    public static bool TryGetNumber(string option, out int number)
    {
        number = 0;
        return option != null && option.StartsWith(Straight, StringComparison.Ordinal) &&
            int.TryParse(option.Substring(Straight.Length), out number) && number > 0 && number < PocketCount;
    }

    public static int NetPayout(string option, int amount, int number, int currentChips)
    {
        bool straight = TryGetNumber(option, out int target);
        if (straight ? number != target : PocketColor(number) != option) return -amount;
        long winnings = straight || option == Zero ? (long)amount * 31 :
            option == Gray ? (long)amount * 3 : (long)amount * 5 / 3;
        return (int)Math.Min(winnings, int.MaxValue - (long)currentChips);
    }

    static string[] CreateColors()
    {
        var colors = new string[PocketCount];
        colors[0] = Zero;
        for (int block = 0; block < 8; block++)
        {
            int i = 1 + block * 4;
            colors[i] = block % 2 == 0 ? Red : Black;
            colors[i + 1] = Gray;
            colors[i + 2] = block % 2 == 0 ? Black : Red;
            colors[i + 3] = block % 2 == 0 ? Red : Black;
        }
        return colors;
    }

    static IReadOnlyList<BetOption> CreateOptions()
    {
        var options = new List<BetOption>(CommonBets) { new BetOption(Zero, BetRisk.High) };
        for (int i = 1; i < PocketCount; i++) options.Add(new BetOption(Straight + i, BetRisk.High));
        return options.AsReadOnly();
    }

    IReadOnlyList<BetOption> OrderedBets(GuestState guest)
    {
        var normal = CommonBets[random.Next(CommonBets.Length)];
        var exact = Options[random.Next(CommonBets.Length, Options.Count)];
        foreach (var option in Options)
        {
            if (option.Id != guest.LuckyOptionId) continue;
            if (option.Risk == BetRisk.High) exact = option;
            else normal = option;
            break;
        }
        var result = new List<BetOption>(Options.Count) { normal, exact };
        foreach (var option in Options)
            if (option != normal && option != exact) result.Add(option);
        return result;
    }

    void SeatGuests()
    {
        session = new GuestTableSession(AnchorId, catalog, SeatCount, Options, random.Next(), reservedName);
        Snapshot = session.GetSnapshot();
        nextSeat = 0;encouragements=0;
        AdvanceToActiveSeat();
    }

    void AdvanceToActiveSeat()
    {
        while (nextSeat < Snapshot.Guests.Count)
        {
            GuestState guest = Snapshot.Guests[nextSeat];
            if (!guest.HasLeft && guest.Chips >= MinimumBet) return;
            nextSeat++;
        }
    }
}
