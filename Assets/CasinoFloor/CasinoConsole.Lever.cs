using UnityEngine;
using static CasinoLanguage;

public sealed partial class CasinoConsole
{
    // Cabinet and reel cutouts are in the original 142 x 138 sprite's top-left grid.
    static Rect CabinetRect(float x, float y, float w, float h) =>
        new Rect(63 + 2.25f * x, 47 + 2.25f * y, 2.25f * w, 2.25f * h);

    static readonly Rect LeverHit = CabinetRect(125, 54, 22, 32);
    static readonly Color[] Ribbon =
        { PixelCasinoSkin.Gold, PixelCasinoSkin.Mint, PixelCasinoSkin.Alert, PixelCasinoSkin.Paper, new Color32(204, 92, 85, 255) };

    void DrawLeverCabinet(SlotLever lever, bool paused)
    {
        if (Event.current.type != EventType.Repaint) return;
        var art = PixelCasinoSkin.Texture("SlotCabinet");
        if (!art) return;
        GUI.DrawTextureWithTexCoords(CabinetRect(0, 0, 130, 138), art, new Rect(0, 0, 130f / 142, 1));
        bool hover = !paused && !lever.Busy && LeverHit.Contains(Event.current.mousePosition);
        float pull = lever.spinning ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(lever.elapsed / .42f)) : 0;
        float knob = 64 + Mathf.Round(31 * pull);
        Color metal = new Color32(170, 122, 86, 255);
        Fill(CabinetRect(125, 78, 12, 3), metal);
        Fill(CabinetRect(134, Mathf.Min(knob, 79), 3, Mathf.Abs(79 - knob) + 1), metal);
        Fill(CabinetRect(135, Mathf.Min(knob, 79), 1, Mathf.Abs(79 - knob) + 1), Gold);
        Color red = hover ? new Color32(224, 90, 72, 255) : new Color32(179, 80, 78, 255);
        Fill(CabinetRect(131, knob - 5, 10, 11), Rule);
        Fill(CabinetRect(130, knob - 4, 12, 8), red);
        Fill(CabinetRect(132, knob - 6, 8, 12), red);
        Fill(CabinetRect(133, knob - 4, 3, 2), hover ? Paper : Rose);
        if (hover) Fill(CabinetRect(133, knob + 8, 6, 1), Gold);

        for (int i = 0; i < 3; i++)
        {
            int symbol = lever.Symbol(i);
            float stop = SlotLever.StopAt(i);
            float remaining = lever.spinning ? Mathf.Max(0, stop - lever.elapsed) : 0;
            // Cruise at a constant speed, then brake smoothly into the exact winning/losing symbol.
            float turns = remaining > .4f ? (remaining - .2f) * 11 : remaining * remaining * 13.75f;
            int whole = Mathf.FloorToInt(turns);
            int shift = Mathf.RoundToInt((turns - whole) * 20);
            int current = (symbol + whole) % 3;
            DrawStrip(i, current, 0, shift, 20 - shift);
            if (shift > 0) DrawStrip(i, (current + 1) % 3, 20 - shift, 0, shift);
            if (lever.confetti > 0 || (lever.spinning && i < lever.Stopped))
                Fill(CabinetRect(29 + 25 * i, 76, 22, 1), lever.confetti > 0 ? Gold : Jade);
        }

        void DrawStrip(int reel, int symbol, int from, int to, int height)
        {
            if (height == 0) return;
            var uv = new Rect((29 + symbol * 25) / 142f, 1 - (54 + from + height) / 138f, 22f / 142, height / 138f);
            GUI.DrawTextureWithTexCoords(CabinetRect(29 + 25 * reel, 54 + to, 22, height), art, uv);
        }

        if (lever.confetti <= 0) return;
        float t = SlotLever.Celebration - lever.confetti;
        var banner = CabinetRect(15, 15 - 2 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 4)), 100, 23);
        PixelCasinoSkin.Frame(banner, new Color32(96, 47, 59, 255));
        Text(banner, (Chinese ? "中奖了！  +" : "JACKPOT  +") + SlotLever.Prize, 22, Gold, true, TextAnchor.MiddleCenter);
        for (int i = 0; i < 78; i++)
        {
            float age = t - (i % 13) * .065f;
            if (age < 0) continue;
            float x = 207 + (i % 2 == 0 ? -1 : 1) * (89 + (i * 37 % 125) * Mathf.Min(1, age * 2))
                + 9 * Mathf.Sin(6 * age + i);
            float y = 155 - (140 + i * 31 % 165) * age + 205 * age * age;
            if (y > 354 || y < 42 || banner.Contains(new Vector2(x, y))) continue;
            bool flip = Mathf.Sin(14 * age + i) > 0;
            Fill(new Rect(Mathf.Round(x), Mathf.Round(y), flip ? 3 : 7, flip ? 7 : 3), Ribbon[i % Ribbon.Length]);
        }
    }
}
