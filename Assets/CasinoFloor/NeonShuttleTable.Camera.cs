using UnityEngine;
using static CasinoFeedOverlay;

internal sealed partial class NeonShuttleTable
{
    const float FollowZoom = 1.46f;
    const float FollowAnchor = .32f;
    const float RoadPivot = 360f;
    const float ResultHold = .64f;
    const float ReturnSeconds = 1.08f;

    // Coordinates use the overview's console units. Left is the world coordinate
    // at the viewport's left edge. Only the repeating approach extends behind start.
    internal readonly struct TrackView
    {
        internal readonly float Left, Zoom;
        internal TrackView(float left, float zoom) { Left = left; Zoom = zoom; }
        internal float ProjectX(float x) => Layout.Cabinet.x + (x - Left) * Zoom;
        internal float ProjectY(float y) => RoadPivot + (y - RoadPivot) * Zoom;
        internal float Right => Left + Layout.Cabinet.width / Zoom;
    }

    static readonly TrackView Overview = new TrackView(Layout.Cabinet.x, 1);
    internal TrackView CameraView { get; private set; } = Overview;

    void UpdateTrackView()
    {
        var state = State;
        if (state == null || state.Phase == NeonShuttlePhase.Voided) return;
        float blend = 1;
        if (state.Phase == NeonShuttlePhase.Betting || state.Phase == NeonShuttlePhase.BetsLocked)
            blend = 0;
        else if (state.Phase == NeonShuttlePhase.Preparing && state.ClearedGates == 0)
            blend = Mathf.SmoothStep(0, 1, Charge);
        else if (feedback.Hit || state.Phase == NeonShuttlePhase.Completed)
        {
            float age = feedback.Hit ? feedback.CrashAge : feedback.PassAge;
            blend = Mathf.SmoothStep(1, 0, (age - ResultHold) / ReturnSeconds);
        }

        if (blend <= 0) { CameraView = Overview; return; }
        Rect car = DrawnCar(state);
        float center = feedback.Hit ? Contact(feedback.Closing).x - car.width * .5f : car.center.x;
        // A bounded positional lag peaks mid-crossing and vanishes at both ends.
        // Evaluating it from revealed travel keeps batched and single ticks identical.
        float progress = Mathf.Repeat((center - Layout.Car(0).center.x) / GateSpacing, 1);
        float lag = 32 * progress * (1 - progress);
        float width = Layout.Cabinet.width / FollowZoom;
        float target = center - FollowAnchor * width - lag;
        float end = Layout.Cabinet.xMax - width;
        const float ease = 36;
        if (target > end - ease)
        {
            float t = Mathf.Clamp01((end + ease - target) / (2 * ease));
            target = end - ease * t * t;
        }
        // Interpolate visible width so the right edge stays bounded throughout the pullback.
        float zoom = 1 / Mathf.Lerp(1, 1 / FollowZoom, blend);
        CameraView = new TrackView(Mathf.Lerp(Overview.Left, target, blend), zoom);
    }

    static readonly string[] GateRates = BuildGateRates();

    static string[] BuildGateRates()
    {
        var rates = new string[NeonShuttleGame.GateCount];
        for (int i = 0; i < rates.Length; i++)
            rates[i] = NeonShuttleGame.GetCashOutMultiplier(i + 1).ToString("0.00") + "×";
        return rates;
    }

    void DrawProgress(ViewState state)
    {
        const int step = 116;
        int start = 500 - (state.Gates.Count - 1) * step / 2;
        Fill(new Rect(start - 54, 106, 108 + (state.Gates.Count - 1) * step, 40),
            new Color32(10, 14, 31, 235));
        for (int i = 0; i < state.Gates.Count; i++)
        {
            int x = start + i * step;
            GateState gate = state.Gates[i];
            bool target = state.Active && i + 1 == state.GateNumber;
            bool locked = state.ForcedCloseGate == i + 1;
            Color tint = locked || gate == GateState.Closed ? Red : gate == GateState.Cleared ? Green :
                target ? Amber : Muted;
            if (i > 0)
                Fill(new Rect(x - step + 10, 115, step - 20, 3),
                    gate == GateState.Cleared ? Green : target ? Amber : Rail);
            Fill(new Rect(x - 7, 112, 14, 9), tint);
            Fill(new Rect(x - 5, 110, 10, 13), tint);
            if (gate == GateState.Waiting || target)
                Fill(new Rect(x - 4, 113, 8, 7), Midnight);
            if (target || gate == GateState.Closed) Fill(new Rect(x - 2, 115, 4, 3), tint);
            if (state.DelayedGate == i + 1)
            {
                Fill(new Rect(x + 11, 107, 3, 8), Violet);
                Fill(new Rect(x + 16, 107, 3, 8), Cyan);
            }
            if (locked) PixelLock(new Vector2(x + 19, 115), Red);
            Label(new Rect(x - 53, 122, 106, 23), GateRates[i], gateBody, tint);
        }
    }

