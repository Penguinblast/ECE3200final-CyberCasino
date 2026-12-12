using System;
using System.Reflection;
using UnityEngine;

public static class DealerQteVerification
{
    static readonly BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static object Challenge(object terminal) => terminal.GetType().GetField("qte", Members).GetValue(terminal);
    internal static bool Active(object qte) => (bool)qte.GetType().GetProperty("Active", Members).GetValue(qte);
    internal static int Step(object qte) => (int)qte.GetType().GetProperty("Index", Members).GetValue(qte);

    internal static void Advance(object qte, float dt, int pressed = 0, int held = 0)
    {
        qte.GetType().GetMethod("Advance", Members).Invoke(qte, new object[] { dt, pressed, held });
    }

    internal static void Complete(object qte)
    {
        Check(Active(qte), "A valid gesture must start a challenge");
        Advance(qte, .31f);
        var type = qte.GetType();
        int count = (int)type.GetProperty("Count", Members).GetValue(qte);
        for (int i = Step(qte); i < count; i++)
        {
            if (i > 0) Advance(qte, .25f);
            char key = (char)type.GetMethod("Key", Members).Invoke(qte, new object[] { i });
            int mask = key == 'J' ? 1 : key == 'K' ? 2 : 4;
            if ((bool)type.GetProperty("Precise", Members).GetValue(qte))
                while (!(bool)type.GetProperty("InWindow", Members).GetValue(qte)) Advance(qte, .05f);
            bool tapping = (bool)type.GetProperty("Tapping", Members).GetValue(qte);
            Advance(qte, .01f, mask, mask);
            if (tapping)
            {
                Advance(qte, .12f, mask, mask);
                Advance(qte, .12f, mask, mask);
            }
            else if (Active(qte) && Step(qte) == i)
                Advance(qte, .67f, 0, mask);
        }
        Check(!Active(qte) && type.GetProperty("Result", Members).GetValue(qte).ToString() == "Success",
            "Correct timed input should finish successfully");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void VerifyControlPatterns()
    {
        var type = typeof(CasinoSession).Assembly.GetType("DealerQte");
        var state = Activator.CreateInstance(type, true);
        var start = type.GetMethod("Start", Members);
        var finishType = start.GetParameters()[3].ParameterType;
        var finish = System.Linq.Expressions.Expression.Lambda(finishType,
            System.Linq.Expressions.Expression.Constant(true),
            System.Linq.Expressions.Expression.Parameter(finishType.GenericTypeArguments[0]),
            System.Linq.Expressions.Expression.Parameter(typeof(int))).Compile();
        object Pattern(string name) => Enum.Parse(start.GetParameters()[1].ParameterType, name);
        start.Invoke(state, new object[] { "Trim", Pattern("Balance"), 1f, finish });
        Advance(state, .31f);
        for (int i = 0; i < 30; i++) Advance(state, .02f, 0, 2);
        var level = type.GetProperty("Level", Members);
        for (int i = 0; i < 30 && Active(state); i++)
            Advance(state, .02f, 0, (float)level.GetValue(state) < .55f ? 2 : 0);
        Check(!Active(state) && Step(state) == 1, "Balance completes after keeping the marker in the target band");
        start.Invoke(state, new object[] { "Tap", Pattern("Tap"), 1f, finish });
        Advance(state, .31f, 1, 1);
        Advance(state, .2f, 0, 1);
        Check(Active(state), "Holding does not count as repeated presses");
        var art = type.Assembly.GetType("DealerQteArt");
        const BindingFlags artMembers = BindingFlags.Static | BindingFlags.NonPublic;
        var keyPulse = type.GetMethod("KeyPulse", Members);
        float Pulse(int index) => (float)keyPulse.Invoke(state, new object[] { index });
        Check((int)art.GetMethod("KeycapCount", artMembers).Invoke(null, new[] { state }) == 3,
            "Triple tap displays three separate keycaps");
        var readKeycap = art.GetMethod("Keycap", artMembers);
        Color ColorOf(int index)
        {
            object[] args = { state, index, null, null, null, null };
            readKeycap.Invoke(null, args);
            Check((char)args[2] == 'J', "Repeated caps show the same letter");
            return (Color)args[3];
        }
        Check(ColorOf(0) == (Color)art.GetField("Green", artMembers).GetValue(null), "First tap lights the first cap");
        Check(ColorOf(1) == (Color)art.GetField("Repeat", artMembers).GetValue(null), "Next tap uses the repeat color");
        Check(Pulse(0) > 0 && Pulse(1) == 0, "Only the struck cap flashes");
        Advance(state, .1f, 1, 1);
        Check(Pulse(0) > 0 && Pulse(1) == 1 && Pulse(2) == 0, "Fast taps have independent hit effects");
        Advance(state, .1f, 1, 1);
        Check(!Active(state) && Step(state) == 1, "Three presses complete a tapping step");
        Check(Pulse(2) == 1 && (float)type.GetProperty("ResultPulse", Members).GetValue(state) > .99f,
            "The final press and the result flash are both visible");
        Advance(state, .4f);
        Check(Pulse(2) == 0 && (float)type.GetProperty("Feedback", Members).GetValue(state) > 0,
            "Impact fades while the result remains readable");

        start.Invoke(state, new object[] { "Miss", Pattern("Quick"), 1f, finish });
        Advance(state, .31f, 4, 4);
        Check((bool)type.GetProperty("Failed", Members).GetValue(state) && Pulse(0) == 0,
            "A wrong press shows failure without confirming the key");
    }

    public static void Run()
    {
        VerifyControlPatterns();
        foreach (string cue in Enum.GetNames(typeof(CasinoSession).Assembly.GetType("CasinoCue")))
        {
            var clip = Resources.Load<AudioClip>("CasinoSfx/" + cue);
            Check(clip && clip.samples > 0, "Missing or empty casino cue: " + cue);
        }
        DiceControllerVerification.Run();
        Debug.Log("DEALER_QTE_PASS: real dice and poker interactions, ordered key presses, held key, precision, failures and time accounting");
    }
}
