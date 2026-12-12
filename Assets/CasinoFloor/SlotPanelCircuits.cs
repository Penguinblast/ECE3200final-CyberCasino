using System;
using UnityEngine;
using Control = SlotPanelFeedback.Control;
using Snapshot = SlotPanelFeedback.Snapshot;

// Coordinates are top-left texels of the original SlotCabinetRear, shared by
// the background and overlay. The two right leads clear the skill descriptions.
internal sealed class SlotPanelCircuits
{
    const float Width = 475, Height = 492, XScale = Width / 252, YScale = Height / 244;
    const float Warmup = .08f, Travel = .39f, Contact = .20f, PreviewFade = .14f;
    const float Head = 5, Tail = 13, Powered = .42f, PreviewPower = .22f;
    const int InputY = 156, TerminalY = 124, DividerY = 137;
    internal static Rect Panel(float rearY) => new Rect(478, rearY, Width, Height);
    internal static Rect Area(Rect panel, int x, int y, int w, int h) =>
        new Rect(panel.x + x * XScale, panel.y + y * YScale, w * XScale, h * YScale);

    // One horizontal span per source scanline. The staircase in the sprite
    // widens from two pixels to three through the elbow.
    internal readonly struct Span
    {
        internal readonly int X, Y, Width;
        internal readonly float Distance;
        internal Span(int x, int y, int width, float distance)
        {
            X = x; Y = y; Width = width; Distance = distance;
        }
    }

    internal sealed class Route
    {
        internal readonly SlotMachineSkill Skill;
        internal readonly Control Button;
        internal readonly int ModuleX, LeftInset;
        internal readonly Color Theme, Highlight;
        internal readonly Span[] Path = new Span[InputY - TerminalY + 1];
        internal readonly float Length;
        internal bool On, Running;
        internal float Age, Preview;
        internal float Front => Mathf.Clamp01((Age - Warmup) / Travel) * Length;
        internal bool Connected => On && (!Running || Age >= Warmup + Travel);

        internal Route(SlotMachineSkill skill, int inputX, int leftInset, Color theme, Color highlight)
        {
            Skill = skill;
            Button = SlotPanelFeedback.Module(skill);
            ModuleX = inputX - 16;
            LeftInset = leftInset;
            Theme = theme;
            Highlight = highlight;
            float distance = 0, previous = 0;
            for (int i = 0; i < Path.Length; i++)
            {
                int y = InputY - i;
                int x = inputX - Mathf.Clamp(140 - y, 0, 7);
                int w = y >= 133 && y <= 139 ? 3 : 2;
                float center = x + w * .5f;
                float dx = (center - previous) * XScale;
                if (i > 0) distance += Mathf.Sqrt(dx * dx + YScale * YScale);
                Path[i] = new Span(x, y, w, distance);
                previous = center;
            }
            Length = distance;
        }

        internal void Sync(bool active)
        {
            On = active;
            Running = false;
            Age = Preview = 0;
        }

        internal void Draw(Rect panel)
        {
            if (!On && Preview <= 0) return;
            float front = Front;
            float elapsed = Age - Warmup - Travel;
            float flash = Running && elapsed >= 0 ? 1 - Mathf.Clamp01(elapsed / Contact) : 0;
            float basePower = On ? Powered : Preview * PreviewPower;
            // Merge adjacent spans of equal brightness on the straight runs.
            for (int i = 0; i < Path.Length;)
            {
                var part = Path[i++];
                if (part.Y == DividerY) continue;
                float behind = front - part.Distance;
                if (Running && behind < 0) continue;
                bool head = Running && behind <= Head;
                float power = basePower;
                if (Running)
                {
                    float trail = Mathf.Clamp01(1 - (behind - Head) / Tail);
                    power = Mathf.Lerp(basePower, head ? 1 : .68f + .28f * trail, elapsed < 0 ? 1 : flash);
                }
                int top = part.Y;
                while (i < Path.Length && Path[i].Y != DividerY &&
                    Path[i].X == part.X && Path[i].Width == part.Width &&
                    (!Running || front - Path[i].Distance > Head + Tail))
                    top = Path[i++].Y;
                Paint(panel, part.X, top, part.Width, part.Y - top + 1,
                    head ? Color.Lerp(Theme, Highlight, elapsed < 0 ? 1 : flash) : Theme, power);
            }
            if (!Connected && Preview <= 0) return;
            int x = ModuleX;
            float border = Connected ? .29f + .68f * flash : Preview * .18f;
            Color edge = Color.Lerp(Theme, Highlight, flash);
            Paint(panel, x + LeftInset, 103, 20 - LeftInset, 1, edge, border);
            Paint(panel, x, 123, 20, 1, edge, border);
            Paint(panel, x + LeftInset, 104, 1, 19, edge, border);
            Paint(panel, x + 19, 104, 1, 19, edge, border);
            if (!Connected) return;
            for (int i = 0; i < 3; i++)
                if (!Running || elapsed >= i * Contact / 3)
                    Paint(panel, x + 3 + i * 5, 111, 3, 4, edge, .76f + .24f * flash);
        }
    }

