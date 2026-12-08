using UnityEngine;
using DealerPrototype;

// Keep the clickable cup and its sprite in the same reference-resolution rectangle.
internal sealed class DiceTableVisual
{
    readonly AudioSource audio;
    readonly AudioClip clack;
    Vector2 cupOffset;
    bool openCup;
    int cupStyle;
    float motion, soundWait;

    internal DiceTableVisual()
    {
        var host = new GameObject("Dice table audio");
        audio = host.AddComponent<AudioSource>();
        audio.spatialBlend = 0;
        audio.volume = .25f;
        clack = AudioClip.Create("Dice clack", 2205, 1, 22050, false);
        var samples = new float[2205];
        var noise = new System.Random(32);
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (float)(noise.NextDouble() * 2 - 1) * Mathf.Exp(-i / 250f);
        clack.SetData(samples, 0);
    }

    internal void Update(DiceTableGame game, float dt, bool dragging, Vector2 offset)
    {
        openCup = game.rolled;
        cupStyle = game.cupStyle;
        soundWait -= dt;
        if (dragging) motion += dt;
        var target = offset + (dragging ? new Vector2(Mathf.Sin(motion * 28) * 5, -4) : Vector2.zero);
        cupOffset = Vector2.Lerp(cupOffset, target, 1 - Mathf.Exp(-14 * dt));
        if (Application.isPlaying && dragging && soundWait <= 0)
        {
            audio.PlayOneShot(clack);
            soundWait = .13f;
        }
    }

    internal Rect CupRect(Rect area)
    {
        var center = area.center + cupOffset + new Vector2(openCup ? -143 : 0, 0);
        center = new Vector2(Mathf.Round(center.x), Mathf.Round(center.y));
        return new Rect(center - new Vector2(83, 86), new Vector2(166, 172));
    }

    internal void Draw(Rect area, DiceTableGame game, int selectedDie)
    {
        string cup = openCup
            ? (cupStyle == 0 ? "CupOpenLeather" : "CupOpenCopper")
            : (cupStyle == 0 ? "CupLeather" : "CupCopper");
        PixelCasinoSkin.Draw(CupRect(area), cup);
        if (!game.rolled) return;
        for (int i = 0; i < game.dice.Length; i++)
        {
            var die = DieRect(area, i);
            if (!game.settled && i == selectedDie)
                CasinoFeedOverlay.Fill(new Rect(die.x - 2, die.yMax, 47, 3), PixelCasinoSkin.Gold);
            PixelCasinoSkin.DrawDie(die, game.dice[i], game.equipment[i]);
        }
    }

    internal static Rect DieRect(Rect area, int index) =>
        new Rect(area.center.x - 16 + index * 62, area.center.y - 15, 42, 44);

    internal void Dispose()
    {
        if (Application.isPlaying)
        {
            Object.Destroy(audio.gameObject);
            Object.Destroy(clack);
        }
        else
        {
            Object.DestroyImmediate(audio.gameObject);
            Object.DestroyImmediate(clack);
        }
    }
}
