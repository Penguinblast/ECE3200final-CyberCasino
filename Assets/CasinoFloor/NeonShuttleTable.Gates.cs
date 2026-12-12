using System;
using UnityEngine;

internal sealed partial class NeonShuttleTable
{
    const float DropSeconds = .16f;
    const float BounceSeconds = .08f;
    const float BounceHeight = .055f;
    const float SweepSeconds = .24f;
    const float DelayFlashSeconds = .56f;
    const float LockFlashSeconds = .30f;

    internal enum Signal { Idle, Warning, Stop, Go }
    internal sealed class GateMotion
    {
        internal GateState State { get; private set; }
        internal Signal Lamp { get; private set; }
        internal float Age { get; private set; }
        internal float DelayLeft { get; private set; }
        internal bool ForcedClose { get; private set; }
        internal float LockAge { get; private set; }
        internal float DropDuration { get; private set; } = DropSeconds;
        internal float Drop => State == GateState.Closed
            ? DropDuration > 0 ? Mathf.Clamp01(Age / DropDuration) : 1
            : 0;
        internal float Bounce => State == GateState.Closed ? Mathf.Clamp01((Age - DropDuration) / BounceSeconds) : 0;
        internal float Open => 1 - Drop * Drop + BounceHeight * 4 * Bounce * (1 - Bounce);
        internal float Sweep => Lamp == Signal.Go ? Mathf.Clamp01(Age / SweepSeconds) : 0;
        internal float Pulse => ForcedClose && State == GateState.Open
            ? .68f + .32f * Mathf.Cos(27 * LockAge + 28 * Mathf.Max(0, Age - .52f))
            : Lamp == Signal.Warning ? (.7f + .3f * Mathf.Cos(Age * 27))
            : Lamp == Signal.Idle ? (.48f + .18f * Mathf.Sin(Age * 3)) : 1;
        internal int Arc => DelayLeft > 0 ? (int)(DelayLeft * 25) % 3 : -1;

        internal void Reset()
        {
            State = GateState.Waiting;
            Lamp = Signal.Idle;
            Age = DelayLeft = 0;
            ClearForceClose();
        }

        internal void Delay() => DelayLeft = DelayFlashSeconds;

        internal void LockClose()
        {
            ForcedClose = true;
            LockAge = 0;
        }

        internal void ClearForceClose()
        {
            ForcedClose = false;
            LockAge = 0;
        }

        internal void Set(GateState state, bool approaching)
        {
            Signal lamp = state == GateState.Closed ? Signal.Stop : state == GateState.Cleared ? Signal.Go
                : approaching ? Signal.Warning : Signal.Idle;
            if (lamp != Lamp || State != state) Age = 0;
            State = state;
            Lamp = lamp;
        }

        internal bool BeginDrop(float secondsToContact)
        {
            DropDuration = Mathf.Clamp(secondsToContact, 0, DropSeconds);
            return DropDuration == 0;
        }

        internal bool Advance(float dt)
        {
            bool beforeContact = State == GateState.Closed && Age < DropDuration;
            Age += dt;
            if (beforeContact && Age + 1e-6f >= DropDuration) Age = Mathf.Max(Age, DropDuration);
            DelayLeft = Mathf.Max(0, DelayLeft - dt);
            if (ForcedClose) LockAge += dt;
            return beforeContact && Age >= DropDuration;
        }
    }

    readonly GateMotion[] motions = Array.ConvertAll(new int[NeonShuttleGame.GateCount], _ => new GateMotion());
    internal GateMotion Motion(int number) => motions[number - 1];
    // One-based gate number, emitted once on first metal contact, never on rebound.
    internal event Action<int> GateImpact;

    void AdvanceGates(float dt)
    {
        dt = AdvanceFeedback(dt);
        citySeconds += dt;
        for (int i = 0; i < motions.Length; i++)
        {
            if (!motions[i].Advance(dt)) continue;
            OnGround(i + 1);
            GateImpact?.Invoke(i + 1);
        }
    }

    // Shared point-sampled atlas. Each 24 x 46 cell is a separate mechanical part or light mask.
    enum Part { Frame, Door, Housing, Edge, Crown, Rails, Lamp, ArcA, ArcB, ArcC, Count }
    static Texture2D gateParts;
    static readonly Color Yellow = new Color32(255, 204, 73, 255);
    static readonly Color Red = new Color32(255, 73, 79, 255);
    static readonly Color Green = new Color32(89, 255, 171, 255);
    static readonly Color Violet = new Color32(165, 109, 255, 255);
    static readonly Color Cyan = new Color32(88, 236, 255, 255);

