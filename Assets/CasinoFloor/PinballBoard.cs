using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal enum PinballSkill { Deflector, Magnet }
internal enum PinballSide { Left = -1, Right = 1 }
internal enum PinballFault { None, Stalled, Timeout, OutOfBounds }

internal sealed class PinballBoard : IDisposable
{
    // A wider, left-shifted center slot compensates for the playfield's left bias.
    static readonly float[] SlotEdges = { -3.30f, -2.495f, -1.69f, .59f, 1.945f, 3.30f };
    internal const float BallRadius = .145f;
    internal static readonly Rect VisibleBounds = new Rect(-3.48f, -5.2f, 6.96f, 10.4f);
    internal static readonly Vector2 LaunchPosition = new Vector2(2.99f, 4.37f);
    const float MaxFlight = 10f;
    const float StallSeconds = .9f;
    const float SkillTimeEpsilon = .00001f;
    const float MagnetAcceleration = 6.5f;
    internal const float DeflectorSeconds = .9f;
    internal const float MagnetSeconds = .5f;

    readonly Scene scene;
    readonly PhysicsScene2D physics;
    readonly GameObject root;
    readonly PhysicsMaterial2D material;
    readonly Rigidbody2D ball;
    readonly BoxCollider2D deflector;
    readonly List<BoxCollider2D> rails = new List<BoxCollider2D>();
    readonly List<CircleCollider2D> pins = new List<CircleCollider2D>();
    float elapsed, stalled;

    internal IReadOnlyList<BoxCollider2D> Rails => rails;
    internal IReadOnlyList<CircleCollider2D> Pins => pins;
    internal Vector2 BallPosition => ball.position;
    internal Vector2 BallVelocity => ball.velocity;
    internal int? LandedSlot { get; private set; }
    internal PinballFault Fault { get; private set; }
    internal bool Faulted => Fault != PinballFault.None;
    internal (PinballSkill Skill, PinballSide Side)? ActiveSkill { get; private set; }
    internal float SkillSecondsRemaining { get; private set; }
    internal BoxCollider2D Deflector => deflector;

    internal PinballBoard() : this(null) { }