    readonly Route[] routes =
    {
        new Route(SlotMachineSkill.PayoutSkim, 168, 1, new Color32(112, 224, 220, 255), new Color32(210, 255, 237, 255)),
        new Route(SlotMachineSkill.PlantGuests, 204, 0, new Color32(245, 155, 91, 255), new Color32(255, 231, 162, 255))
    };
    readonly SlotPanelFeedback feedback;
    readonly SlotCabinetLights lights;
    Snapshot before, after;
    internal event Action Transmission, Relay, Cancelled;

    internal SlotPanelCircuits(SlotPanelFeedback feedback, SlotCabinetLights lights)
    {
        this.feedback = feedback;
        this.lights = lights;
        feedback.Purchased += Start;
    }

    internal Route Find(SlotMachineSkill skill)
    {
        foreach (var route in routes) if (route.Skill == skill) return route;
        return null;
    }

    void Start(SlotMachineSkill skill, Control button, Snapshot oldValues, Snapshot newValues)
    {
        var route = Find(skill);
        if (route == null || route.Button != button || newValues.Active != skill) return;
        // The game has exactly one active skill. Replace obsolete presentation
        // immediately if a new purchase arrives across a large game-time step.
        Sync(skill);
        before = oldValues;
        after = newValues;
        route.Running = true;
        Transmission?.Invoke();
    }

    internal void Sync(SlotMachineSkill active)
    {
        foreach (var route in routes) route.Sync(route.Skill == active);
    }

    internal void Preview(SlotMachineSkill skill, bool eligible, bool inside, float dt)
    {
        var route = Find(skill);
        if (route == null) return;
        route.Preview = !eligible || route.On ? 0 :
            Mathf.MoveTowards(route.Preview, inside ? 1 : 0, dt / (inside ? .06f : PreviewFade));
    }

    internal void Tick(float dt, Snapshot current)
    {
        foreach (var route in routes)
        {
            bool active = current.Active == route.Skill;
            if (route.On != active)
            {
                if (route.Running) Cancelled?.Invoke();
                route.Sync(active);
            }
            if (!route.Running) continue;
            float previous = route.Age;
            route.Age += dt;
            const float arrival = Warmup + Travel;
            if (previous < arrival && route.Age >= arrival) Relay?.Invoke();
            if (previous < arrival + Contact * .5f && route.Age >= arrival + Contact * .5f)
                feedback.EmphasizePurchase(before, after, current);
            if (route.Age < arrival + Contact) continue;
            route.Running = false;
            lights.RespondToPower();
        }
    }

    internal void Draw(Rect panel)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color saved = GUI.color;
        try { foreach (var route in routes) route.Draw(panel); }
        finally { GUI.color = saved; }
    }

    static void Paint(Rect panel, int x, int y, int width, int height, Color color, float alpha)
    {
        color.a = alpha;
        GUI.color = PixelCasinoSkin.Tint(color);
        GUI.DrawTexture(Area(panel, x, y, width, height), Texture2D.whiteTexture);
    }
}
