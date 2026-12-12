#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using Symbol = SlotCabinetAnimation.Symbol;

public static class SlotSecretTests
{
    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
    }

    [UnityEditor.MenuItem("Tools/Casino/Test secret jackpot")]
    public static void Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string file = Path.Combine(dir, "old.json");
        new CasinoSession(file).Save();
        string old = File.ReadAllText(file).Replace("\"credits\":200", "\"credits\":153")
            .Replace("\"hasClaimedSlot777Reward\":false,", "");
        Check(!old.Contains("hasClaimedSlot777Reward"), "legacy fixture");
        File.WriteAllText(file, old);
        var session = new CasinoSession(file);
        var lights = new SlotCabinetLights();
        var display = new SlotBusinessDisplay();
        display.Update(lights, 10, true);
        lights.Tick(2, true);
        Check(!lights.Celebrating && lights.Result == SlotCabinetLights.Feedback.Jackpot, "business");
        foreach (var s in new[] { Symbol.Cherries, Symbol.Bar })
        {
            lights.Animation.TryPlay(SlotCabinetAnimation.Playback.Preview,s,s,s);
            lights.Tick(2,true);
            Check(!lights.Celebrating && lights.Result == SlotCabinetLights.Feedback.BigWin, "ordinary");
        }
        lights.PreviewSecret();
        Check(lights.Celebrating && !lights.Awarded, "preview");
        lights.Reset();
        lights.ForceNext = true;
        lights.PullLever(session);
        lights.Tick(1.49f,true);
        lights.Reset();
        Check(session.Credits == 153 && File.ReadAllText(file) == old, "interrupted");
        session.Save();
        string before = File.ReadAllText(file);
        void Win(CasinoSession owner)
        {
            Check(lights.PullLever(owner, forceSevens: true) && !lights.PullLever(owner) && !lights.ForceNext, "lock");
            lights.Tick(1.51f,true);
            Check(lights.Celebrating && lights.Awarded && lights.Result == SlotCabinetLights.Feedback.Jackpot, "award");
            lights.Tick(.45f,true);
            display.Update(lights,10,true);
            lights.RespondToPower();
            Check(!lights.PullLever(owner) && lights.Celebrating && !lights.Animation.IsPlaying, "priority");
        }
        Win(session);
        lights.Reset();
        Check(session.Credits == 453 && !lights.Active, "exit");
        Check(File.ReadAllText(file) == before.Replace("\"credits\":153","\"credits\":453")
            .Replace("\"hasClaimedSlot777Reward\":false","\"hasClaimedSlot777Reward\":true"), "ledger isolation");
        var loaded = new CasinoSession(file);
        Win(loaded);
        lights.Tick(3,true);
        Check(loaded.Credits == 753 && lights.State == SlotCabinetLights.Phase.Idle,"reload");
        var fresh = new CasinoSession(Path.Combine(dir,"fresh.json"));
        Win(fresh);
        lights.Tick(3,false);
        Check(fresh.Credits == 500 && !lights.Active && new CasinoSession(file).Credits == 753,"independent");
        Check(fresh.SpendCredits(400) && fresh.Credits == 100, "spendable");
        Debug.Log("PASS SlotSecretTests");
    }
}
#endif
