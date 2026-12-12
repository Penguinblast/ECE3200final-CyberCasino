using System;
using Symbol = SlotCabinetAnimation.Symbol;

// Only receives the value of an already booked payout. No reference to the ledger.
internal sealed class SlotBusinessDisplay
{
    // Permuting the columns never changes SlotCabinetLights.Classify.
    static readonly (int multiplier, Symbol a, Symbol b, Symbol c)[] Patterns =
    {
        (0, Symbol.Seven, Symbol.Cherries, Symbol.Bar),
        (1, Symbol.Cherries, Symbol.Cherries, Symbol.Bar),
        (1, Symbol.Bar, Symbol.Bar, Symbol.Seven),
        (1, Symbol.Cherries, Symbol.Cherries, Symbol.Seven),
        (1, Symbol.Bar, Symbol.Bar, Symbol.Cherries),
        (2, Symbol.Seven, Symbol.Seven, Symbol.Cherries),
        (2, Symbol.Seven, Symbol.Seven, Symbol.Bar),
        (5, Symbol.Cherries, Symbol.Cherries, Symbol.Cherries),
        (5, Symbol.Bar, Symbol.Bar, Symbol.Bar),
        (10, Symbol.Seven, Symbol.Seven, Symbol.Seven)
    };

    readonly Random random = new Random(Guid.NewGuid().GetHashCode());
    internal int? Pending { get; private set; }

    internal void Clear() => Pending = null;

    internal void Update(SlotCabinetLights lights, int? settled, bool accepting)
    {
        if (!accepting)
        {
            Clear();
            return;
        }
        if (settled.HasValue && settled.Value > (Pending ?? -1))
            Pending = settled;
        // Let the full light and sound cue finish, including the preview's jackpot tail.
        if (lights.Celebrating || !Pending.HasValue || lights.Animation.IsPlaying || lights.State == SlotCabinetLights.Phase.Result)
            return;

        int multiplier = Pending.Value;
        Clear();
        int selected = -1, matches = 0;
        for (int i = 0; i < Patterns.Length; i++)
            if (Patterns[i].multiplier == multiplier && random.Next(++matches) == 0) selected = i;
        if (selected < 0) return; // Skip unmapped future payouts instead of guessing a result.

        var (_, a, b, c) = Patterns[selected];
        switch (random.Next(3))
        {
            case 0: (a, c) = (c, a); break;
            case 1: (b, c) = (c, b); break;
        }
        if (random.Next(2) == 0) (a, b) = (b, a);
        lights.Animation.TryPlay(SlotCabinetAnimation.Playback.BusinessDisplay, a, b, c);
    }
}
