using System;
using System.Reflection;
using UnityEngine;
using Skill = SlotMachineSkill;
using Field = SlotPanelFeedback.Field;
using Snapshot = SlotPanelFeedback.Snapshot;
using Mode = SlotCabinetAnimation.Playback;
using Symbol = SlotCabinetAnimation.Symbol;

// Standalone entry point compiled with the project sources. Practice sessions never save to disk.
internal static class SlotPanelCircuitsTests
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    static CasinoSession Create()
    {
        var session = CasinoSession.CreatePractice();
        typeof(CasinoSession).GetField("<SlotMachine>k__BackingField",
            BindingFlags.NonPublic | BindingFlags.Instance).SetValue(session, new SlotMachineGame(7391));
        return session;
    }

    static void Test(Skill skill, Skill other)
    {
        var session = Create();
        var reference = Create();
        var console = new CasinoConsole();
        var lights = console.SlotLights;
        var feedback = console.SlotFeedback;
        var circuits = console.SlotCircuits;
        var route = circuits.Find(skill);
        var inactive = circuits.Find(other);
        foreach (var size in new[] { (960,540), (1280,720), (1366,768), (1920,1080), (3440,1440), (1024,768) })
        {
            float scale = CasinoConsole.ViewportScale(size.Item1, size.Item2);
            var table = CasinoConsole.LiveTableArea(size.Item1 / scale, size.Item2 / scale);
            var panel = SlotPanelCircuits.Panel(table.height - 510);
            float last = -1;
            foreach (var span in route.Path)
            {
                var rect = SlotPanelCircuits.Area(panel, span.X, span.Y, span.Width, 1);
                Check(span.Distance > last && panel.Contains(rect.center) && rect.width * scale >= 1, "path geometry");
                Check(Math.Abs((rect.x - panel.x) * scale - panel.width * scale * span.X / 252) < .001f &&
                      Math.Abs((rect.y - panel.y) * scale - panel.height * scale * span.Y / 244) < .001f, "texture registration");
                last = span.Distance;
            }
        }
        int starts = 0, relays = 0, results = 0;
        circuits.Transmission += () => starts++;
        circuits.Relay += () => relays++;
        lights.ResultStarted += _ => results++;
        void Advance(float dt)
        {
            session.Tick(dt);
            reference.Tick(dt);
            lights.Tick(dt, !session.SlotMachine.IsInspecting);
            feedback.Tick(dt, session.SlotMachine.ActiveSkill);
            circuits.Tick(dt, new Snapshot(session));
            var a = session.SlotMachine.Capture();
            var b = reference.SlotMachine.Capture();
            Check(a.spinsSettled == b.spinsSettled && a.betProgress == b.betProgress &&
                a.activeSkill == b.activeSkill && a.effectSecondsRemaining == b.effectSecondsRemaining &&
                a.traffic == b.traffic && a.exposure == b.exposure && a.payoutSkimCooldown == b.payoutSkimCooldown &&
                a.plantGuestsCooldown == b.plantGuestsCooldown && a.inspectionSecondsRemaining == b.inspectionSecondsRemaining &&
                session.HouseProfit == reference.HouseProfit && session.Credits == reference.Credits &&
                session.SlotCycleNet == reference.SlotCycleNet && session.SlotCycleProgress == reference.SlotCycleProgress,
                "economic parity");
        }

        circuits.Preview(skill, true, true, .1f);
        Check(route.Preview == 1 && inactive.Preview == 0 && !route.On && starts == 0, "preview");
        circuits.Preview(skill, true, false, .15f);
        circuits.Preview(other, false, true, .1f);
        Check(route.Preview == 0 && inactive.Preview == 0, "exit and disabled");
        Check(console.TryBuySlotSkill(session, skill) && reference.TryActivateSlotSkill(skill), "purchase");
        Check(!console.TryBuySlotSkill(session, other) && !console.TryBuySlotSkill(session, skill), "overlap");
        Check(starts == 1 && !route.Connected && !inactive.On, "only purchased route");
        Advance(.15f);
        float early = route.Front;
        Advance(.15f);
        Check(early > 0 && early < route.Front && route.Front < route.Length && relays == 0, "progress");
        Advance(.18f);
        Check(route.Connected && relays == 1 && feedback.Tint(Field.Credits, Color.white) == Color.white, "contact");
        Advance(.10f);
        Check(feedback.Tint(Field.Credits, Color.white) != Color.white &&
            feedback.Tint(Field.Exposure, Color.white) != Color.white, "cost and exposure");
        Check((feedback.Tint(Field.Effective, Color.white) != Color.white) == (skill == Skill.PayoutSkim), "effective");
        Check(feedback.Tint(Field.Target, Color.white) != Color.white, "target");
        Advance(.10f);
        Check(!route.Running && route.Connected && lights.Lamp(0) > .5f && results == 0 &&
            !lights.Animation.IsPlaying && session.SlotMachine.SpinsSettled == 0, "auxiliary response");
        Advance(.55f);
        Check(feedback.Tint(Field.Credits, Color.white) == Color.white && relays == 1, "stable");
        var restored = new SlotMachineGame(session.SlotMachine.Capture());
        for (int i = 0; i < 100; i++)
        {
            circuits.Sync(Skill.None);
            circuits.Sync(restored.ActiveSkill);
            Check(route.Connected && !route.Running && !inactive.On && starts == 1 && relays == 1, "silent restore");
        }
        Advance(20);
        Check(!route.On && !console.TryBuySlotSkill(session, skill), "expiry and cooldown");
        Advance(16);
        Check(console.TryBuySlotSkill(session, skill) && reference.TryActivateSlotSkill(skill), "repurchase");
        Advance(.8f);
        Check(starts == 2 && relays == 2 && route.Connected, "one replay");
        Advance(36);
        Check(console.TryBuySlotSkill(session, other) && reference.TryActivateSlotSkill(other), "switch");
        Advance(.8f);
        Check(inactive.Connected && !route.On && starts == 3 && relays == 3, "other module");
        Advance(60);
        Check(!inactive.On && !route.On, "final expiry");
    }

    static void Concurrent(Mode mode)
    {
        var session = Create();
        var console = new CasinoConsole();
        var lights = console.SlotLights;
        var animation = lights.Animation;
        Check(animation.TryPlay(mode, Symbol.Seven, Symbol.Seven, Symbol.Seven), "start");
        console.TryBuySlotSkill(session, Skill.PayoutSkim);
        console.TryAdjustSlotEdge(session, 1);
        lights.Tick(.7f, true);
        console.SlotCircuits.Tick(.7f, new Snapshot(session));
        Check(animation.IsPlaying && animation.Mode == mode && lights.State == SlotCabinetLights.Phase.Spin, "priority");
        lights.Tick(.85f, true);
        lights.RespondToPower();
        Check(lights.State == SlotCabinetLights.Phase.Result && lights.Result == SlotCabinetLights.Feedback.Jackpot, "jackpot");
    }

    static void Main()
    {
        Test(Skill.PayoutSkim, Skill.PlantGuests);
        Test(Skill.PlantGuests, Skill.PayoutSkim);
        Concurrent(Mode.Preview);
        Concurrent(Mode.BusinessDisplay);
        var session = Create();
        var console = new CasinoConsole();
        int sounds = 0;
        console.SlotCircuits.Relay += () => sounds++;
        console.TryBuySlotSkill(session, Skill.PayoutSkim);
        session.Tick(25);
        console.SlotCircuits.Tick(.8f, new Snapshot(session));
        Check(sounds == 0 && !console.SlotCircuits.Find(Skill.PayoutSkim).On, "expired in accelerated frame");
        Check(console.SlotCircuits.Find(Skill.None) == null, "unmapped");
        var cycle = Create();
        cycle.SeatPatron(SlotMachineGame.AnchorId, 0);
        cycle.Tick(16);
        Check(console.TryBuySlotSkill(cycle, Skill.PlantGuests) && cycle.TryClaimSlotCycle(), "cycle");
        console.SlotCircuits.Sync(Skill.None);
        console.SlotCircuits.Sync(cycle.SlotMachine.ActiveSkill);
        Check(console.SlotCircuits.Find(Skill.PlantGuests).Connected && sounds == 0, "cycle preserves active effect");
        var poor = Create();
        object ledger = typeof(CasinoSession).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(poor);
        ledger.GetType().GetField("credits").SetValue(ledger, 0);
        console.SlotCircuits.Sync(Skill.None);
        Check(!console.TryBuySlotSkill(poor, Skill.PayoutSkim) && !console.SlotCircuits.Find(Skill.PayoutSkim).On, "insufficient credits");
        Console.WriteLine("PASS: both circuits, eligibility, timing, 200 restores, repeat, switch, accelerated expiry, spin priority, ledger parity");
    }
}
