internal sealed partial class DiceTerminal
{
    void TrySwapDice(int reserve, int target)
    {
        if (!CanSwap || !ledger.OwnsDice(game.sleeve[reserve]) ||
            game.equipment[target] == game.sleeve[reserve]) return;

        slot = target;
        StartDiceSleight(L("袖口换骰", "Sleeve dice swap"), QtePattern.Standard, true,
            () => CanSwap && game.SwapSleeve(reserve, target, .5f));
    }

    bool StartDiceSleight(string title, QtePattern pattern, bool swap, System.Func<bool> apply)
    {
        int round = game.round;
        CancelDrag();
        return qte.Start(title, pattern, ledger.Run.WorkMultiplier, (result, steps) =>
        {
            if (swap)
            {
                replacing = false;
                selectedReserve = -1;
            }
            if (round != game.round || game.rolled || game.settled || result == QteResult.Interrupted) return false;

            bool succeeded = result == QteResult.Success && apply();
            if (succeeded && swap) CasinoSfx.Play(CasinoCue.DiceSwap, .65f);
            if (!succeeded && result != QteResult.Success)
                game.ReportFailedSleight((swap ? 8 : 6) + steps * 2 + (result == QteResult.WrongKey ? 2 : 0), swap);
            Save();
            return succeeded;
        });
    }
}
