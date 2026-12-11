using System.Linq;
using UnityEngine;
using static CasinoFeedOverlay;
using static CasinoLanguage;

internal sealed partial class DuckRaceTable
{
    static readonly Color Heat = new Color32(255, 126, 103, 255);
    int StartLightCount => Mathf.CeilToInt(countdownRemaining * 2f);
    bool ShowingGo => game.Phase == DuckRacePhase.Racing && game.ElapsedSeconds < .45;
    float FinishPulse => Mathf.Clamp01(1f - resultElapsed / .7f);

    void DrawStartLights()
    {
        if (!IsLaunching && !ShowingGo) return;
        for (int light = 0; light < 3; light++)
        {
            var housing = new Rect(543 + light * 36, 65, 28, 15);
            Fill(housing, Slate);
            Color lit = ShowingGo ? Mint : light < StartLightCount ? Gold : Rule;
            Fill(new Rect(housing.x + 3, housing.y + 3, housing.width - 6, housing.height - 6), lit);
        }
    }

    void DrawDuck(int number, float x, float y, float trackStart, bool winner)
    {
        bool moving = game.Phase == DuckRacePhase.Racing;
        float seconds = (float)game.ElapsedSeconds;
        float bob = moving ? Mathf.Sin(seconds * 22f + number) * 1.5f : 0f;
        if (IsAffected(DuckRaceSkill.MotorLimiter, number))
        {
            float flicker = .55f + .45f * Mathf.Abs(Mathf.Sin(seconds * 27f));
            var sparks = new Color(Heat.r, Heat.g, Heat.b, flicker);
            Fill(new Rect(x + 10, y + 33 + bob, 5, 3), sparks);
            Fill(new Rect(x + 18, y + 37 - bob, 3, 2), sparks);
            Fill(new Rect(x - 6, y + 62, 13, 2), Heat);
        }
        if (IsAffected(DuckRaceSkill.SpareCapacitor, number))
        {
            float tail = Mathf.Max(trackStart - 12, x - 37);
            Fill(new Rect(tail, y + 40 + bob, x - 12 - tail, 2), Mint);
            Fill(new Rect(tail + 6, y + 47 + bob, x - 10 - tail - 6, 2), new Color(Mint.r, Mint.g, Mint.b, .55f));
            Fill(new Rect(x - 6, y + 65, 13, 2), Mint);
        }
        if (winner) Fill(new Rect(x - 17, y + 30, 32, 35), new Color(Gold.r, Gold.g, Gold.b, .16f + .28f * FinishPulse));
        int frame = moving ? Mathf.FloorToInt(seconds * 10) % 2 : 0;
        PixelCasinoSkin.DrawDuck(new Rect(x - 22, y + 27 + bob, 44, 34), number, frame);
    }

    bool IsAffected(DuckRaceSkill skill, int number)
    {
        var use = game.GetIntervention(skill);
        return use != null && use.DuckNumber == number && game.RemainingSeconds(use) > 0;
    }

    void DrawRaceReceipt()
    {
        var receipt = new Rect(24, 450, 624, 80);
        Fill(receipt, Slate);
        Fill(new Rect(receipt.x, receipt.y, Mathf.Lerp(receipt.width, 0f, FinishPulse), 2), Gold);
        GUI.Label(new Rect(38, 457, 590, 31), F("House net: {0} chips", Signed(game.HouseNetChips)), accent);
        int winner = game.WinningDuckNumber.Value;
        long paid = game.Bets.Where(bet => bet.DuckNumber == winner).Sum(bet => (long)bet.Amount + bet.ChipDeltaFor(winner));
        GUI.Label(new Rect(38, 489, 590, 26), F("Paid to guests: {0} chips", paid), body);
    }
}