    internal PinballBoard(Action<Collision2D> onImpact)
    {
        scene = SceneManager.CreateScene("Pinball " + Guid.NewGuid().ToString("N"),
            new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physics = scene.GetPhysicsScene2D();
        root = new GameObject("Pinball playfield");
        SceneManager.MoveGameObjectToScene(root, scene);
        material = new PhysicsMaterial2D("Pinball") { friction = .08f, bounciness = .55f };

        AddRail(new Vector2(-3.36f, -5.18f), new Vector2(-3.36f, 5f), .12f);
        AddRail(new Vector2(3.36f, -5.18f), new Vector2(3.36f, 5f), .12f);
        AddRail(new Vector2(-3.42f, 5f), new Vector2(3.42f, 5f), .12f);
        AddRail(new Vector2(1.63f, 4.35f), new Vector2(3.36f, 4.96f), .13f);
        AddRail(new Vector2(1.87f, 3.72f), new Vector2(3.36f, 4.23f), .13f);

        for (int row = 0; row < 6; row++)
        {
            int count = row % 2 == 0 ? 6 : 5;
            for (int pin = 0; pin < count; pin++)
                AddPin(new Vector2((pin - (count - 1) * .5f) * 1.04f, 2.95f - row * 1.11f), .16f);
        }

        deflector = CreateBody("Deflector", new Vector2(0, -.98f)).AddComponent<BoxCollider2D>();
        deflector.size = new Vector2(1.65f, .12f);
        deflector.sharedMaterial = material;
        deflector.enabled = false;

        for (int slot = 1; slot <= PinballGame.SlotCount; slot++)
        {
            float center = SlotCenter(slot);
            if (slot < PinballGame.SlotCount)
            {
                float boundary = SlotRightEdge(slot);
                AddRail(new Vector2(boundary, -5.18f), new Vector2(boundary, -3.62f), .12f);
                AddPin(new Vector2(boundary, -3.62f), .06f);
            }

            var sensor = CreateBody("Slot " + slot, new Vector2(center, -4.83f)).AddComponent<BoxCollider2D>();
            // At the widest horizontal reach of the ball, two adjacent triggers still cannot overlap it.
            sensor.size = new Vector2(SlotWidth(slot) - 2 * BallRadius - .06f, .56f);
            sensor.isTrigger = true;
            sensor.gameObject.AddComponent<PinballSlotSensor>().Initialize(slot, OnSlotEntered);
        }

        GameObject marble = CreateBody("Marble", LaunchPosition);
        ball = marble.AddComponent<Rigidbody2D>();
        ball.gravityScale = .8f;
        ball.drag = .03f;
        ball.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ball.simulated = false;
        var ballCollider = marble.AddComponent<CircleCollider2D>();
        ballCollider.radius = BallRadius;
        ballCollider.sharedMaterial = material;
        if (onImpact != null) marble.AddComponent<PinballBallContact>().OnImpact = onImpact;
    }

    internal static float SlotRightEdge(int slot) => SlotEdges[slot];
    internal static float SlotWidth(int slot) => SlotRightEdge(slot) - SlotEdges[slot - 1];
    internal static float SlotCenter(int slot) => (SlotEdges[slot - 1] + SlotRightEdge(slot)) * .5f;

    internal void Launch(float strength)
    {
        ClearSkill();
        elapsed = stalled = 0f;
        LandedSlot = null;
        Fault = PinballFault.None;
        ball.simulated = true;
        ball.position = LaunchPosition;
        ball.angularVelocity = 0f;
        ball.velocity = new Vector2(Mathf.Lerp(-4.3f, -9f, strength), -2.3f);
    }

    internal void StartSkill(PinballSkill skill, PinballSide side)
    {
        ActiveSkill = (skill, side);
        SkillSecondsRemaining = skill == PinballSkill.Deflector ? DeflectorSeconds : MagnetSeconds;
        if (skill == PinballSkill.Deflector)
        {
            deflector.transform.localRotation = Quaternion.Euler(0, 0, -(int)side * 30f);
            deflector.enabled = true;
        }
    }

    internal void Step(float seconds)
    {
        if (!ball.simulated) return;
        SimulateFlight(seconds);
        if (LandedSlot.HasValue)
        {
            StopBall();
            return;
        }

        elapsed += seconds;
        stalled = ball.velocity.sqrMagnitude < .0144f ? stalled + seconds : 0f;
        if (!VisibleBounds.Contains(ball.position)) Fault = PinballFault.OutOfBounds;
        else if (stalled >= StallSeconds) Fault = PinballFault.Stalled;
        else if (elapsed >= MaxFlight) Fault = PinballFault.Timeout;
        else return;
        StopBall();
    }

    void SimulateFlight(float seconds)
    {
        if (!ActiveSkill.HasValue)
        {
            physics.Simulate(seconds);
            return;
        }

        var (skill, side) = ActiveSkill.Value;
        float activeSeconds = Mathf.Min(seconds, SkillSecondsRemaining);
        if (skill == PinballSkill.Magnet)
            ball.AddForce(Vector2.right * ((int)side * MagnetAcceleration * ball.mass));
        physics.Simulate(activeSeconds);
        SkillSecondsRemaining -= activeSeconds;
        if (SkillSecondsRemaining <= SkillTimeEpsilon) ClearSkill();

        // The last step can outlast the effect if the fixed timestep is changed.
        float unassistedSeconds = seconds - activeSeconds;
        if (!LandedSlot.HasValue && unassistedSeconds > SkillTimeEpsilon) physics.Simulate(unassistedSeconds);
    }

    internal void StopBall()
    {
        ball.simulated = false;
        ClearSkill();
    }

    void ClearSkill()
    {
        ActiveSkill = null;
        SkillSecondsRemaining = 0f;
        deflector.enabled = false;
    }

    void OnSlotEntered(int slot, Collider2D other)
    {
        if (!LandedSlot.HasValue && ball.simulated && other.attachedRigidbody == ball) LandedSlot = slot;
    }

    GameObject CreateBody(string name, Vector2 position)
    {
        var body = new GameObject(name);
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = position;
        return body;
    }

    void AddRail(Vector2 from, Vector2 to, float width)
    {
        Vector2 axis = to - from;
        GameObject body = CreateBody("Rail", (from + to) * .5f);
        body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
        var collider = body.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(axis.magnitude, width);
        collider.sharedMaterial = material;
        rails.Add(collider);
    }

    void AddPin(Vector2 position, float radius)
    {
        var collider = CreateBody("Pin", position).AddComponent<CircleCollider2D>();
        collider.radius = radius;
        collider.sharedMaterial = material;
        pins.Add(collider);
    }

    public void Dispose()
    {
        if (root) root.SetActive(false);
        if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        UnityEngine.Object.Destroy(material);
    }
}
