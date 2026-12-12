using System;
using UnityEngine;

internal enum QteResult { Success, WrongKey, Timeout, Interrupted }
internal enum QtePattern { Quick, Glance, Standard, Precision, Advanced, Tap, Balance }

internal sealed class DealerQte
{
    internal const float ReadyTime = .30f;
    internal const float FeedbackTime = .85f;
    internal static readonly KeyCode[] Keys = { KeyCode.J, KeyCode.K, KeyCode.L };
    internal const float StepGap = .24f;
    internal const float HoldTime = .65f;
    internal const int MaxKeycaps = 6;
    const float PulseSeconds = .34f;
    readonly float[] keyPulses = new float[MaxKeycaps];
    float balance, steady;
    int taps, keycapIndex;
    QtePattern mode;
    internal float KeyPulse(int cap) => keyPulses[cap];
    internal float ResultPulse => Mathf.Clamp01((Feedback - FeedbackTime + PulseSeconds) / PulseSeconds);
    internal bool Failed => !Active && Feedback > 0 && (Result == QteResult.WrongKey || Result == QteResult.Timeout);
    internal int KeycapIndex => keycapIndex;
    internal bool Balancing => Active && mode == QtePattern.Balance;
    internal float Level => balance;
    internal float ControlProgress => steady / .38f;
    internal bool Tapping => TapsRequired(Index) == 3;
    internal int TapsCompleted => taps;
    internal int TapsRequired(int step) => mode == QtePattern.Tap || mode == QtePattern.Advanced && step == 1 ? 3 : 1;
    internal bool IsHoldStep(int step) => holdLast && step == Count - 1;
    internal bool IsPrecisionStep(int step) => precision > 0 && step == Count - 1;

    Action afterSuccess;
    Func<QteResult, int, bool> complete;
    string sequence;
    float lead, duration, remaining, heldFor, precision;
    bool holdLast, holding;

    internal string Title { get; private set; }
    internal int Index { get; private set; }
    internal bool Active => complete != null;
    internal bool Visible => Active || Feedback > 0;
    internal float Feedback { get; private set; }
    internal QteResult Result { get; private set; }
    internal int Count => sequence?.Length ?? 0;
    internal char Key(int index) => sequence[index];
    internal float TimeFraction => duration > 0 ? Mathf.Clamp01(remaining / duration) : 0;
    internal float Progress => Active && leading ? 1f : TimeFraction;
    internal bool NeedsHold => IsHoldStep(Index);
    internal bool Precise => IsPrecisionStep(Index);
    internal bool InWindow => Precise && remaining <= precision;
    internal float HoldProgress => Mathf.Clamp01(heldFor / HoldTime);
    internal bool leading => lead > 0;

    internal bool Start(string title, QtePattern pattern, float workMultiplier, Func<QteResult, int, bool> finish)
    {
        if (Active || finish == null) return false;
        mode = pattern;
        Array.Clear(keyPulses, 0, keyPulses.Length);
        keycapIndex = 0;
        switch (pattern)
        {
            case QtePattern.Balance:
                sequence = "K"; duration = 2.7f; break;
            case QtePattern.Tap:
                sequence = "J"; duration = 1.35f; break;
            case QtePattern.Quick:
                sequence = "JK"; duration = 1.3f; break;
            case QtePattern.Glance:
                sequence = "KL"; duration = 1.3f; break;
            case QtePattern.Precision:
                sequence = "KJL"; duration = 1.2f; break;
            case QtePattern.Advanced:
                sequence = "JLKL"; duration = 1.25f; break;
            default:
                sequence = "JKL"; duration = 1f; break;
        }

        duration /= Mathf.Clamp(workMultiplier, .5f, 1f);
        precision = pattern == QtePattern.Precision ? .38f / Mathf.Clamp(workMultiplier, .5f, 1f) : 0;
        holdLast = pattern == QtePattern.Glance;
        Title = title;
        complete = finish;
        Feedback = 0;
        Index = 0;
        lead = ReadyTime;
        BeginStep();
        return true;
    }

