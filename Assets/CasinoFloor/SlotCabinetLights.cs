using System;
using UnityEngine;
using Symbol = SlotCabinetAnimation.Symbol;
using static SlotCabinetAnimation;

internal sealed class SlotCabinetLights
{
    internal enum Phase { Off, Idle, Spin, Result, SecretJackpot }
    internal enum Feedback { Miss, Return, Win, BigWin, Jackpot }

    // Seconds and overlay strengths. Negative strength shades the original pixels.
    const float IdleStep = .32f, IdlePause = .48f, GroupPulse = .72f, GroupChance = .18f;
    const float Breath = 5.2f, FlickerMin = 8f, FlickerMax = 15f, FlickerChance = .24f, Dip = .16f;
    const float Chase = .13f, StopPulse = .14f;
    const float MissTime = .38f, ReturnTime = .56f, WinStep = .14f, BigPeriod = .4f, JackpotTime = 1.2f;
    const float IdlePower = .43f, SpinPower = .7f, OffShade = .34f;
    const float SignIdle = .065f, SignSpin = .10f, SignWin = .16f;
    static readonly int[] LampX = { 39, 56, 74, 91 };
    static readonly Color32[] Lit = {
        new Color32(255, 120, 103, 255), new Color32(255, 218, 128, 255),
        new Color32(151, 255, 192, 255), new Color32(196, 177, 224, 255)
    };
    static readonly Color32 Amber = new Color32(255, 183, 87, 255);

    // Both objects share one console lifetime. Subscribe once, never on panel entry.
    internal readonly SlotCabinetAnimation Animation = new SlotCabinetAnimation();
    readonly System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
    internal Phase State { get; private set; }
    internal Feedback Result { get; private set; }
    internal event Action<Feedback> ResultStarted;
    internal bool Active => State != Phase.Off || Animation.IsPlaying;
    float age, cycle, nextCheck, dipLeft, pulseLeft;
    const float PowerTime = .4f, PowerSignTime = .25f;
    float powerLeft;
    int stoppedLamp;
    bool group;

    internal bool Celebrating => State == Phase.SecretJackpot;
    internal float SecretAge => age;
    internal bool Awarded { get; private set; }
    internal event Action<bool> SecretStarted;
    CasinoSession player;
#if UNITY_EDITOR
    internal bool ForceNext;
    internal void PreviewSecret()
    {
        if (Celebrating || !Animation.CanPreview) return;
        player = null;
        Animation.ShowSevens();
        BeginSecret(false);
    }
#endif

    internal bool PullLever(CasinoSession session)
    {
        if (Celebrating || !Animation.CanPreview || session == null) return false;
#if UNITY_EDITOR
        if (ForceNext)
        {
            ForceNext = false;
            Animation.Reset();
            Animation.TryPlay(Playback.Preview, Symbol.Seven, Symbol.Seven, Symbol.Seven);
        }
        else
#endif
        if (!Animation.TryPreview()) return false;
        player = session;
        return true;
    }

    void BeginSecret(bool awarded)
    {
        Enter(Phase.SecretJackpot);
        Awarded = awarded;
        SecretStarted?.Invoke(awarded);
    }

    internal SlotCabinetLights()
    {
        Animation.PlaybackStarted += () => { player = null; Enter(Phase.Spin); };
        Animation.ReelStopped += i => { stoppedLamp = i; pulseLeft = StopPulse; };
        Animation.AllReelsStopped += () =>
        {
            Result = Classify(Animation.FinalSymbol(0), Animation.FinalSymbol(1), Animation.FinalSymbol(2));
            var owner = player;
            player = null;
            if (owner != null && Animation.Mode == Playback.Preview && Result == Feedback.Jackpot)
            {
                BeginSecret(owner.TryClaimSlot777());
                return;
            }
            State = Phase.Result;
            age = -pulseLeft; // Finish the right reel's accent before the result sequence.
        };
    }

    // Visual combinations only. No payout table or settlement is consulted.
    internal static Feedback Classify(Symbol a, Symbol b, Symbol c)
    {
        if (a == b && b == c) return a == Symbol.Seven ? Feedback.Jackpot : Feedback.BigWin;
        if (a != b && b != c && a != c) return Feedback.Miss;
        Symbol pair = a == b || a == c ? a : b;
        return pair == Symbol.Seven ? Feedback.Win : Feedback.Return;
    }

    internal bool TryShowResult(Feedback level)
    {
        if (Celebrating || Animation.IsPlaying || State == Phase.Result || (uint)level > (uint)Feedback.Jackpot) return false;
        Result = level;
        Enter(Phase.Result);
        ResultStarted?.Invoke(Result);
        return true;
    }

    internal void Reset()
    {
        Animation.Reset();
        player = null;
        Awarded = false;
#if UNITY_EDITOR
        ForceNext = false;
#endif
        Enter(Phase.Off);
    }

    internal void RespondToPower()
    {
        if (State == Phase.Idle && !Animation.IsPlaying) powerLeft = PowerTime;
    }

    void Enter(Phase phase)
    {
        State = phase;
        age = cycle = dipLeft = pulseLeft = powerLeft = 0;
        group = false;
        if (phase == Phase.Idle) ScheduleCheck();
    }

    void ScheduleCheck() => nextCheck = FlickerMin + (float)random.NextDouble() * (FlickerMax - FlickerMin);

