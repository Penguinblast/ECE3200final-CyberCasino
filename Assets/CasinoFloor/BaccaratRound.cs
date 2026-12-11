using System;
using System.Collections.Generic;

internal enum BaccaratSide { Player, Banker, Tie }
internal enum BaccaratStep { Bet, Intervene, Draw, Settle, Finished }

internal sealed class BaccaratRound
{
    internal const string Table = "table.baccarat";
    internal const int Stake = 20;
    internal readonly string Id = Guid.NewGuid().ToString("N");
    readonly int[] shoe = new int[312];
    readonly List<int> player = new List<int>(3), banker = new List<int>(3);
    int next;
    internal IReadOnlyList<int> Player => player;
    internal IReadOnlyList<int> Banker => banker;
    internal BaccaratStep Step { get; private set; }
    internal BaccaratSide Bet { get; private set; }
    internal bool Swapped { get; private set; }
    internal int Top => shoe[next];
    internal int Second => shoe[next + 1];
    internal int PlayerPoints => Points(player);
    internal int BankerPoints => Points(banker);
    internal bool PlayerDraws => PlayerPoints <= 5 && !Natural;
    internal bool Natural => player.Count == 2 && banker.Count == 2 && Math.Max(PlayerPoints, BankerPoints) >= 8;
    internal BaccaratSide Winner => PlayerPoints == BankerPoints ? BaccaratSide.Tie :
        PlayerPoints > BankerPoints ? BaccaratSide.Player : BaccaratSide.Banker;
    internal int GuestNet => Winner == Bet ? Bet == BaccaratSide.Banker ? 19 : Bet == BaccaratSide.Tie ? 160 : Stake :
        Winner == BaccaratSide.Tie ? 0 : -Stake;
    internal bool WinningNaturalNine => Winner == Bet && Natural &&
        (Bet == BaccaratSide.Player ? PlayerPoints == 9 : Bet == BaccaratSide.Banker && BankerPoints == 9);

    internal BaccaratRound(Random random)
    {
        for (int i = 0; i < shoe.Length; i++) shoe[i] = i % 52;
        for (int i = shoe.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            int card = shoe[j]; shoe[j] = shoe[i]; shoe[i] = card;
        }
    }

    static int Value(int card) => Math.Min(card % 13 + 1, 10) % 10;
    static int Points(List<int> cards)
    {
        int sum = 0;
        foreach (int card in cards) sum += Value(card);
        return sum % 10;
    }

    internal bool LockBet(BaccaratSide side)
    {
        if (Step != BaccaratStep.Bet) return false;
        Bet = side;
        player.Add(shoe[next++]);
        banker.Add(shoe[next++]);
        Step = BaccaratStep.Intervene;
        return true;
    }

    internal bool Swap()
    {
        if (Step != BaccaratStep.Intervene || Swapped) return false;
        int card = Top; shoe[next] = Second; shoe[next + 1] = card;
        Swapped = true;
        return true;
    }

    internal bool Reveal()
    {
        if (Step != BaccaratStep.Intervene) return false;
        player.Add(shoe[next++]);
        banker.Add(shoe[next++]);
        Step = Natural || (!PlayerDraws && BankerPoints >= 6) ? BaccaratStep.Settle : BaccaratStep.Draw;
        return true;
    }

    internal static bool BankerDraws(int bankerTotal, int? playerThird)
    {
        if (!playerThird.HasValue) return bankerTotal <= 5;
        int n = playerThird.Value;
        switch (bankerTotal)
        {
            case 0: case 1: case 2: return true;
            case 3: return n != 8;
            case 4: return n >= 2 && n <= 7;
            case 5: return n >= 4 && n <= 7;
            case 6: return n == 6 || n == 7;
            default: return false;
        }
    }

    internal bool DrawThird()
    {
        if (Step != BaccaratStep.Draw) return false;
        int? third = null;
        if (PlayerDraws)
        {
            int card = shoe[next++];
            player.Add(card);
            third = Value(card);
        }
        if (BankerDraws(BankerPoints, third)) banker.Add(shoe[next++]);
        Step = BaccaratStep.Settle;
        return true;
    }

    internal bool Settle(CasinoSession session)
    {
        if (Step != BaccaratStep.Settle || !session.RecordBaccaratRound(this)) return false;
        Step = BaccaratStep.Finished;
        return true;
    }
}

public sealed partial class CasinoSession
{
    internal bool RecordBaccaratRound(BaccaratRound round) =>
        round.Step == BaccaratStep.Settle && RecordSettledRound(round.Id, BaccaratRound.Table, -round.GuestNet,
            round.GuestNet > 0, round.GuestNet > 0, round.WinningNaturalNine, houseWon: round.GuestNet < 0);
}
