using System;
using UnityEngine;

// Presentation only. The owner supplies elapsed time once per Update, never per IMGUI pass.
internal sealed class SlotCabinetAnimation
{
    internal enum Symbol { Seven, Cherries, Bar }
    internal enum Playback { Preview, BusinessDisplay }

    const float Pull = .15f, Return = .20f, LeverBounce = .10f, Degrees = 112f;
    const float FirstStop = .90f, StopGap = .30f, Finish = 1.80f;
    const float BusinessDuration = 1.1f;
    const float Accelerate = .12f, Brake = .23f, Settle = .09f, Overshoot = .065f;
    const int FirstSteps = 6, ExtraSteps = 3;
    const int MaxSteps = FirstSteps + 2 * ExtraSteps;

    // Original ScaleToFit placement in the console's (20,59,420,350) rectangle.
    const float Pixel = 350f / 138f;
    internal static Rect Area(float x, float y, float w, float h) =>
        new Rect(230 + (x - 71) * Pixel, 59 + y * Pixel, w * Pixel, h * Pixel);
    internal static readonly Rect HandleArea = Area(126, 56, 19, 27);

    readonly System.Random random = new System.Random();
    readonly Symbol[,] strips = new Symbol[3, MaxSteps + 1];
    float elapsed;
    int stopped;
    bool rolling;

    internal bool IsPlaying { get; private set; }
    internal Playback Mode { get; private set; }
    float Speed => Mode == Playback.BusinessDisplay ? (Finish - Pull) / BusinessDuration : 1f;
    internal float RollSecondsLeft => Mathf.Max(0, Stop(2) - elapsed) / Speed;
    internal bool CanPreview => !IsPlaying || Mode == Playback.BusinessDisplay;
    internal event Action PlaybackStarted;
    internal event Action LeverReturning;
    internal event Action LeverStarted, ReelsStarted, AllReelsStopped, Finished;
    internal event Action<int> ReelStopped;

    internal SlotCabinetAnimation() => Reset();

    internal void Reset()
    {
        IsPlaying = rolling = false;
        elapsed = stopped = 0;
        Mode = Playback.Preview;
        for (int i = 0; i < 3; i++) strips[i, 0] = (Symbol)i;
    }

#if UNITY_EDITOR
    internal void ShowSevens()
    {
        Reset();
        for (int i = 0; i < 3; i++) strips[i, 0] = Symbol.Seven;
    }
#endif

    Symbol Next() => (Symbol)random.Next(3);
    static int Steps(int i) => FirstSteps + i * ExtraSteps;
    internal Symbol FinalSymbol(int reel) => strips[reel, IsPlaying ? Steps(reel) : 0];
    static float Stop(int i) => FirstStop + i * StopGap;

    internal bool TryPreview(bool forceSevens = false)
    {
        if (!CanPreview) return false;
        // Interrupt a display without emitting completion or result events.
        if (IsPlaying)
        {
            for (int i = 0; i < 3; i++)
                strips[i, 0] = strips[i, Mathf.RoundToInt(Travel(i))];
            IsPlaying = false;
        }
        if (forceSevens) return TryPlay(Playback.Preview, Symbol.Seven, Symbol.Seven, Symbol.Seven);
        // Eight non-matching pairs prevent accidental triples on losing pulls.
        Symbol left = Next();
        if (random.Next(60) == 0) return TryPlay(Playback.Preview, left, left, left);
        int pair = random.Next(1, 9);
        Symbol middle = (Symbol)(((int)left + pair / 3) % 3);
        Symbol right = (Symbol)(((int)left + pair % 3) % 3);
        return TryPlay(Playback.Preview, left, middle, right);
    }

    internal bool TryPlay(Playback mode, Symbol left, Symbol middle, Symbol right)
    {
        if (IsPlaying || (uint)left > 2 || (uint)middle > 2 || (uint)right > 2) return false;
        for (int i = 0; i < 3; i++)
        {
            for (int j = 1; j < Steps(i); j++) strips[i, j] = Next();
            strips[i, Steps(i)] = i == 0 ? left : i == 1 ? middle : right;
        }
        Mode = mode;
        stopped = 0;
        rolling = mode == Playback.BusinessDisplay;
        elapsed = rolling ? Pull : 0;
        IsPlaying = true;
        PlaybackStarted?.Invoke();
        if (rolling) ReelsStarted?.Invoke();
        else LeverStarted?.Invoke();
        return true;
    }

