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

    static void CheckLever(string path)
    {
        var session = new CasinoSession(path);
        int before = session.Credits;
        Check(session.PullLever() && !session.PullLever(), "one pull at a time");
        session.Lever.middle = session.Lever.right = session.Lever.left;
        session.TickLever(1.5f);
        session.Save();
        session = new CasinoSession(path);
        Check(session.Credits == before && session.Lever.spinning, "pending jackpot resumes before settlement");
        session.TickLever(1f);
        Check(session.Credits == before + 300 && session.HouseProfit == 0 && session.SlotCycleProgress == 0,
            "manual jackpot pays the player only");
        session = new CasinoSession(path);
        session.TickLever(4);
        Check(session.Credits == before + 300 && !session.Lever.Busy, "reload never repeats a jackpot");
    }

    public static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        var s = new CasinoSession(path);
        Check(s.Credits == 200, "initial balance");
        CheckLever(Path.ChangeExtension(path, ".lever.json"));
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