    // IMGUI transforms the clip along with its contents. Clip in each layer's
    // own units and cancel the implicit scroll so world coordinates stay absolute.
    void DrawViewport(ViewState state)
    {
        Rect bounds = Layout.Cabinet;
        bounds.height += Mathf.Round(44 * Mathf.SmoothStep(0, 1, riderFold));
        Matrix4x4 parent = GUI.matrix;
        var view = CameraView;
        Vector2 shake = TrackOffset();
        float zoom = view.Zoom;
        float pan = Mathf.Round((bounds.x - view.Left) * zoom) + shake.x;
        float rise = Mathf.Round((RoadPivot - bounds.y) * (1 - zoom)) + shake.y;
        var world = new Rect(bounds.x - pan / zoom, bounds.y - rise / zoom,
            bounds.width / zoom, bounds.height / zoom);
        GUI.matrix = parent * Matrix4x4.Translate(bounds.position) *
            Matrix4x4.Scale(new Vector3(zoom, zoom, 1)) * Matrix4x4.Translate(-world.position);
        GUI.BeginClip(world, -world.position, Vector2.zero, false);
        try
        {
            DrawCity(world.x - bounds.x, bounds.height);
            DrawSpeedLines(world);
            DrawRoad(state);
        }
        finally
        {
            GUI.EndClip();
            GUI.matrix = parent;
        }

        GUI.BeginClip(bounds, -bounds.position, Vector2.zero, false);
        try
        {
            DrawGateLabels(state, pan, zoom);
        }
        finally { GUI.EndClip(); }
        DrawProgress(state);
    }

    void DrawGateLabels(ViewState state, float pan, float zoom)
    {
        for (int n = 0; n <= state.Gates.Count; n++)
        {
            Rect titleRect = Layout.GateTitle(n);
            Rect info = Layout.GateInfo(n);
            float anchor = n == 0 ? titleRect.center.x : Layout.Gate(n).center.x;
            float center = Layout.Cabinet.x + pan + (anchor - Layout.Cabinet.x) * zoom;
            if (center < Layout.Cabinet.x + 42 || center > Layout.Cabinet.xMax - 42) continue;
            center = Mathf.Clamp(center, Layout.Cabinet.x + 73, Layout.Cabinet.xMax - 73);
            titleRect.x = info.x = Mathf.Round(center - titleRect.width * .5f);
            Fill(new Rect(titleRect.x + 5, titleRect.y, titleRect.width - 10, 50),
                new Color32(10, 14, 31, 188));
            if (n == 0)
            {
                Label(titleRect, L("发车", "Start"), gateHeading, Paper);
                Label(info, "1.00×", gateBody, Amber);
                continue;
            }
            var motion = Motion(n);
            bool locked = state.ForcedCloseGate == n;
            Color color = locked || motion.Lamp == Signal.Stop ? Red : motion.Lamp == Signal.Go ? Green :
                motion.Lamp == Signal.Warning ? Yellow : Muted;
            Label(titleRect, L("第 {0} 关", "Gate {0}"), gateHeading, color, n);
            string rate = GateRates[n - 1];
            if (state.DelayedGate == n) rate += L("  ·  已延迟", "  ·  Delayed");
            if (locked) rate += L("  ·  强制关闭", "  ·  Locked");
            Label(info, rate, gateBody, locked ? Red : motion.Arc >= 0 ? Cyan :
                motion.Lamp == Signal.Warning ? Color.Lerp(Amber, Paper, motion.Pulse) : Amber);
        }
    }
}

