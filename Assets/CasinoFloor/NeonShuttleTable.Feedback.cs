using UnityEngine;
using static CasinoFeedOverlay;

internal sealed partial class NeonShuttleTable
{
    // Unscaled seconds. HitStop tuning range .06 to .12.
    const float Windup = .03f, HitStop = .08f, Release = Windup + HitStop;
    const float ResultAt = .9f, FlashSeconds = .11f, HighlightSeconds = .16f, FlashGain = .95f;
    const int SparkCount = 28, ChipCount = 8, SmokeCount = 9;
    // Fraction of car length, degrees, fraction of track brightness.
    const float Recoil = .21f, TiltDegrees = 4.5f, Dim = .20f;
    // Viewport fractions, seconds, fractional zoom.
    const float ShakeX = .009f, ShakeY = .008f, CrashShakeSeconds = .22f, PunchZoom = .03f;
    const float ImpactGain = .72f, MusicFloor = .28f; // relative to user volume
    const float GroundShakeSeconds = .13f, ClearSeconds = .56f;
    internal bool ShowingCrash => feedback.Hit && feedback.CrashAge < ResultAt;
    float Released => Mathf.Max(0, feedback.CrashAge - Release);
    float MotionAge => Mathf.Min(Windup, feedback.CrashAge) + Released;

    struct Feedback
    {
        internal int Closing, Passed;
        internal float CrashAge, GroundAge, PassAge;
        internal bool Hit;
        internal ViewState ContactState;
    }

    Feedback feedback;
    internal bool HasCrashed => feedback.Hit;

    void BeginSlide(int number)
    {
        feedback.Closing = number;
        float remaining = (float)((NeonShuttleGame.CrossingTicks - game.PhaseTicks)
            * NeonShuttleGame.StepSeconds);
        if (remaining > 0) PlayCue(Cue.Slide);
        if (Motion(number).BeginDrop(remaining))
        {
            OnGround(number);
            GateImpact?.Invoke(number);
        }
    }

    void OnGround(int number)
    {
        feedback.GroundAge = Mathf.Max(0, Motion(number).Age - Motion(number).DropDuration);
        PlayCue(Cue.GateClosed);
        TryCrash();
    }

    void TryCrash()
    {
        if (feedback.Hit || game.Phase != NeonShuttlePhase.Failed || feedback.Closing != game.CurrentGateNumber ||
            Motion(feedback.Closing).Drop < 1) return;
        // Capture before the ledger refresh, even when a single Tick spans several gates.
        feedback.ContactState = new ViewState(this);
        feedback.Hit = true;
        riderFold = 1;
        feedback.CrashAge = 0;
        feedback.Passed = 0;
        StopMotor();
        SetCrashMusic(MusicFloor);
        PlayCue(Cue.Crash);
        PlayCue(Cue.Thump);
    }

    // Integrate only the part of each frame outside the hold.
    float AdvanceFeedback(float dt)
    {
        if (feedback.Hit)
        {
            float old = feedback.CrashAge, previous = MotionAge;
            feedback.CrashAge += dt;
            float now = feedback.CrashAge;
            dt = MotionAge - previous;
            if (old < Release && now >= Release) PlayCue(Cue.Scrape);
            if (old < .5f && now >= .5f) PlayCue(Cue.Stall);
            if (old < ResultAt && now >= ResultAt) PlayCue(Cue.Failure);
            if (old < ResultAt) SetCrashMusic(Mathf.SmoothStep(MusicFloor, 1, (now - .38f) / (ResultAt - .38f)));
        }
        if (feedback.Passed != 0) feedback.PassAge += dt;
        feedback.GroundAge += dt;
        return dt;
    }

    static Vector2 Contact(int gate) => new Vector2(Layout.Gate(gate).x + 12, Layout.Car(gate).y + 36);

