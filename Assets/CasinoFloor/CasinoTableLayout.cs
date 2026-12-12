using UnityEngine;

internal static class CasinoTableLayout
{
    internal static readonly Rect Felt = new Rect(133, 240, 1007, 361);
    internal static readonly Rect Portrait = new Rect(68, 0, 100, 146);
    internal static readonly Rect Alertness = new Rect(172, 14, 10, 66);
    internal const float MoneyX = 163, MoneyY = 159;

    internal static Vector2 SeatOrigin(int seat) => new Vector2(202 + seat * 252, 92);
}
