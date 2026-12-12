using UnityEngine;
using static CasinoFeedOverlay;

internal sealed partial class NeonShuttleTable
{
    const float CrashShakeSeconds = .21f, GroundShakeSeconds = .13f;
    const float ClearSeconds = .56f, TailStart = .17f;
    const int SparkCount = 18;

    struct Feedback
    {
        internal int Closing, Passed;
        internal float Approach, Travel, CrashAge, GroundAge, PassAge;
        internal bool Hit;
    }

    Feedback feedback;
    internal bool HasCrashed => feedback.Hit;

    void BeginSlide(int number)
    {
        feedback.Closing = number;
        feedback.Approach = (float)game.PhaseTicks / NeonShuttleGame.CrossingTicks;
        // A late close can finish after settlement. Only the drawn car bridges that interval.
        feedback.Travel = Mathf.Max(DropSeconds, (float)((NeonShuttleGame.CrossingTicks - game.PhaseTicks)
            * NeonShuttleGame.StepSeconds));
        PlayCue(Cue.Slide);
    }

    void OnGround(int number)
    {
        feedback.GroundAge = Mathf.Max(0, Motion(number).Age - DropSeconds);
        PlayCue(Cue.GateClosed);
        TryCrash();
    }

    void TryCrash()
    {
        if (feedback.Hit || game.Phase != NeonShuttlePhase.Failed || feedback.Closing == 0) return;
        float elapsed = Motion(feedback.Closing).Age - feedback.Travel;
        if (elapsed < -.00001f) return;
        feedback.Hit = true;
        feedback.CrashAge = Mathf.Max(0, elapsed);
        PlayCue(Cue.Crash);
        if (feedback.CrashAge >= TailStart) PlayCue(Cue.Failure);
    }

    void AdvanceFeedback(float dt)
    {
        if (feedback.Passed != 0) feedback.PassAge += dt;
        feedback.GroundAge += dt;
        if (!feedback.Hit) return;
        bool beforeTail = feedback.CrashAge < TailStart;
        feedback.CrashAge += dt;
        if (beforeTail && feedback.CrashAge >= TailStart) PlayCue(Cue.Failure);
    }

    static Vector2 Contact(int gate) => new Vector2(Layout.Gate(gate).x + 12, Layout.Car(gate).y + 36);

    internal Rect DrawnCar(ViewState state)
    {
        Rect car = Layout.Car(state.CarPosition);
        if (feedback.Closing == 0) return car;
        int gate = feedback.Closing;
        float progress = Mathf.Clamp01(Motion(gate).Age / feedback.Travel);
        car.x = Mathf.Lerp(Layout.Car(gate - 1 + feedback.Approach).x, Contact(gate).x - car.width, progress);
        if (!feedback.Hit) return car;
        float t = feedback.CrashAge;
        float kick = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .095f), 3);
        float tremor = Mathf.Clamp01(1 - t / .19f);
        car.x -= Mathf.Round(kick * (10 + 9 * tremor + 2 * tremor * Mathf.Sin(147 * t)));
        car.y += Mathf.Round(3 * tremor * Mathf.Sin(117 * t));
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
        if (feedback.Closing != 0 && Motion(feedback.Closing).Age >= DropSeconds)
            shift = Shake(feedback.GroundAge, GroundShakeSeconds, 2);
        if (feedback.Hit) shift += Shake(feedback.CrashAge, CrashShakeSeconds, 5);
        return new Vector2(Mathf.Round(Mathf.Clamp(shift.x, -5, 5)), Mathf.Round(Mathf.Clamp(shift.y, -4, 4)));
    }

    // Closed-form motion: no particle allocation, integration drift or gameplay RNG.
    static void Dot(Vector2 at, float size, Color tint)
    {
        Fill(new Rect(Mathf.Round(at.x), Mathf.Round(at.y), size, size), tint);
    }

    void DrawCrash()
    {
        float t = feedback.CrashAge;
        if (!feedback.Hit || t >= .46f) return;
        Vector2 origin = Contact(feedback.Closing);
        if (t < .08f)
        {
            float radius = 1 - t / .08f;
            Color core = Color.Lerp(Yellow, Color.white, radius);
            for (int ray = 1; ray <= 4; ray++)
            {
                float d = Mathf.Round(ray * 3 * radius);
                Dot(origin - new Vector2(d, d), 3, core);
                Dot(origin + new Vector2(-d, d), 3, core);
                Dot(origin - new Vector2(0, d), 3, core);
            }
            Dot(origin - Vector2.one * 3, 6, Color.white);
        }
        float distance = (1 - Mathf.Exp(-3 * t)) / 3;
        for (int i = 0; i < SparkCount + 3; i++)
        {
            bool chip = i >= SparkCount;
            float life = .16f + (i * 13 % 21) * .014f;
            if (t >= life) continue;
            float fade = 1 - t / life;
            Vector2 velocity = new Vector2(45 - ((i * 179 + i * i * 17) % 523), -90 - ((i * 227 + 53) % 490));
            Vector2 p = origin + velocity * distance + Vector2.up * ((chip ? 950 : 590) * t * t);
            Color hot = chip ? new Color32(155, 163, 176, 255) : i % 3 == 0 ? Color.white :
                i % 3 == 1 ? Yellow : new Color32(255, 124, 42, 255);
            Color color = Color.Lerp(Midnight, hot, Mathf.Sqrt(fade));
            color.a = Mathf.Min(1, fade * 3);
            if (!chip && i % 4 == 1)
            {
                Color tail = color;
                tail.a *= .5f;
                Dot(p - velocity * (.019f * fade), 2, tail);
            }
            Dot(p, chip ? 4 : 3 + i % 3, color);
        }
        for (int i = 0; i < 4; i++)
        {
            float u = (t - .035f * i) / .35f;
            if (u < 0 || u >= 1) continue;
            var smoke = new Color(.58f, .63f, .7f, .4f * (1 - u));
            Vector2 p = origin - new Vector2(5 + u * (18 + i * 8), u * (46 + i * 9));
            Dot(p, 5 + Mathf.Round(6 * u), smoke);
            Dot(p + new Vector2(-3, 2), 5, smoke);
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
