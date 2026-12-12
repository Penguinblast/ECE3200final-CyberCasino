using System;

// An extra row holds the line leaving the bottom of the paper during a feed.
internal sealed class SlotReceiptPrinter
{
    internal const int RowHeight = 21;
    internal const float FeedSeconds = .20f, HighlightSeconds = .65f;
    const int Limit = SlotMachineGame.RecentPayoutLimit;
    readonly SlotMachineSpin[] rows = new SlotMachineSpin[Limit + 1];
    readonly float[] highlight = new float[Limit + 1];
    int lastSerial, count;
    float remaining;
    bool outgoing;

    internal bool Open { get; private set; }
    internal int RowCount => count + (outgoing ? 1 : 0);
    internal SlotMachineSpin Row(int i) => rows[i];
    internal bool Highlighted(int i) => highlight[i] > 0 && rows[i].HouseNetChips != 0;
    internal float Offset
    {
        get
        {
            float t = remaining / FeedSeconds;
            return -RowHeight * t * t * (3 - 2 * t);
        }
    }

    internal void Close()
    {
        Open = outgoing = false;
        count = lastSerial = 0;
        remaining = 0;
        Array.Clear(highlight, 0, highlight.Length);
    }

    internal void Sync(SlotMachineGame game)
    {
        Close();
        Open = true;
        lastSerial = game.SpinsSettled;
        count = game.RecentPayoutCount;
        for (int i = 0; i < count; i++) rows[i] = game.GetRecentPayout(i);
    }

    // Called once after Session.Tick. A batch refreshes the exact newest rows immediately.
    // Coalesce bursts into the current feed without restarting its clock.
    internal bool Tick(SlotMachineGame game, float dt)
    {
        if (!Open || game.SpinsSettled < lastSerial)
        {
            Sync(game);
            return false;
        }
        remaining = Math.Max(0, remaining - dt);
        if (remaining == 0) outgoing = false;
        for (int i = 0; i < RowCount; i++) highlight[i] = Math.Max(0, highlight[i] - dt);
        int added = game.SpinsSettled - lastSerial;
        if (added == 0) return false;

        bool start = remaining == 0;
        if (start)
        {
            remaining = FeedSeconds;
            outgoing = count == Limit;
            if (outgoing)
            {
                rows[Limit] = rows[Limit - 1];
                highlight[Limit] = highlight[Limit - 1];
            }
        }
        lastSerial = game.SpinsSettled;
        count = game.RecentPayoutCount;
        for (int i = count - 1; i >= 0; i--)
        {
            rows[i] = game.GetRecentPayout(i);
            highlight[i] = i < added ? HighlightSeconds : highlight[i - added];
        }
        return start;
    }
}
