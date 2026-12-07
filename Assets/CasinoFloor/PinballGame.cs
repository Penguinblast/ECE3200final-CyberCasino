using System;
using System.Collections.Generic;
using CyberCasino.GuestBehavior;

public enum PinballRegion { Left, Center, Right }

public enum PinballPhase
{
    Betting,
    BetsLocked,
    BallInPlay,
    AwaitingSettlement,
    Settled,
    Voided
}

public sealed class PinballBet
{
    readonly int winningProfit;

    public string GuestId { get; }
    public PinballRegion Region { get; }
    public int Amount { get; }

    internal PinballBet(string guestId, PinballRegion region, int amount, int winningProfit)
    {
        GuestId = guestId;
        Region = region;
        Amount = amount;
        this.winningProfit = winningProfit;
    }

    internal int ChipDeltaFor(PinballRegion landedRegion) => Region == landedRegion ? winningProfit : -Amount;
}

public sealed class PinballGame
{
    public const string AnchorId = "table.pinball";
    public const int SeatCount = 2;
    public const int SlotCount = 5;
    public const int MinimumBet = 10;

    readonly List<PinballBet> bets = new List<PinballBet>(SeatCount);

    public PinballPhase Phase { get; private set; } = PinballPhase.Betting;
    public IReadOnlyList<PinballBet> Bets { get; }
    public int? LandedSlot { get; private set; }
    public PinballRegion? LandedRegion { get; private set; }
    public IReadOnlyList<RoundSettlement> Settlements { get; private set; } = Array.Empty<RoundSettlement>();
    public long HouseNetChips { get; private set; }

    public PinballGame()
    {
        Bets = bets.AsReadOnly();
    }

    public bool TryPlaceBet(string guestId, PinballRegion region, int amount, int currentChips)
    {
        if (Phase != PinballPhase.Betting || bets.Count >= SeatCount || string.IsNullOrWhiteSpace(guestId) ||
            !IsValidRegion(region) || amount < MinimumBet || amount > currentChips ||
            bets.Exists(bet => string.Equals(bet.GuestId, guestId, StringComparison.Ordinal))) return false;

        // Stakes are commitments. Only the profit is credited to a winner's existing balance.
        long winningProfit = (long)amount * PayoutNumerator(region) / 10 - amount;
        // GuestTableSession requires an int balance. Accept only wagers that can be paid in full.
        if (winningProfit > int.MaxValue - currentChips) return false;

        bets.Add(new PinballBet(guestId, region, amount, (int)winningProfit));
        return true;
    }

    public bool TryLockBets()
    {
        if (Phase != PinballPhase.Betting || bets.Count == 0) return false;
        Phase = PinballPhase.BetsLocked;
        return true;
    }

    public bool TryLaunch()
    {
        if (Phase != PinballPhase.BetsLocked) return false;
        Phase = PinballPhase.BallInPlay;
        return true;
    }

    public bool TryRecordLanding(int slot)
    {
        if (Phase != PinballPhase.BallInPlay || slot < 1 || slot > SlotCount) return false;

        LandedSlot = slot;
        LandedRegion = RegionForSlot(slot);
        Phase = PinballPhase.AwaitingSettlement;
        return true;
    }

    public long GetProjectedHouseNet(PinballRegion region)
    {
        if (!IsValidRegion(region)) throw new ArgumentOutOfRangeException(nameof(region));

        long houseNet = 0;
        foreach (PinballBet bet in bets) houseNet -= bet.ChipDeltaFor(region);
        return houseNet;
    }

    public bool TrySettle()
    {
        if (Phase != PinballPhase.AwaitingSettlement) return false;

        PinballRegion region = LandedRegion.Value;
        var settlements = new List<RoundSettlement>(bets.Count);
        long houseNet = 0;
        foreach (PinballBet bet in bets)
        {
            int delta = bet.ChipDeltaFor(region);
            GuestRoundOutcome outcome = bet.Region == region ? GuestRoundOutcome.Win : GuestRoundOutcome.Loss;
            settlements.Add(new RoundSettlement(bet.GuestId, outcome, delta));
            houseNet -= delta;
        }

        Settlements = settlements.AsReadOnly();
        HouseNetChips = houseNet;
        Phase = PinballPhase.Settled;
        return true;
    }

    public bool TryVoid()
    {
        if (Phase != PinballPhase.BallInPlay && Phase != PinballPhase.AwaitingSettlement) return false;

        LandedSlot = null;
        LandedRegion = null;
        Phase = PinballPhase.Voided;
        return true;
    }

    static bool IsValidRegion(PinballRegion region) =>
        region == PinballRegion.Left || region == PinballRegion.Center || region == PinballRegion.Right;

    internal static PinballRegion RegionForSlot(int slot) =>
        slot <= 2 ? PinballRegion.Left : slot == 3 ? PinballRegion.Center : PinballRegion.Right;

    internal static int PayoutNumerator(PinballRegion region) => region == PinballRegion.Center ? 31 : 27;
}