    static Texture2D MakeGateParts()
    {
        const int w = 24, h = 46, width = w * (int)Part.Count;
        var pixels = new Color32[width * h];
        Color32 dark = new Color32(15, 17, 28, 255), iron = new Color32(54, 59, 80, 255),
            steel = new Color32(97, 111, 133, 255), silver = new Color32(178, 193, 198, 255),
            brass = new Color32(189, 122, 68, 255), white = Color.white;
        Part part = Part.Frame;
        void Paint(int x, int y, int dx, int dy, Color32 color)
        {
            for (int row = y; row < y + dy; row++)
            for (int col = x; col < x + dx; col++)
                pixels[(h - 1 - row) * width + (int)part * w + col] = color;
        }
        for (int side = 0; side < 2; side++)
        {
            int x = side * 19;
            Paint(x, 5, 5, 40, dark);
            Paint(x + 1, 7, 3, 36, iron);
            Paint(x + 2, 12, 1, 29, steel);
            for (int y = 14; y < 41; y += 9)
            {
                Paint(x, y, 5, 3, dark);
                Paint(x + 1, y, 3, 1, silver);
                Paint(x + 1, y + 1, 3, 1, brass);
            }
            Paint(x, 41, 5, 4, steel);
            Paint(x + 1, 42, 3, 2, iron);
        }
        Paint(0, 44, 24, 2, dark);
        Paint(3, 44, 18, 1, silver);
        part = Part.Door;
        Paint(4, 10, 16, 34, dark);
        for (int y = 10; y < 39; y += 4)
        {
            Paint(5, y, 14, 3, iron);
            Paint(5, y, 14, 1, steel);
            Paint(6, y + 1, 1, 1, silver);
            Paint(17, y + 1, 1, 1, silver);
            Paint(10, y + 2, 4, 1, dark);
        }
        for (int y = 38; y < 42; y++)
        for (int x = 5; x < 19; x++)
            Paint(x, y, 1, 1, (x + y) % 6 < 3 ? Yellow : dark);
        Paint(4, 42, 16, 1, silver);
        Paint(5, 43, 14, 1, steel);
        part = Part.Housing;
        Paint(2, 0, 20, 12, dark);
        Paint(0, 3, 24, 7, dark);
        Paint(1, 3, 22, 6, steel);
        Paint(3, 1, 18, 9, iron);
        Paint(4, 1, 16, 1, silver);
        Paint(4, 3, 16, 6, dark);
        Paint(4, 10, 16, 1, brass);
        for (int x = 1; x <= 21; x += 20)
        for (int y = 4; y <= 8; y += 2) Paint(x, y, 2, 1, dark);
        for (int i = 0; i < 3; i++) Paint(6 + i * 5, 4, 3, 3, iron);
        part = Part.Lamp;
        Paint(6, 4, 3, 3, white);
        part = Part.Edge;
        Paint(5, 41, 14, 1, white);
        part = Part.Crown;
        Paint(4, 2, 16, 1, white);
        part = Part.Rails;
        for (int y = 11; y < 41; y++)
            if (y % 9 != 6) { Paint(1, y, 1, 1, white); Paint(22, y, 1, 1, white); }
        for (int frame = 0; frame < 3; frame++)
        {
            part = (Part)((int)Part.ArcA + frame);
            for (int y = 12; y < 40; y++)
            {
                int offset = (y + frame * 3) % 8;
                int x = 2 + (offset < 5 ? offset : 8 - offset);
                Paint(x, y, 2, 1, offset == 4 ? Violet : Cyan);
                Paint(22 - x, y, 2, 1, offset == 0 ? Cyan : Violet);
            }
        }
        var atlas = new Texture2D(width, h, TextureFormat.RGBA32, false)
        {
            name = "Shuttle gate parts", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        atlas.SetPixels32(pixels);
        atlas.Apply(false, true);
        return atlas;
    }

    static void DrawGate(Rect bounds, GateMotion motion)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!gateParts) gateParts = MakeGateParts();
        Color previous = GUI.color;
        void DrawPart(Part part, Color tint, int top = 0, int bottom = 46, int dx = 0, int dy = 0)
        {
            if (bottom <= top) return;
            GUI.color = previous * tint;
            GUI.DrawTextureWithTexCoords(new Rect(bounds.x + dx * 3, bounds.y + (top + dy) * 3,
                bounds.width, (bottom - top) * 3),
                gateParts, new Rect((float)part / (int)Part.Count, (46 - bottom) / 46f,
                    1f / (int)Part.Count, (bottom - top) / 46f));
        }

