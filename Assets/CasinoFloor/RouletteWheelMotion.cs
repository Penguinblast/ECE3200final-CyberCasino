using System;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class RouletteWheelMotion
{
    const float Step = 1f / 120f;
    const float Arc = 360f / RouletteGame.PocketCount;
    const float PocketRadius = .625f;
    const float CapturePoint = .88f;

    Scene scene;
    PhysicsScene2D physics;
    Rigidbody2D ball, deflectors;
    PhysicsMaterial2D rubber;
    float duration, elapsed, timeDebt, launchSpeed, drift;
    float captureAngle, captureRadius;
    int capturedPocket;
    int? target;
    float speedTrim = 1f;
    float WheelSpeed => speedTrim * Mathf.Lerp(275f, 0f, Mathf.SmoothStep(0f, 1f, Progress));

    internal bool TrimSpeed(float multiplier)
    {
        if (!Running || Progress >= CapturePoint) return false;
        speedTrim = Mathf.Clamp(multiplier, .8f, 1.2f);
        return true;
    }
    float Progress => duration <= 0f ? 0f : Mathf.Clamp01(elapsed / duration);

    internal bool Running { get; private set; }
    internal bool BallVisible { get; private set; }
    internal float WheelAngle { get; private set; }
    internal Vector2 BallPosition { get; private set; }
    internal int? Target => target;
    internal float UntilSteer => Mathf.Max(0f, duration * .17f - elapsed);
    internal float SteerRemaining => Mathf.Max(0f, duration * .61f - elapsed);
    internal bool CanSteer => Running && !target.HasValue && Progress >= .17f && Progress <= .61f;
    internal float SecondsRemaining => Mathf.Max(0f, duration - elapsed);

    internal void ParkBall()
    {
        ClearBall();
        BallPosition = FromAngle(UnityEngine.Random.Range(0f, 360f), .96f);
        BallVisible = true;
    }

    internal void Launch()
    {
        if (Running) return;
        if (!BallVisible) ParkBall();
        EnsurePhysics();
        elapsed = timeDebt = 0;
        speedTrim = 1f;
        target = null;
        ResetTrickSpin();
        capturedPocket = -1;
        duration = UnityEngine.Random.Range(5.35f, 6.85f);
        launchSpeed = UnityEngine.Random.Range(-6.1f, -5.2f);
        drift = UnityEngine.Random.Range(-.32f, .32f);
        ball.simulated = true;
        ball.position = BallPosition;
        ball.velocity = ClockwiseTangent(ball.position.normalized) * launchSpeed;
        deflectors.rotation = -WheelAngle;
        BallPosition = ball.position;
        Running = BallVisible = true;
    }

    internal bool SteerTo(int pocket)
    {
        if (!CanSteer || pocket < 0 || pocket >= RouletteGame.PocketCount) return false;
        target = pocket;
        return true;
    }

    internal int? Update(float dt)
    {
        if (!Running) return null;
        timeDebt += Mathf.Clamp(dt, 0f, .25f);
        while (timeDebt >= Step && Running)
        {
            timeDebt -= Step;
            elapsed = Mathf.Min(duration, elapsed + Step);
            WheelAngle = Mathf.Repeat(WheelAngle + WheelSpeed * Step, 360f);

            if (capturedPocket < 0)
            {
                SimulateBall();
                if (Progress < CapturePoint) continue;
                Capture();
            }

            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CapturePoint, 1f, Progress));
            float targetLocal = capturedPocket * Arc;
            BallPosition = FromAngle(WheelAngle + Mathf.LerpAngle(captureAngle, targetLocal, settle),
                Mathf.Lerp(captureRadius, PocketRadius, settle));
            if (Progress >= 1f)
            {
                Running = false;
                timeDebt = 0f;
                return capturedPocket;
            }
        }
        return null;
    }

    void SimulateBall()
    {
        Vector2 position = ball.position;
        float radius = Mathf.Max(.1f, position.magnitude);
        Vector2 radial = position.sqrMagnitude < .001f ? Vector2.up : position.normalized;
        Vector2 tangent = ClockwiseTangent(radial);

        float inward = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, CapturePoint, Progress));
        float targetRadius = Mathf.Lerp(.97f, PocketRadius + .04f, inward);
        float radialSpeed = Vector2.Dot(ball.velocity, radial);
        float tangentSpeed = Vector2.Dot(ball.velocity, tangent);
        float targetSpeed = Mathf.Lerp(launchSpeed, -.54f + drift,
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, CapturePoint, Progress)));

        // The bowl's slope pulls the ball inward as it slows. A rolling drag and the
        // moving wheel's bumpers account for energy loss and deflections.
        float inwardForce = (targetRadius - radius) * 48f - radialSpeed * 6f - tangentSpeed * tangentSpeed / radius;
        int? aim = target ?? guidedPocket;
        if (aim.HasValue)
        {
            float slip = Mathf.DeltaAngle(AngleOf(position), WheelAngle + aim.Value * Arc) * Mathf.Deg2Rad;
            float guided = Mathf.Clamp(slip * radius * 5.3f + WheelSpeed * Mathf.Deg2Rad * radius, -6.6f, 6.6f);
            targetSpeed = Mathf.Lerp(targetSpeed, guided, Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.48f, .72f, Progress)));
        }

        if(!aim.HasValue)targetSpeed=ApplySectorBias(position,radius,targetSpeed);
        ball.AddForce(radial * inwardForce + tangent * ((targetSpeed - tangentSpeed) * 5.7f));
        deflectors.MoveRotation(-WheelAngle);
        physics.Simulate(Step);
        BallPosition = ball.position;
    }

    void Capture()
    {
        captureAngle = Mathf.Repeat(AngleOf(ball.position) - WheelAngle, 360f);
        captureRadius = ball.position.magnitude;
        capturedPocket = WrapPocket((target ?? guidedPocket ?? PocketAt(AngleOf(ball.position), WheelAngle))+lateOffset);
        ball.simulated = false;
    }

    internal void ClearBall()
    {
        Running = BallVisible = false;
        target = null;
        if (ball) ball.simulated = false;
    }

    internal void Dispose()
    {
        ClearBall();
        if(scene.IsValid()&&scene.isLoaded){
            if(Application.isPlaying)SceneManager.UnloadSceneAsync(scene);
#if UNITY_EDITOR
            else UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);
#endif
        }
        if(rubber){if(Application.isPlaying)UnityEngine.Object.Destroy(rubber);else UnityEngine.Object.DestroyImmediate(rubber);}
    }

    void EnsurePhysics()
    {
        if (ball) return;
        scene = SceneManager.CreateScene("Wheel physics " + Guid.NewGuid().ToString("N"),
            new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physics = scene.GetPhysicsScene2D();
        rubber = new PhysicsMaterial2D("Wheel rubber") { bounciness = .55f, friction = .10f };

        var track = Body("Wheel outer rail").AddComponent<EdgeCollider2D>();
        var points = new Vector2[97];
        for (int i = 0; i < points.Length; i++) points[i] = FromAngle(i * (360f / 96), 1.025f);
        track.points = points;
        track.sharedMaterial = rubber;

        var rotor = Body("Rotating pocket deflectors");
        deflectors = rotor.AddComponent<Rigidbody2D>();
        deflectors.bodyType = RigidbodyType2D.Kinematic;
        for (int i = 0; i < RouletteGame.PocketCount; i++)
        {
            var bumper = rotor.AddComponent<CircleCollider2D>();
            bumper.offset = FromAngle((i + .5f) * Arc, i % 3 == 0 ? .795f : .757f);
            bumper.radius = i % 3 == 0 ? .024f : .014f;
            bumper.sharedMaterial = rubber;
        }

        var rolling = Body("Roulette ball");
        ball = rolling.AddComponent<Rigidbody2D>();
        ball.gravityScale = 0;
        ball.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ball.sleepMode = RigidbodySleepMode2D.NeverSleep;
        var collider = rolling.AddComponent<CircleCollider2D>();
        collider.radius = .022f;
        collider.sharedMaterial = rubber;
    }

    GameObject Body(string name)
    {
        var body = new GameObject(name);
        SceneManager.MoveGameObjectToScene(body, scene);
        return body;
    }

    internal static Vector2 FromAngle(float degrees, float radius)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
    }

    internal static float AngleOf(Vector2 position) =>
        Mathf.Atan2(position.x, position.y) * Mathf.Rad2Deg;

    internal static int PocketAt(float worldAngle, float wheelAngle) =>
        Mathf.RoundToInt(Mathf.Repeat(worldAngle - wheelAngle, 360f) / Arc) % RouletteGame.PocketCount;

    static Vector2 ClockwiseTangent(Vector2 radial) => new Vector2(radial.y, -radial.x);
}
