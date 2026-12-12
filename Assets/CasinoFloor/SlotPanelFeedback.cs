using System;
using UnityEngine;

// IMGUI draws the face separately from its fixed input rectangle. No control IDs
// or business callbacks are owned by this state.
internal struct SlotButtonFeedback
{
    internal const float HoverTime = .06f, PressTime = .05f, ReleaseTime = .10f, ConfirmTime = .25f;
    internal const float HoverGain = 1.12f, DownGain = .73f, DisabledGain = .78f;
    internal const float RimInset = .65f, TextLift = .55f, BottomShadow = .55f, ConfirmFade = .06f;
    internal const int LightDepth = 1, SwitchDepth = 2, HeavyDepth = 3;
    internal float Hover, Depth, Confirmation;
    bool held;
    float tap;

    internal void Press(bool purchased = false)
    {
        held = true;
        tap = PressTime;
        if (purchased) Confirmation = ConfirmTime;
    }

    internal void Step(float dt, bool enabled, bool inside, bool down)
    {
        Confirmation = Mathf.Max(0, Confirmation - dt);
        if (!enabled) Hover = 0;
        else Hover = Mathf.MoveTowards(Hover, inside ? 1 : 0, dt / HoverTime);

        // A successful action may disable its own button on the very same frame.
        // Complete that tap, but never accept more input while disabled.
        held &= down && inside && (enabled || Confirmation > 0);
        bool sinking = held || tap > 0;
        tap = Mathf.Max(0, tap - dt);
        Depth = Mathf.MoveTowards(Depth, sinking ? 1 : 0, dt / (sinking ? PressTime : ReleaseTime));
    }
}

internal sealed class SlotPanelFeedback
{
    internal enum Control { Minus, Plus, Skim, Guests, Cycle, Back }
    internal enum Field { Base, Effective, Return, Traffic, Target, Net, Credits, Exposure }
    internal const float JumpTime = .15f, JumpPixels = 2, HighlightTime = .5f, Transition = .19f;
    internal const float SwitchGain = .39f, ClickGain = .44f, SwitchInterval = .09f;
    internal static readonly Color Neutral = new Color32(255, 216, 143, 255);
    internal static readonly Color Increase = new Color32(167, 229, 176, 255);
    internal static readonly Color Decrease = new Color32(235, 151, 136, 255);

    internal readonly struct Snapshot
    {
        internal readonly int Base, Effective, Credits, Exposure;
        internal readonly double Return, Traffic, Target, Net, EffectSeconds;
        internal readonly SlotMachineSkill Active;

        internal Snapshot(CasinoSession session)
        {
            var game = session.SlotMachine;
            Base = game.HouseEdgePercent;
            Effective = game.EffectiveHouseEdgePercent;
            Return = game.ExpectedReturnRate;
            Traffic = game.CurrentTraffic;
            Target = game.TargetTraffic;
            Net = game.ExpectedNetChipsPerSecond;
            Active = game.ActiveSkill;
            EffectSeconds = game.EffectSecondsRemaining;
            Credits = session.Credits;
            Exposure = game.Exposure;
        }
    }

    // Control identifies the rear-panel module. Only immutable values leave the panel.
    internal event Action<SlotMachineSkill, Control, Snapshot, Snapshot> Purchased;
    readonly SlotButtonFeedback[] buttons = new SlotButtonFeedback[(int)Control.Back + 1];
    readonly int[] direction = new int[(int)Field.Exposure + 1];
    readonly int[] purchase = new int[(int)Field.Exposure + 1];
    float purchaseAge = HighlightTime;
    bool edgeEdited;
    float age = HighlightTime, nextSwitch;
    double fromTraffic, fromNet;
    bool blendTraffic, blendNet;
    SlotMachineSkill active;

    internal ref SlotButtonFeedback Button(Control id) => ref buttons[(int)id];
    internal static Control Module(SlotMachineSkill skill) =>
        skill == SlotMachineSkill.PayoutSkim ? Control.Skim : Control.Guests;

    internal void Reset()
    {
        Array.Clear(buttons, 0, buttons.Length);
        ClearValues();
        purchaseAge = HighlightTime;
        nextSwitch = 0;
    }

    void ClearValues()
    {
        Array.Clear(direction, 0, direction.Length);
        age = HighlightTime;
    }