    internal void Tick(float dt, bool operating)
    {
        bool pending = State == Phase.Result && age < 0;
        age += dt;
        if (pending && age >= 0) ResultStarted?.Invoke(Result);
        pulseLeft = Math.Max(0, pulseLeft - dt);
        powerLeft = Math.Max(0, powerLeft - dt);
        if (Celebrating && age >= SlotSecret.Duration) Enter(operating ? Phase.Idle : Phase.Off);
        if (State == Phase.Result && age >= Duration())
            Enter(operating ? Phase.Idle : Phase.Off);
        if (State == Phase.Idle && !operating) Enter(Phase.Off);
        if (State == Phase.Off && operating) Enter(Phase.Idle);
        if (State == Phase.Idle)
        {
            cycle += dt;
            if (cycle >= 4 * IdleStep + IdlePause + (group ? GroupPulse : 0))
            {
                cycle = 0;
                group = random.NextDouble() < GroupChance;
            }
            dipLeft = Math.Max(0, dipLeft - dt);
            nextCheck -= dt;
            if (nextCheck <= 0)
            {
                if (random.NextDouble() < FlickerChance) dipLeft = Dip;
                ScheduleCheck();
            }
        }
        // Advance last so a stop arriving this frame gets its full visible pulse.
        Animation.Tick(dt);
    }

    float Duration()
    {
        switch (Result)
        {
            case Feedback.Miss: return MissTime;
            case Feedback.Return: return ReturnTime;
            case Feedback.Win: return 4 * WinStep;
            case Feedback.BigWin: return 3 * BigPeriod;
            default: return JackpotTime;
        }
    }

    static float Pulse(float t) => .5f - .5f * Mathf.Cos(2 * Mathf.PI * t);

    internal float Lamp(int i)
    {
        if (Celebrating) return SlotSecret.Lamp(age, i);
        if (State == Phase.Off) return -OffShade;
        if (State == Phase.Idle)
        {
            if (powerLeft > 0) return (int)((PowerTime - powerLeft) * 4 / PowerTime) == i ? .59f : 0;
            if (cycle < 4 * IdleStep) return (int)(cycle / IdleStep) == i ? IdlePower : 0;
            float t = (cycle - 4 * IdleStep) / GroupPulse;
            return group && t < 1 ? IdlePower * Pulse(t) : 0;
        }
        if (pulseLeft > 0 && i == stoppedLamp) return .75f + .25f * pulseLeft / StopPulse;
        if (State == Phase.Spin) return (int)(age / Chase) % 4 == i ? SpinPower : 0;
        if (age < 0) return 0;
        switch (Result)
        {
            case Feedback.Miss: return -OffShade * Pulse(age / MissTime);
            case Feedback.Return: return i == 2 ? Pulse(age / ReturnTime) : 0;
            case Feedback.Win: return (int)(age / WinStep) == i ? 1 : 0;
            case Feedback.BigWin: return Pulse(age / BigPeriod);
            default:
                // Reverse halfway through, with a one-lamp tail.
                int step = (int)(age * 10 / JackpotTime);
                int head = step < 5 ? step : 9 - step;
                int tail = head + (step < 5 ? -1 : 1);
                return i == head % 4 ? 1 : i == (tail + 4) % 4 ? .46f : .08f;
        }
    }

    float Sign()
    {
        if (Celebrating) return age < SlotSecret.Burst ? -.25f :
            (.2f + .16f * Pulse((age - SlotSecret.Burst) / .94f)) * SlotSecret.Fade(age);
        if (State == Phase.Off) return -.19f;
        if (powerLeft > PowerTime - PowerSignTime) return SignSpin;
        if (State == Phase.Idle)
            return dipLeft > 0 ? -.22f * Pulse(dipLeft / Dip) : SignIdle * Pulse(age / Breath);
        if (State == Phase.Spin || age < 0) return SignSpin;
        if (Result == Feedback.Miss) return -.16f * Pulse(age / MissTime);
        return Result == Feedback.BigWin || Result == Feedback.Jackpot ? SignWin : SignIdle;
    }

    internal void Draw()
    {
        if (Event.current.type != EventType.Repaint) return;
        Color saved = GUI.color;
        try
        {
            for (int i = 0; i < LampX.Length; i++)
            {
                float power = Lamp(i);
                if (power == 0) continue;
                Tint(Lit[i], power);
                GUI.DrawTexture(Area(LampX[i], 92, 7, 5), Texture2D.whiteTexture);
                if (power <= 0) continue;
                Tint(Color.white, power * .35f);
                GUI.DrawTexture(Area(LampX[i] + 1, 93, 4, 1), Texture2D.whiteTexture);
            }
            // Match the stepped corners of the original ARASAKA plate.
            Tint(Celebrating ? SlotSecret.Gold : Amber, Sign());
            GUI.DrawTexture(Area(24, 20, 84, 11), Texture2D.whiteTexture);
            for (int inset = 1; inset <= 3; inset++)
            {
                GUI.DrawTexture(Area(24 + inset, 20 - inset, 84 - 2 * inset, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(Area(24 + inset, 30 + inset, 84 - 2 * inset, 1), Texture2D.whiteTexture);
            }
        }
        finally { GUI.color = saved; }
    }

    static void Tint(Color color, float power)
    {
        if (power < 0) color = Color.black;
        color.a = Mathf.Abs(power);
        GUI.color = PixelCasinoSkin.Tint(color);
    }
}
