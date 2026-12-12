using CyberCasino.GuestBehavior;
using UnityEngine;

internal static class CasinoArcadeSeats
{
    internal static void Floor(Rect area)
    {
        PixelCasinoSkin.DrawTableFelt(area);
    }

    internal static void Draw(Rect seat, GuestState guest, Sprite actor, string bet, int wager, string result,
        GUIStyle body, ref CasinoGuestDisplay display, string labelOverride, float infoX)
    {
        var portrait = new Rect(seat.center.x - 40, seat.y + 20, 68, 104);
        var money = new Vector2(portrait.xMax + 13, portrait.y + 94);
        display.Draw(portrait, actor, guest, money, .60f, new Vector2(infoX, portrait.y - 34), labelOverride);

        float inset = Mathf.Max(21, (seat.width - 144) * .5f);
        if (wager > 0)
            CasinoChipStack.Draw(new Vector2(seat.x + inset, seat.y + 143), wager, .48f);
        var label = new Rect(seat.x + inset + 38, seat.y + 126, seat.width - inset - 38, 28);
        var prior = body.normal.textColor;
        body.normal.textColor = PixelCasinoSkin.Paper;
        GUI.Label(label, bet, body);
        body.normal.textColor = prior;
        if (!string.IsNullOrEmpty(result))
            GUI.Label(new Rect(seat.x + 5, seat.y + 154, seat.width - 8, 24), result, body);
    }
}
