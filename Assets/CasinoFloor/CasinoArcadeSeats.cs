using CyberCasino.GuestBehavior;
using UnityEngine;

internal static class CasinoArcadeSeats
{
    internal static void Floor(Rect area)
    {
        var fill = new Color32(37, 48, 52, 245);
        CasinoFeedOverlay.Fill(area, fill);
        for (float x = area.x + 2; x < area.xMax - 4; x += 30)
            CasinoFeedOverlay.Fill(new Rect(x, area.y + 5, 1, area.height - 5), new Color32(50, 62, 63, 255));
        CasinoFeedOverlay.Fill(new Rect(area.x, area.y + 8, area.width, 3), new Color32(152, 127, 83, 255));
        CasinoFeedOverlay.Fill(new Rect(area.x, area.yMax - 4, area.width, 4), PixelCasinoSkin.Ink);
    }

    internal static void Draw(Rect seat, GuestState guest, Sprite actor, string bet, int wager, string result,
        GUIStyle heading, GUIStyle body, decimal alertnessChange = 0m)
    {
        var portrait = new Rect(seat.center.x - 34, seat.y + 20, 68, 104);
        CasinoCharacterArt.DrawPortrait(portrait, actor);
        GUI.Label(new Rect(seat.x + 4, seat.y, seat.width - 8, 22), guest.Name, heading);
        var alert = new Rect(portrait.xMax + 9, portrait.y + 24, 5, 49);
        CasinoFeedOverlay.Fill(alert, PixelCasinoSkin.Rule);
        float visible = Mathf.Clamp01((float)guest.Alertness / 100f) * alert.height;
        CasinoFeedOverlay.Fill(new Rect(alert.x, alert.yMax - visible, alert.width, visible), PixelCasinoSkin.Alert);
        if (alertnessChange != 0m || alert.Contains(Event.current.mousePosition))
        {
            var previousColor = GUI.contentColor;
            if (alertnessChange != 0m)
                GUI.contentColor = alertnessChange > 0m ? PixelCasinoSkin.Alert : PixelCasinoSkin.Mint;
            var readout = new Rect(alert.xMax + 6, alert.y - 14, 72, 37);
            string change = alertnessChange == 0m ? "" : "\n" + alertnessChange.ToString("+0.#;-0.#");
            GUI.Label(readout, guest.Alertness.ToString("0.#") + "/100" + change, body);
            GUI.contentColor = previousColor;
        }
        var wallet = new Rect(portrait.xMax + 17, portrait.y + 60, 57, 43);
        CasinoChipStack.DrawWallet(new Vector2(wallet.x, wallet.yMax - 9), guest.Chips, .64f);
        if (wallet.Contains(Event.current.mousePosition))
            GUI.Label(new Rect(wallet.x, wallet.y - 20, wallet.width, 19), guest.Chips.ToString(), body);

        if (wager > 0)
            CasinoChipStack.Draw(new Vector2(seat.x + 6, seat.y + 139), wager, .55f);
        GUI.Label(new Rect(seat.x + 50, seat.y + 126, seat.width - 49, 28), bet, body);
        if (!string.IsNullOrEmpty(result))
            GUI.Label(new Rect(seat.x + 5, seat.y + 154, seat.width - 8, 24), result, body);
    }
}
