using UnityEngine;

internal sealed partial class NeonShuttleTable
{
    const string DriveAtlas = "NeonShuttleDrive";
    const float LaunchDuration = .32f;
    float DriveClock => (float)citySeconds;
    bool Driving => !feedback.Hit && State.Phase == NeonShuttlePhase.Running;
    float Charge => State.Phase == NeonShuttlePhase.Preparing
        ? (float)State.PhaseTicks / NeonShuttleGame.PreparationTicks : 0;
    float Launch => State.Phase == NeonShuttlePhase.Running
        ? Mathf.Clamp01(1 - (float)(State.PhaseTicks * NeonShuttleGame.StepSeconds) / LaunchDuration) : 0;
    // Carry the running intensity through the first clear frame, then ease back to idle.
    float Boost => feedback.Passed == 0 || feedback.Hit || State.Phase == NeonShuttlePhase.Voided ? 0 :
        Mathf.Max(.62f * Mathf.Clamp01(1 - feedback.PassAge / .15f), PassPulse);
    float SpeedGlow => Driving ? Mathf.Lerp(CruiseGlow, 1, Launch) : feedback.Hit
        ? .6f * Mathf.Clamp01(1 - MotionAge / .08f) : Boost;

    // All sprite coordinates are top-origin atlas pixels, at the cabinet's 3x density.
    static void DrivePart(float x, float y, int u, int v, int w, int h, float alpha = 1)
    {
        if (alpha <= 0) return;
        Color previous = GUI.color;
        GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * alpha);
        PixelCasinoSkin.DrawCell(new Rect(Mathf.Round(x), Mathf.Round(y), w * 3, h * 3),
            DriveAtlas, new RectInt(u, v, w, h));
        GUI.color = previous;
    }

    void DrawSpeedLines(Rect world)
    {
        float power = SpeedGlow;
        if (power <= 0) return;
        // Above the gate housings and below the tires, behind all interactive art.
        for (int i = 0; i < SpeedLineCount; i++)
        {
            float t = Mathf.Repeat(DriveClock * (2 + i % 4) + i * .327f, 1);
            float alpha = Mathf.Clamp01(power * (SpeedLineCount + 2) - i) * Mathf.Sin(t * Mathf.PI);
            int length = Mathf.RoundToInt((12 + i % 5 * 4) * power);
            if (length < 1 || alpha <= 0) continue;
            float x = world.x + (i % 2 == 0 ? 0 : world.width - 294) + (1 - t) * 208;
            float y = i % 3 == 0 ? 235 + i * 3 : 410 + i * 3;
            DrivePart(x, y, 32 - length, 108, length, 1, alpha * power * .58f);
        }
    }

    void DrawVehicle(Rect car, float travel)
    {
        float clock = DriveClock;
        float speed = SpeedGlow, boost = Boost, launch = Launch;
        bool hit = feedback.Hit;
        float age = MotionAge;
        float flicker = hit ? (.45f + .32f * Mathf.Cos(Released * 57)) *
            Mathf.SmoothStep(1, .12f, (age - .38f) / .29f) : 1;
        float x = car.x, y = car.y;
        DrivePart(x - 15, y + 39, 0, 20, 48, 8);
        DrivePart(x - 15, y + 54, 0, 28, 48, 10, flicker * (.42f + .55f * speed));

        if (launch > 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = (1 - launch) - .09f * i;
                if (t < 0 || t >= 1) continue;
                DrivePart(x + 12 - t * (24 + i * 14),
                    y + (34 - t * 20) - i * 4,
                    (int)(t * 4) * 12, 93, 12, 12, (1 - t) * .72f);
            }
        }

        Matrix4x4 previous = GUI.matrix;
        float tilt = hit ? TiltDegrees * Mathf.Cos(Released * 30) * Mathf.Pow(Mathf.Clamp01(1 - Released / .28f), 2)
            : -2.6f * Mathf.Sin(launch * Mathf.PI);
        if (tilt != 0)
        {
            Vector3 pivot = hit ? car.center : new Vector2(x + 24, y + 51);
            GUI.matrix = previous * Matrix4x4.Translate(pivot) *
                Matrix4x4.Rotate(Quaternion.Euler(0, 0, tilt)) * Matrix4x4.Translate(-pivot);
        }

        float bob = hit ? 0 : Mathf.Round(Mathf.Sin(clock * (Driving ? 33 : 5)) * .76f +
            Charge * Mathf.Sin(clock * 67) * 1.1f);
        float body = y + bob;
        if (Driving || boost > 0 || (hit && speed > 0))
        {
            int frame = (int)(clock * 24) % 8;
            int width = Mathf.Clamp(Mathf.RoundToInt(CruiseFlamePixels + 3 * Mathf.Max(launch, boost) +
                2 * Mathf.Sin(clock * 37)), 1, 24);
            if (hit) width = Mathf.Max(1, Mathf.RoundToInt(width * speed));
            DrivePart(x - width * 3 + 3, body + 27, frame % 4 * 24 + 24 - width,
                70 + frame / 4 * 10, width, 10, Driving ? 1 : hit ? speed : boost);
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(clock * 5 + i * .25f, 1);
                float px = x - width * 2 - t * 34;
                Dot(new Vector2(px, body + 42 + (i - 2) * 4), 3, new Color(.36f, .84f, 1, speed * (1 - t)));
            }
        }
        DrivePart(x, body, 0, 0, 38, 17);
        DrivePart(x, body, 0, 40, 38, 17, hit ? Mathf.Clamp01((HighlightSeconds - feedback.CrashAge) / .06f) : boost * .66f);
        // Three spokes repeat every third turn. Recoil is not forward travel.
        if (hit) travel = Contact(feedback.Closing).x - TrackStart;
        int wheel = Mathf.FloorToInt(Mathf.Max(0, travel) * 18 / (21 * Mathf.PI)) % 6;
        DrivePart(x + 12, y + 33, wheel * 9, 60, 9, 9);
        DrivePart(x + 75, y + 33, wheel * 9, 60, 9, 9);
        DrivePart(x + 108, body + 24, 56, 2, 16, 9, flicker * (.50f + speed * .44f));
        int tail = 4 + Mathf.RoundToInt(15 * speed);
        DrivePart(x + 9 - tail * 3, body + 27, 71 - tail, 16, tail, 5,
            (hit ? speed : flicker) * (.73f + .24f * Mathf.Sin(clock * 3)));
        DrivePart(x - 9, body + 33, 56, 26, 8, 7, hit ? 0 : Mathf.Max(Charge, speed));
        GUI.matrix = previous;
    }
}