    internal Rect DrawnCar(ViewState state)
    {
        Rect car = Layout.Car(state.CarPosition);
        if (!feedback.Hit) return car;
        float t = Released;
        car = Layout.Car(feedback.Closing);
        float kick = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .19f), 3);
        car.x -= Mathf.Round(car.width * Recoil * kick);
        car.y -= Mathf.Round(6 * Mathf.Abs(Mathf.Sin(21 * t)) * Mathf.Clamp01(1 - t / .34f));
        return car;
    }

    static Vector2 Shake(float age, float duration, float amplitude)
    {
        float remaining = 1 - Mathf.Clamp01(age / duration);
        return new Vector2(Mathf.Cos(144 * age), Mathf.Sin(109 * age + .9f)) * (amplitude * remaining * remaining);
    }

    internal Vector2 TrackOffset()
    {
        Vector2 shift = Vector2.zero;
        if (feedback.Closing != 0 && Motion(feedback.Closing).Drop >= 1)
            shift = Shake(feedback.GroundAge, GroundShakeSeconds, 2);
        if (feedback.Hit)
        {
            if (feedback.CrashAge < Release) return Vector2.zero;
            Vector2 wave = Shake(Released, CrashShakeSeconds, 1);
            return new Vector2(wave.x * Layout.Cabinet.width * ShakeX, wave.y * Layout.Cabinet.height * ShakeY);
        }
        return new Vector2(Mathf.Round(Mathf.Clamp(shift.x, -5, 5)), Mathf.Round(Mathf.Clamp(shift.y, -4, 4)));
    }

    // Closed-form motion: no particle allocation, integration drift or gameplay RNG.
    static void Dot(Vector2 at, float size, Color tint)
    {
        Fill(new Rect(Mathf.Round(at.x), Mathf.Round(at.y), size, size), tint);
    }

    void DrawCrash()
    {
        float t = MotionAge + .018f; // seed the first visible burst
        if (!ShowingCrash) return;
        Vector2 origin = Contact(feedback.Closing);
        if (feedback.CrashAge < FlashSeconds)
        {
            float radius = FlashGain * (1 - Mathf.SmoothStep(0, 1, (feedback.CrashAge - Windup) / (FlashSeconds - Windup)));
            Color core = Color.Lerp(Yellow, Color.white, radius);
            for (int ray = 1; ray <= 4; ray++)
            {
                float d = Mathf.Round(ray * Mathf.Lerp(3, 6, t / .048f) * radius);
                Dot(origin - new Vector2(d, d), 3, core);
                Dot(origin + new Vector2(-d, d), 3, core);
                Dot(origin - new Vector2(0, d), 3, core);
            }
            Dot(origin - Vector2.one * 3, 6, Color.white);
        }
        float distance = (1 - Mathf.Exp(-3 * t)) / 3;
        for (int i = 0; i < SparkCount; i++)
        {
            float life = .16f + (i * 13 % 21) * .014f;
            if (t >= life) continue;
            float fade = 1 - t / life;
            Vector2 velocity = new Vector2(45 - ((i * 179 + i * i * 17) % 523), -90 - ((i * 227 + 53) % 490));
            Vector2 p = origin + velocity * distance + Vector2.up * (970 * t * t);
            Color hot = i % 3 == 0 ? Color.white :
                i % 3 == 1 ? Yellow : new Color32(255, 124, 42, 255);
            Color color = Color.Lerp(Midnight, hot, Mathf.Sqrt(fade));
            color.a = Mathf.Min(1, fade * 3);
            if (p.y > origin.y + 24) continue;
            if (i % 4 == 1)
            {
                Color tail = color;
                tail.a *= .5f;
                Dot(p - velocity * (.019f * fade), 2, tail);
            }
            Dot(p, 3 + i % 3, color);
        }
        for (int i = 0; i < ChipCount; i++)
        {
            // Solve first ground crossing, then one damped bounce.
            float v = 105 + i * 83 % 285, g = 930;
            float land = (v + Mathf.Sqrt(v * v + 4 * g * 24)) / (2 * g);
            float after = Mathf.Max(0, t - land);
            float y = t < land ? t * (g * t - v) : 24 + Mathf.Min(0, after * (g * after - .26f * (2 * g * land - v)));
            Vector2 p = origin + new Vector2(-(80 + i * 57 % 240) * (Mathf.Min(t, land) + .32f * Mathf.Min(after, .16f)), y);
            Color metal = i % 3 == 0 ? Color.gray : i % 3 == 1 ? new Color(.8f,.84f,.9f) : new Color(.61f,.42f,.18f);
            metal.a = Mathf.Clamp01((ResultAt - feedback.CrashAge) * 5);
            float angle = (i + Mathf.Min(t, land + .16f) * (15 + i)) * 2;
            Dot(p, 3 + i % 3, metal);
            Dot(p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 3, 3, metal);
        }
        for (int i = 0; i < SmokeCount; i++)
        {
            float u = (Released - .14f - .036f * i) / .48f;
            if (u < 0 || u >= 1) continue;
            float grey = .32f + .13f * (i % 3);
            var smoke = new Color(grey, grey + .03f, grey + .07f, .62f * (1 - u) * Mathf.Clamp01((ResultAt - feedback.CrashAge) * 8));
            Vector2 p = origin - new Vector2(6 + i % 2 * 24 + u * (12 + i * 3), 12 + u * (50 + i * 4));
            Dot(p, 6 + Mathf.Round(10 * u), smoke);
            Dot(p + new Vector2(-4, 3), 7, smoke);
        }
    }

    internal float PassPulse => feedback.Passed == 0 ? 0 :
        Mathf.Sin(Mathf.PI * Mathf.Clamp01(feedback.PassAge / .27f));

    void DrawClear()
    {
        int gate = feedback.Passed;
        float t = feedback.PassAge;
        if (gate == 0 || t >= ClearSeconds) return;
        float fade = 1 - t / ClearSeconds;
        Rect frame = Layout.Gate(gate);
        for (int i = 0; i < 6 + gate * 2; i++)
        {
            float direction = i % 2 == 0 ? -1 : 1;
            Vector2 p = frame.center + new Vector2(direction * (28 + (36 + i * 7) * t),
                (i * 37 % 94) - 47 - t * (80 + i * 5));
            Color tint = i % 3 == 0 ? Cyan : Green;
            tint.a = Mathf.Min(1, fade * 2);
            Dot(p, 2 + i % 3, tint);
        }
        Color text = Green;
        text.a = Mathf.Min(1, fade * 3);
        Label(new Rect(frame.center.x - 64, frame.y + 18 - 24 * t, 128, 30),
            L("通过！", "CLEAR!"), gateHeading, text);
    }
}
