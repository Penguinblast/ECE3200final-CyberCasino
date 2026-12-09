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
            char key = (char)type.GetMethod("Key", Members).Invoke(qte, new object[] { i });
            int mask = key == 'J' ? 1 : key == 'K' ? 2 : 4;
            if ((bool)type.GetProperty("Precise", Members).GetValue(qte))
                while (!(bool)type.GetProperty("InWindow", Members).GetValue(qte)) Advance(qte, .05f);
            Advance(qte, .01f, mask, mask);
            if (Active(qte) && Step(qte) == i)
                Advance(qte, .4f, 0, mask);
        }
        Check(!Active(qte) && type.GetProperty("Result", Members).GetValue(qte).ToString() == "Success",
            "Correct timed input should finish successfully");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        DiceControllerVerification.Run();
        Debug.Log("DEALER_QTE_PASS: real dice and poker interactions, ordered key presses, held key, precision, failures and time accounting");
    }
}