    internal void Tick(float dt)
    {
        int pressed = 0, held = 0;
        if (Active)
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Keys[i] == KeyCode.J && Input.GetKey(KeyCode.Z) && Input.GetKey(KeyCode.B)) continue;
                if (Input.GetKeyDown(Keys[i])) pressed |= 1 << i;
                if (Input.GetKey(Keys[i])) held |= 1 << i;
            }
        }
        Advance(dt, pressed, held);
    }

    internal void Advance(float dt, int pressed, int held)
    {
        for (int cap = 0; cap < keycapIndex + (Active ? 1 : 0); cap++)
            keyPulses[cap] = Mathf.Max(0, keyPulses[cap] - dt / PulseSeconds);
        if (!Active)
        {
            Feedback = Mathf.Max(0, Feedback - dt);
            return;
        }
        if (leading)
        {
            lead -= dt;
            if (leading) return;
            dt = -lead;
        }

        remaining -= dt;
        if (remaining <= 0)
        {
            Finish(QteResult.Timeout);
            return;
        }

        int expected = 1 << (Key(Index) == 'J' ? 0 : Key(Index) == 'K' ? 1 : 2);
        if ((pressed & ~expected) != 0)
        {
            Finish(QteResult.WrongKey);
            return;
        }
        if (Balancing)
        {
            if ((pressed & expected) != 0) StrikeKey(CasinoCue.KeyCharge, .25f);
            balance = Mathf.Clamp01(balance + ((held & expected) != 0 ? .95f : -.75f) * dt);
            if (balance >= .42f && balance <= .68f) steady += dt;
            else steady = 0;
            if (steady >= .38f) PassStep();
            return;
        }
        if (Tapping)
        {
            if ((pressed & expected) != 0)
            {
                if (++taps == TapsRequired(Index)) PassStep();
                else
                {
                    StrikeKey(CasinoCue.KeyHit, taps == 1 ? .52f : .62f);
                    keycapIndex++;
                }
            }
            return;
        }
        if (!holding && (pressed & expected) != 0)
        {
            if (Precise && !InWindow)
            {
                Finish(QteResult.WrongKey);
                return;
            }
            if (!NeedsHold) { PassStep(); return; }
            holding = true;
            StrikeKey(CasinoCue.KeyCharge, .5f);
            return;
        }
        if (!holding) return;
        if ((held & expected) == 0)
        {
            Finish(QteResult.WrongKey);
            return;
        }
        heldFor += dt;
        if (heldFor >= HoldTime) PassStep();
    }

    internal void AfterSuccess(Action callback)
    {
        if (Active) afterSuccess += callback;
        else callback?.Invoke();
    }

    internal void Interrupt()
    {
        if (Active) Finish(QteResult.Interrupted);
    }

    internal void Reset()
    {
        complete = null;
        afterSuccess = null;
        Feedback = 0;
    }

    void BeginStep()
    {
        remaining = duration;
        heldFor = 0;
        holding = false;
        taps = 0;
        balance = steady = 0;
    }

    void PassStep()
    {
        bool sustained = NeedsHold || Balancing;
        StrikeKey(sustained ? CasinoCue.KeyRelease : CasinoCue.KeyHit, sustained ? .56f : .63f);
        keycapIndex++;
        Index++;
        if (Index == Count) Finish(QteResult.Success);
        else { BeginStep(); lead = StepGap; }
    }

    void StrikeKey(CasinoCue cue, float gain)
    {
        keyPulses[keycapIndex] = 1;
        CasinoSfx.Play(cue, gain);
    }

    void Finish(QteResult result)
    {
        var callback = complete;
        var animation = afterSuccess;
        complete = null;
        afterSuccess = null;
        bool applied = callback(result, Index);
        Result = result == QteResult.Success && !applied ? QteResult.Interrupted : result;
        Feedback = FeedbackTime;
        if (Result == QteResult.Success)
        {
            CasinoSfx.Play(CasinoCue.QteSuccess, .42f);
            animation?.Invoke();
        }
        else if (Failed)
        {
            CasinoSfx.Play(CasinoCue.QteMiss, .48f);
        }
    }

    internal string Hint => !Active ? ResultText :
        leading ? Local("准备", "GET READY") :
        Balancing ? Local("按住 K 加速，松开减速", "HOLD K TO RISE · RELEASE TO FALL") :
        Tapping ? Local("连点", "REPEAT") :
        NeedsHold ? Local("长按", "HOLD") + $"  {Key(Index)}  {Mathf.RoundToInt(HoldProgress * 100)}%" :
        Precise ? (InWindow ? Local("现在按", "NOW") : Local("等待绿区", "WAIT FOR GREEN")) :
        Local("短按", "TAP") + $"  {Key(Index)}";

    string ResultText => Result == QteResult.Success ? Local("成功", "Success") :
        Result == QteResult.WrongKey ? Local("失误 · 手法未生效", "Mistake · trick failed") :
        Result == QteResult.Timeout ? Local("超时 · 手法未生效", "Too slow · trick failed") :
        Local("操作已中断", "Action interrupted");

    internal static string Local(string zh, string en) => CasinoLanguage.Chinese ? zh : en;
}