    internal void Tick(float seconds)
    {
        if (!IsPlaying) return;
        elapsed += seconds * Speed;
        if (!rolling && elapsed >= Pull)
        {
            rolling = true;
            LeverReturning?.Invoke();
            ReelsStarted?.Invoke();
        }
        while (IsPlaying && stopped < 3 && elapsed >= Stop(stopped))
        {
            int i = stopped++;
            ReelStopped?.Invoke(i);
            if (stopped == 3) AllReelsStopped?.Invoke();
        }
        if (!IsPlaying || elapsed < Finish) return;
        for (int i = 0; i < 3; i++) strips[i, 0] = strips[i, Steps(i)];
        IsPlaying = false;
        Finished?.Invoke();
    }

    float Angle()
    {
        if (elapsed < Pull) return Mathf.SmoothStep(0, Degrees, elapsed / Pull);
        float t = elapsed - Pull;
        if (t < Return) return Mathf.SmoothStep(Degrees, -5, t / Return);
        return Mathf.SmoothStep(-5, 0, (t - Return) / LeverBounce);
    }

    // Integrate a trapezoidal speed profile in units of one window height.
    float Travel(int i)
    {
        if (!IsPlaying || elapsed <= Pull) return 0;
        if (i < stopped) return Steps(i);
        float duration = Stop(i) - Pull - Settle;
        float t = elapsed - Pull;
        if (t >= duration)
            return Steps(i) + Mathf.SmoothStep(Overshoot, 0, (t - duration) / Settle);
        float distance = duration - (Accelerate + Brake) * .5f;
        float remaining = duration - t;
        float progress = t < Accelerate ? t * t / (2 * Accelerate) :
            remaining < Brake ? distance - remaining * remaining / (2 * Brake) : t - Accelerate * .5f;
        return (Steps(i) + Overshoot) * progress / distance;
    }

    internal void Draw(bool hover)
    {
        if (Event.current.type != EventType.Repaint) return;
        var art = PixelCasinoSkin.ImguiTexture("SlotCabinet");
        if (!art) return;

        // Keep the fixed bracket. Restore the single column under the ball from the dark rim.
        Blit(art, 0, 0, 129, 138, 0, 0);
        Blit(art, 129, 0, 1, 62, 129, 0);
        Blit(art, 129, 62, 1, 5, 129, 55);
        Blit(art, 129, 67, 1, 11, 129, 67);
        Blit(art, 129, 80, 1, 58, 129, 80);

        for (int i = 0; i < 3; i++)
        {
            float travel = Travel(i);
            int index = Mathf.FloorToInt(travel);
            float offset = (travel - index) * 18;
            int x = 31 + 25 * i;
            // Clip both source and destination at the inner window, preserving its shading.
            Blit(art, x, 54 + offset, 18, 18 - offset, 31 + 25 * (int)strips[i, index], 54);
            if (offset > 0)
            {
                int next = index == Steps(i) ? 0 : index + 1;
                Blit(art, x, 54, 18, offset, 31 + 25 * (int)strips[i, next], 72 - offset);
            }
        }

        Matrix4x4 matrix = GUI.matrix;
        Color tint = GUI.color;
        try
        {
            if (IsPlaying && Mode == Playback.Preview) GUIUtility.RotateAroundPivot(Angle(), Area(129, 79, 0, 0).position);
            Blit(art, 130, 70, 6, 10, 130, 70);
            Blit(art, 129, 78, 1, 2, 129, 78);
            Blit(art, 129, 59, 12, 11, 129, 59);
            if (hover)
            {
                // Follow the stepped silhouette without relying on HDR GUI tint.
                GUI.color = new Color(1, .55f, .42f, .18f);
                for (int row = 0; row < 11; row++)
                {
                    int edge = Math.Min(row, 10 - row);
                    int inset = edge == 0 ? 4 : edge == 1 ? 2 : edge == 2 ? 1 : 0;
                    GUI.DrawTexture(Area(129 + inset, 59 + row, 12 - 2 * inset, 1), Texture2D.whiteTexture);
                }
            }
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = tint;
        }
    }

    static void Blit(Texture2D art, float x, float y, float w, float h, float u, float v)
    {
        GUI.DrawTextureWithTexCoords(Area(x, y, w, h), art,
            new Rect(u / 142, 1 - (v + h) / 138, w / 142, h / 138));
    }
}
