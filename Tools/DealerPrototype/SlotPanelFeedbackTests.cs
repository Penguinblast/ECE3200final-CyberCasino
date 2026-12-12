using System;
using UnityEngine;
using Field = SlotPanelFeedback.Field;
using Control = SlotPanelFeedback.Control;

// Run as a console entry point alongside the game sources. No production saves.
internal static class SlotPanelFeedbackTests
{
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }

    static void TestButton()
    {
        SlotButtonFeedback b = default;
        b.Step(.06f, true, true, false);
        Check(b.Hover == 1 && b.Depth == 0, "hover");
        for (int n = 0; n < 100; n++)
        {
            b.Press();
            b.Step(.05f, true, true, true);
            b.Step(1, true, true, true);
            Check(b.Depth == 1, "hold");
            b.Step(.1f, true, false, true);
            b.Step(.1f, true, true, true);
            Check(b.Depth == 0, "drag cancel");
            b.Step(.1f, false, true, true);
            Check(b.Hover == 0 && b.Depth == 0, "disabled");
        }
        b.Press(true);
        b.Step(.05f, false, true, false);
        Check(b.Confirmation > 0 && b.Depth == 1, "success on disabled face");
        b.Step(.21f, false, true, false);
        Check(b.Confirmation == 0 && b.Depth == 0, "release");
        foreach (var size in new[] { (960,540), (1280,720), (1366,768), (1920,1080), (3440,1440), (1024,768) })
        {
            float scale = CasinoConsole.ViewportScale(size.Item1, size.Item2);
            var panel = CasinoConsole.LiveTableArea(size.Item1 / scale, size.Item2 / scale);
            foreach (var skill in new[] { SlotMachineSkill.PayoutSkim, SlotMachineSkill.PlantGuests })
            {
                var rect = CasinoConsole.SlotSkillButton(panel.height, skill);
                var screen = (panel.position + rect.center) * scale;
                Check(rect.Contains(screen / scale - panel.position) && rect.yMax < panel.height, "skill hit");
            }
        }
    }

    static void TestEdge()
    {
        var session = CasinoSession.CreatePractice();
        var console = new CasinoConsole();
        var panel = console.SlotFeedback;
        var game = session.SlotMachine;
        var normal = Color.white;
        Check(panel.Tint(Field.Base, normal) == normal && panel.BaseOffset == 0, "silent entry");
        double oldNet = game.ExpectedNetChipsPerSecond;
        Check(console.TryAdjustSlotEdge(session, 1) && panel.BaseOffset < 0, "increase");
        Check(panel.Tint(Field.Traffic, normal) == SlotPanelFeedback.Decrease &&
            panel.Tint(Field.Net, normal) == SlotPanelFeedback.Increase, "direction");
        panel.Tick(.07f, game.ActiveSkill);
        double partial = panel.Display(Field.Net, game.ExpectedNetChipsPerSecond);
        double traffic = panel.Display(Field.Traffic, game.CurrentTraffic);
        Check(partial > oldNet && partial < game.ExpectedNetChipsPerSecond, "interpolation");
        Check(console.TryAdjustSlotEdge(session, -1) && panel.BaseOffset > 0, "reverse");
        Check(panel.Display(Field.Net, game.ExpectedNetChipsPerSecond) == partial, "retarget");
        Check(panel.Display(Field.Traffic, game.CurrentTraffic) == traffic, "traffic retarget");
        Check(panel.Tint(Field.Traffic, normal) == normal && panel.Tint(Field.Target, normal) == SlotPanelFeedback.Increase,
            "target only");
        session.Tick(.6f);
        panel.Tick(.6f, game.ActiveSkill);
        Check(panel.Tint(Field.Traffic, normal) == normal && panel.BaseOffset == 0 &&
            panel.Display(Field.Net, game.ExpectedNetChipsPerSecond) == game.ExpectedNetChipsPerSecond, "live values");
        foreach (int step in new[] { -1, 1 })
        {
            for (int i = 0; i < 30; i++) console.TryAdjustSlotEdge(session, step);
            panel.Reset();
            Check(!console.TryAdjustSlotEdge(session, step) && panel.Tint(Field.Base, normal) == normal, "limit");
        }
        Check(panel.AllowSwitchSound(1) && !panel.AllowSwitchSound(1.01f) && panel.AllowSwitchSound(1.1f), "audio limit");
    }

    static void TestPurchase(SlotMachineSkill skill)
    {
        var session = CasinoSession.CreatePractice();
        var console = new CasinoConsole();
        var panel = console.SlotFeedback;
        int purchases = 0;
        int cost = session.SlotSkillTuning(skill).credits;
        panel.Purchased += (kind, module, before, after) =>
        {
            Check(kind == skill && module == SlotPanelFeedback.Module(skill), "module");
            Check(before.Active == SlotMachineSkill.None && after.Active == skill && after.EffectSeconds > 0, "activation");
            Check(before.Credits - after.Credits == cost && after.Exposure > before.Exposure, "paid snapshot");
            purchases++;
        };
        session.SlotMachine.TrySetHouseEdge(27);
        int start = session.Credits;
        Check(console.TryBuySlotSkill(session, skill) && !console.TryBuySlotSkill(session, skill), "exactly once");
        Check(purchases == 1 && session.Credits == start - cost, "one charge");
        if (skill == SlotMachineSkill.PayoutSkim)
        {
            console.TryAdjustSlotEdge(session, 1);
            Check(panel.Tint(Field.Effective, Color.white) == Color.white &&
                panel.Tint(Field.Return, Color.white) == Color.white, "capped edge");
        }
        panel.Reset();
        Check(panel.Button(SlotPanelFeedback.Module(skill)).Confirmation == 0, "reset");
        var poor = CasinoSession.CreatePractice();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object ledger = typeof(CasinoSession).GetField("state", flags).GetValue(poor);
        ledger.GetType().GetField("credits").SetValue(ledger, 0);
        Check(!console.TryBuySlotSkill(poor, skill) && purchases == 1 &&
            panel.Button(SlotPanelFeedback.Module(skill)).Confirmation == 0, "insufficient credits");
    }

    static void Main()
    {
        var cycle = CasinoSession.CreatePractice();
        cycle.SeatPatron(SlotMachineGame.AnchorId, 0);
        Check(!cycle.TryClaimSlotCycle(), "premature claim");
        cycle.Tick(20);
        int ledger = cycle.HouseProfit;
        Check(cycle.TryClaimSlotCycle() && !cycle.TryClaimSlotCycle() && cycle.HouseProfit == ledger &&
            cycle.SlotCycleProgress == 0 && cycle.Run.HasOffer, "single cycle claim");
        TestButton();
        TestEdge();
        TestPurchase(SlotMachineSkill.PayoutSkim);
        TestPurchase(SlotMachineSkill.PlantGuests);
        Console.WriteLine("PASS slot button states, 6 viewports, limits, live values, rapid retarget, purchases and resets");
    }
}