        try
        {
            bool stop = motion.Lamp == Signal.Stop;
            bool go = motion.Lamp == Signal.Go;
            bool idle = motion.Lamp == Signal.Idle;
            int arc = motion.Arc;
            Color signal = stop || motion.ForcedClose ? Red : go ? Green : Yellow;
            Color light = Color.Lerp(Midnight, signal, motion.Pulse);
            Color trim = arc >= 0 ? (arc == 1 ? Violet : Cyan) : light;
            DrawPart(Part.Frame, Color.white);
            // Feed slats out from behind the head. The lower shoe always moves with the door.
            int lift = Mathf.RoundToInt(29 * motion.Open) - (arc == 1 && !stop && !go ? 2 : 0);
            DrawPart(Part.Door, Color.white, 11 + lift, 44, dy: -lift);
            DrawPart(Part.Edge, trim, 41, 42, dy: -lift);
            float lockFlash = motion.ForcedClose ? Mathf.Clamp01(motion.LockAge / LockFlashSeconds) : 1;
            int latch = Mathf.RoundToInt(Mathf.Sin(lockFlash * Mathf.PI));
            DrawPart(Part.Housing, Color.white, dy: latch);
            DrawPart(Part.Crown, trim, dy: latch);
            int litRail = go ? 11 + Mathf.RoundToInt(30 * motion.Sweep) : 41;
            if (motion.ForcedClose && !stop) litRail = 11 + Mathf.RoundToInt(30 * lockFlash);
            DrawPart(Part.Rails, idle && arc < 0 ? Color.Lerp(Midnight, trim, .25f) : trim, 11, litRail);
            DrawPart(Part.Lamp, light, dx: stop || motion.ForcedClose ? 0 : go ? 10 : 5, dy: latch);
            if (arc >= 0) DrawPart((Part)((int)Part.ArcA + arc), Color.white);
            if (motion.ForcedClose) DrawForceLock(bounds, motion, light, lockFlash);
        }
        finally { GUI.color = previous; }
    }

    static void DrawForceLock(Rect bounds, GateMotion motion, Color light, float flash)
    {
        Vector2 crown = new Vector2(bounds.center.x, bounds.y - 13);
        PixelLock(crown, Red);
        if (motion.State == GateState.Closed) return;

        float arrowTravel = Mathf.Repeat(motion.LockAge * 3f, 1f);
        PixelArrow(new Vector2(bounds.center.x, bounds.y + 39 + 32 * arrowTravel), light, down: true);
        var reflection = new Color(Red.r, Red.g, Red.b, .23f * motion.Pulse);
        CasinoFeedOverlay.Fill(new Rect(bounds.x - 9, bounds.yMax + 2, bounds.width + 18, 3), reflection);

        if (flash >= 1) return;
        for (int i = 0; i < 9; i++)
        {
            float y = bounds.y - 3 + i * 6 + flash * 14;
            float x = bounds.center.x + ((i * 11 + (int)(flash * 21)) % 7 - 3) * 3;
            Color spark = i % 3 == 0 ? Paper : Red;
            spark.a = 1 - flash;
            Dot(new Vector2(x, y), 3, spark);
        }
    }

    static void PixelLock(Vector2 center, Color color)
    {
        CasinoFeedOverlay.Fill(new Rect(center.x - 8, center.y - 8, 16, 16), Midnight);
        CasinoFeedOverlay.Fill(new Rect(center.x - 4, center.y - 6, 8, 2), color);
        CasinoFeedOverlay.Fill(new Rect(center.x - 5, center.y - 4, 2, 5), color);
        CasinoFeedOverlay.Fill(new Rect(center.x + 3, center.y - 4, 2, 5), color);
        CasinoFeedOverlay.Fill(new Rect(center.x - 6, center.y, 12, 6), color);
        CasinoFeedOverlay.Fill(new Rect(center.x - 1, center.y + 1, 2, 3), Midnight);
    }

    static void PixelArrow(Vector2 center, Color color, bool down)
    {
        int direction = down ? 1 : -1;
        CasinoFeedOverlay.Fill(new Rect(center.x - 2, center.y - 7, 4, 14), color);
        for (int row = 0; row < 3; row++)
        {
            int width = 16 - row * 4;
            CasinoFeedOverlay.Fill(new Rect(center.x - width / 2, center.y + row * 2 * direction, width, 2), color);
        }
    }
}
