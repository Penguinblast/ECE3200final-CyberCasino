using UnityEngine;

internal static class CasinoTableLayout
{
    internal static readonly Rect Felt = new Rect(133, 240, 1007, 361);
    internal static readonly Rect Portrait = new Rect(68, 0, 100, 146);
    internal const float InfoWidth = 250, InfoHeight = 61;
    internal static readonly Rect Alertness = AlertTrack(Portrait);

    internal static Rect AlertTrack(Rect portrait)
    {
        float scale = Mathf.Min(1, portrait.height / Portrait.height);
        return new Rect(portrait.xMax + 4, portrait.y + Mathf.Round(14 * scale),
            Mathf.Max(6, Mathf.Round(10 * scale)), Mathf.Round(66 * scale));
    }

    internal static Rect AlertFill(Rect track, float alert)
    {
        float height = (track.height - 2) * Mathf.Clamp01(alert / 100f);
        return new Rect(track.x + 1, track.yMax - 1 - height, track.width - 2, height);
    }

    internal const float MoneyX = 163, MoneyY = 159;

    internal static Vector2 SeatOrigin(int seat) => new Vector2(202 + seat * 252, 92);
}
