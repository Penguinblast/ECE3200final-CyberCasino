#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;

public static class CasinoEconomyChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        var s = new CasinoSession(path);
        Check(s.Credits == 200, "initial balance");
        var item = CasinoSession.Supply.Overtime;
        Check(s.TradeSupply(item, true) && s.Credits == 140, "buy");
        s = new CasinoSession(path);
        Check(s.Stock(item) == 1 && !s.UseSupply(item), "inventory and lock");
        s.AcceptMission();
        float before = s.MissionSeconds;
        Check(s.UseSupply(item) && s.MissionSeconds == before + 45 && !s.UseSupply(item), "consume");
        s = CasinoSession.CreatePractice();
        Check(s.RecordRouletteSpin("a", 300, false, 2, true) && !s.Run.HasOffer, "early spin");
        Check(!s.RecordRouletteSpin("a", 300, false, 2), "duplicate spin");
        Check(s.RecordRouletteSpin("b", 20, false, 4) && s.Credits == 200, "second spin");
        Check(s.RecordRouletteSpin("c", 30, false, 1) && s.Run.HasOffer && s.Credits == 440, "wheel pay");
        int balance = s.Credits;
        Check(s.RerollUpgrades() && s.Credits == balance, "reroll");
        for (int i = 1; i <= 8; i++)
        {
            Check(s.Run.choices.Distinct().Count() == 3, "offer");
            Check(s.ChooseUpgrade(s.Run.choices[0]), "choice");
            if (i < 8) Check(s.RecordPokerHand("p"+i, "table.poker", 200, false, false, false), "poker");
        }
        int expected = s.Credits + s.ExtractionBonus;
        Check(s.WithdrawRun() && s.Credits == expected && !s.WithdrawRun(), "extraction");
        UnityEngine.Debug.Log("ECONOMY CHECKS PASSED");
    }
}
#endif