    internal void Tick(float dt, SlotMachineSkill current)
    {
        if (purchaseAge < HighlightTime)
            purchaseAge = current == active ? Mathf.Min(HighlightTime, purchaseAge + dt) : HighlightTime;
        if (age >= HighlightTime) return;
        if (current != active) ClearValues();
        else age = Mathf.Min(HighlightTime, age + dt);
    }

    internal bool AllowSwitchSound(float now)
    {
        if (now < nextSwitch) return false;
        nextSwitch = now + SwitchInterval;
        return true;
    }

    internal void EdgeChanged(Snapshot before, Snapshot after)
    {
        edgeEdited = true;
        fromTraffic = Display(Field.Traffic, before.Traffic);
        fromNet = Display(Field.Net, before.Net);
        // An immediate reversal may leave actual traffic unchanged. Continue
        // from the visible value without flashing an unchanged field.
        blendTraffic = fromTraffic != after.Traffic;
        blendNet = fromNet != after.Net;
        active = after.Active;
        direction[(int)Field.Base] = after.Base.CompareTo(before.Base);
        direction[(int)Field.Effective] = after.Effective.CompareTo(before.Effective);
        direction[(int)Field.Return] = after.Return.CompareTo(before.Return);
        direction[(int)Field.Traffic] = after.Traffic.CompareTo(before.Traffic);
        direction[(int)Field.Target] = after.Target.CompareTo(before.Target);
        direction[(int)Field.Net] = after.Net.CompareTo(before.Net);
        age = 0;
        Button(after.Base > before.Base ? Control.Plus : Control.Minus).Press();
    }

    internal void Confirm(SlotMachineSkill skill, Snapshot before, Snapshot after)
    {
        ClearValues();
        purchaseAge = HighlightTime;
        edgeEdited = false;
        var id = Module(skill);
        Button(id).Press(true);
        Purchased?.Invoke(skill, id, before, after);
    }

    // No interpolation or snapshot values are written into the live display.
    internal void EmphasizePurchase(Snapshot before, Snapshot after, Snapshot live)
    {
        if (live.Active != after.Active) return;
        active = live.Active;
        Array.Clear(purchase, 0, purchase.Length);
        if (!edgeEdited && live.Base == after.Base)
        {
            purchase[(int)Field.Effective] = after.Effective.CompareTo(before.Effective);
            purchase[(int)Field.Return] = after.Return.CompareTo(before.Return);
            purchase[(int)Field.Traffic] = after.Traffic.CompareTo(before.Traffic);
            purchase[(int)Field.Target] = after.Target.CompareTo(before.Target);
            purchase[(int)Field.Net] = after.Net.CompareTo(before.Net);
        }
        if (live.Credits == after.Credits) purchase[(int)Field.Credits] = after.Credits.CompareTo(before.Credits);
        if (live.Exposure == after.Exposure) purchase[(int)Field.Exposure] = after.Exposure.CompareTo(before.Exposure);
        purchaseAge = 0;
    }

    internal float BaseOffset => age >= JumpTime ? 0 :
        -direction[(int)Field.Base] * JumpPixels * (1 - age / JumpTime);

    internal Color Tint(Field field, Color original)
    {
        int delta = direction[(int)field];
        float elapsed = age;
        if ((delta == 0 || elapsed >= HighlightTime) && (!edgeEdited || field >= Field.Credits))
        {
            delta = purchase[(int)field];
            elapsed = purchaseAge;
        }
        if (elapsed >= HighlightTime || delta == 0) return original;
        Color flash = field <= Field.Return ? Neutral : field == Field.Exposure ? Decrease : delta > 0 ? Increase : Decrease;
        return Color.Lerp(flash, original, Mathf.InverseLerp(HighlightTime * .7f, HighlightTime, elapsed));
    }

    // Keep discrete percentages exact. Continuous values always converge to the
    // current model, including traffic recovery during the transition.
    internal double Display(Field field, double live)
    {
        if (age >= Transition) return live;
        double start;
        if (field == Field.Traffic && blendTraffic) start = fromTraffic;
        else if (field == Field.Net && blendNet) start = fromNet;
        else return live;
        return start + (live - start) * Mathf.SmoothStep(0, 1, age / Transition);
    }
}
