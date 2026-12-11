using System;
using UnityEngine;

internal enum QteResult { Success, WrongKey, Timeout, Interrupted }
internal enum QtePattern { Quick, Glance, Standard, Precision, Advanced }

internal sealed class DealerQte
{
    internal const float ReadyTime = .30f;
    internal const float FeedbackTime = .85f;
    internal static readonly KeyCode[] Keys = { KeyCode.J, KeyCode.K, KeyCode.L };
    const float HoldTime = .38f;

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
    internal bool NeedsHold => holdLast && Index == Count - 1;
    internal bool Precise => precision > 0 && Index == Count - 1;
    internal bool InWindow => Precise && remaining <= precision;
    internal float HoldProgress => Mathf.Clamp01(heldFor / HoldTime);
    internal bool leading => lead > 0;

    internal bool Start(string title, QtePattern pattern, float workMultiplier, Func<QteResult, int, bool> finish)
    {
        if (Active || finish == null) return false;
        switch (pattern)
        {
            case QtePattern.Quick:
                sequence = "JK"; duration = 1.3f; break;
            case QtePattern.Glance:
                sequence = "KL"; duration = 1.3f; break;
            case QtePattern.Precision:
                sequence = "KJL"; duration = 1.2f; break;
            case QtePattern.Advanced:
                sequence = "JLKL"; duration = .85f; break;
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
        if (!holding && (pressed & expected) != 0)
        {
            if (Precise && !InWindow)
            {
                Finish(QteResult.WrongKey);
                return;
            }
            if (!NeedsHold) { PassStep(); return; }
            holding = true;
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
    }

    void PassStep()
    {
        Index++;
        if (Index == Count) Finish(QteResult.Success);
        else BeginStep();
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
        if (Result == QteResult.Success) animation?.Invoke();
    }

    internal string Hint => !Active ? ResultText :
        leading ? Local("准备", "Get ready") :
        NeedsHold ? Local("按住当前键", "Hold the highlighted key") :
        Precise ? (InWindow ? Local("现在按", "Press now") : Local("等圆环变绿", "Wait for green")) :
        Local("按亮起的键", "Press the highlighted key");

    string ResultText => Result == QteResult.Success ? Local("成功", "Success") :
        Result == QteResult.WrongKey ? Local("失误 · 手法未生效", "Mistake · trick failed") :
        Result == QteResult.Timeout ? Local("超时 · 手法未生效", "Too slow · trick failed") :
        Local("操作已中断", "Action interrupted");

    internal static string Local(string zh, string en) => CasinoLanguage.Chinese ? zh : en;
}
