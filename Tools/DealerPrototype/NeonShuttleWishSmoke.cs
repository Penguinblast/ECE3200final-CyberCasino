#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CyberCasino.GuestBehavior;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Copy into Assets in a project named NeonShuttleValidation-*.
// Run with -batchmode -neonShuttleWishSmoke -executeMethod NeonShuttleWishSmoke.Run and omit -quit.
public sealed class NeonShuttleWishSmoke : MonoBehaviour
{
    const string LobbyScene = "Assets/CasinoFloor/CasinoLobby.unity";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    static bool IsIsolated => Application.productName.StartsWith("NeonShuttleValidation-", StringComparison.Ordinal);
    static string SavePath => Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json");

    public static void Run()
    {
        Require(IsIsolated && EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == LobbyScene),
            "Use the configured lobby in an isolated validation project.");
        EditorSceneManager.OpenScene(LobbyScene);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        if (!IsIsolated || !Environment.GetCommandLineArgs().Contains("-neonShuttleWishSmoke")) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(SavePath, SaveFixture(visitor: 4, collectorWishes: 6));
        var host = new GameObject("Neon Shuttle wish smoke");
        DontDestroyOnLoad(host);
        host.AddComponent<NeonShuttleWishSmoke>();
    }

    IEnumerator Start()
    {
        IEnumerator checks = CheckMirror();
        while (true)
        {
            object next;
            try
            {
                if (!checks.MoveNext()) break;
                next = checks.Current;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
                yield break;
            }
            yield return next;
        }
        Debug.Log("NEON_SHUTTLE_WISH_PASS old saves, mirror booking, reload routing, guest binding, ordinary and rare targets, audit, receipt");
        EditorApplication.Exit(0);
    }

    static IEnumerator CheckMirror()
    {
        CheckLegacyAndOrdinaryWishes();
        var network = GetNetwork();
        var ledger = network.Session;
        var anchors = Object.FindObjectsOfType<CasinoAnchor>();
        var restroom = anchors.Single(anchor => anchor.anchorId == "room.restroom");
        var mirror = anchors.Single(anchor => anchor.anchorId == "device.mirror");
        network.Connect(restroom);
        float deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Zone == "restroom" && network.Panel == "", "Enter the restroom using the live map.");
        network.Connect(mirror);
        deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == "mirror" && !ledger.WishActive && ledger.WishTable == "table.poker" &&
            ledger.NeonShuttleWishAction == "Cash out at 3× or higher", "The mirror previews the rare booking goal beside the legacy offer.");
        ledger.MirrorOccupied = true;
        int credits = ledger.Credits, offering = ledger.Offering;
        Require(ledger.TryAcceptNeonShuttleWish() && ledger.WishActive && ledger.VisitorName == "Kit" &&
            ledger.WishTable == NeonShuttleGame.AnchorId && ledger.HasRareWishAt(NeonShuttleGame.AnchorId) &&
            ledger.Credits == credits + offering, "Booking the mirror wish changes its destination and pays one offering.");
        Require(!ledger.TryAcceptNeonShuttleWish(), "An active booking cannot be accepted again.");
        ledger.AcceptWish();
        Require(ledger.Credits == credits + offering && ledger.WishTable == NeonShuttleGame.AnchorId,
            "The original accept action cannot overwrite an active booking.");

        SceneManager.LoadScene(LobbyScene);
        yield return null;
        yield return null;
        network = GetNetwork();
        ledger = network.Session;
        var shuttle = Object.FindObjectsOfType<CasinoAnchor>().Single(anchor => anchor.anchorId == NeonShuttleGame.AnchorId);
        Require(ledger.WishActive && ledger.WishTable == NeonShuttleGame.AnchorId &&
            ledger.WishAction == "Cash out at 3× or higher" && ledger.VisitorSuccesses == 6 &&
            ledger.FavouriteTable(4) == "table.poker" && network.ActiveWishAnchor == shuttle,
            "Reload preserves the destination and goal while routing the map to the shuttle without changing the collector's rotation.");

        network.Connect(shuttle);
        deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == NeonShuttleTable.PanelId && network.HandleRulesKey(), "Enter the booked machine and dismiss first-visit rules.");
        var table = Field<NeonShuttleTable>(network, "neonShuttle");
        var guests = Field<GuestTableSession>(table, "guests");
        var roster = guests.GetSnapshot().Guests;
        GuestState target = roster[0];
        Require(target.Name == "Kit" && ledger.SeatName(NeonShuttleGame.AnchorId) == target.Name &&
            Field<string>(table, "wishGuestId") == target.Id && table.State.Riders[0].IsWishGuest,
            "The first reserved seat binds the actual wish guest ID.");

        NeonShuttleGame otherSignature = SettledRound(target.Id, roster[1].Id, roster[2].Id, targetGate: 2, otherGate: 3);
        Require(otherSignature.Results[0].NetChips > 0 && otherSignature.Results[1].CashOutGateNumber == 3 &&
            ledger.RecordNeonShuttle("other-signature", otherSignature, target.Id) &&
            ledger.WishActive && ledger.VisitorSuccesses == 6,
            "Another guest's 3× result cannot fulfil Kit's rare wish even when Kit has a net gain.");
        Require(ledger.ChooseUpgrade(ledger.Run.choices[0]), "Continue after the non-qualifying round.");

        guests = SeatAuditRiders(ledger.SeatName(NeonShuttleGame.AnchorId));
        typeof(NeonShuttleTable).GetField("guests", Instance).SetValue(table, guests);
        typeof(NeonShuttleTable).GetField("guestSnapshot", Instance).SetValue(table, guests.GetSnapshot());
        typeof(NeonShuttleTable).GetMethod("OpenBetting", Instance).Invoke(table, null);
        target = guests.GetSnapshot().Guests[0];
        var voided = NaturalRound();
        SetGame(table, voided);
        PrimeObserver(guests, target);
        LockAndStart(table);
        Require(voided.Bets.Single(bet => bet.GuestId == target.Id).TargetGateNumber == 3,
            "The bound rare-wish guest locks a gate-three target.");
        table.Tick(3 * (NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks) * NeonShuttleGame.StepSeconds);
        Require(voided.ClearedGateCount == 3 && voided.Bets.Single(bet => bet.GuestId == target.Id).CashOutGateNumber == 3 &&
            ledger.WishActive && table.RequestDelay(4), "A locked 3× payout is provisional until the shared ride settles.");
        table.Tick(NeonShuttleGame.StepSeconds);
        Require(table.HasInspection && table.RequestInspectionResolution(confirmed: true), "Confirm tampering in the booked round.");
        table.Tick(0);
        var afterVoid = new CasinoSession(SavePath);
        Require(voided.Phase == NeonShuttlePhase.Voided && !ledger.RecordNeonShuttle("voided-wish", voided, target.Id) &&
            ledger.WishActive && ledger.VisitorSuccesses == 6 && ledger.Run.strikes == 1 &&
            afterVoid.WishActive && afterVoid.WishTable == NeonShuttleGame.AnchorId && afterVoid.VisitorSuccesses == 6 &&
            !ledger.RoundReceipt.Contains("Wish fulfilled at") && !ledger.RoundReceipt.Contains("应验 ·"),
            "A confirmed audit leaves the wish and its saved override outstanding.");

        network.Back();
        Require(network.Panel == "" && network.ActiveWishAnchor == shuttle, "A void returns to the same active map destination.");
        network.Connect(shuttle);
        deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == NeonShuttleTable.PanelId, "Reopen the booked machine.");
        string newTargetId = Field<string>(table, "wishGuestId");
        Require(newTargetId != target.Id && Field<GuestTableSession>(table, "guests").GetSnapshot().Guests[0].Id == newTargetId,
            "Re-entering binds the newly seated instance of the same visitor.");
        var fulfilled = NaturalRound();
        SetGame(table, fulfilled);
        LockAndStart(table);
        table.Tick(NeonShuttleGame.GateCount * (NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks) *
            NeonShuttleGame.StepSeconds);
        Require(fulfilled.Results.Single(result => result.GuestId == newTargetId).CashOutGateNumber == 3 &&
            !ledger.WishActive && ledger.VisitorName == "Vale" && ledger.FavouriteTable(4) == "table.blackjack" &&
            network.ActiveWishAnchor == null, "Kit's own 3× return grants the wish and the six-table rotation advances normally.");
        var afterGrant = new CasinoSession(SavePath);
        Require(!afterGrant.WishActive && afterGrant.WishTable == "table.vip" && afterGrant.FavouriteTable(4) == "table.blackjack",
            "A fulfilled booking removes the active override from the saved ledger.");
        CheckReceiptTranslations(afterGrant);
    }

    static void CheckLegacyAndOrdinaryWishes()
    {
        var oldActive = Fixture(visitor: 4, collectorWishes: 7, active: true);
        Require(oldActive.WishActive && oldActive.WishTable == "table.blackjack" &&
            oldActive.WishAction == "Natural blackjack" && !oldActive.TryAcceptNeonShuttleWish(),
            "An active old save with no override keeps its legacy blackjack wish.");
        var oldOffer = Fixture(visitor: 4, collectorWishes: 5);
        oldOffer.AcceptWish();
        Require(oldOffer.WishActive && oldOffer.WishTable == "table.vip" && oldOffer.WishAction == "Royal flush",
            "The original acceptance flow still uses the collector's six-table rotation.");

        var ordinary = Fixture(visitor: 0);
        Require(ordinary.NeonShuttleWishAction == "Finish with a net chip gain" && ordinary.TryAcceptNeonShuttleWish() &&
            ordinary.WishAction == "Finish with a net chip gain", "Mara's booking shows its ordinary goal before and after acceptance.");
        var breakEven = SettledRound("target", "other", "third", targetGate: 1, otherGate: 3, targetChips: int.MaxValue);
        Require(breakEven.Results[0].CashOutGateNumber == 1 && breakEven.Results[0].NetChips == 0 &&
            ordinary.RecordNeonShuttle("break-even", breakEven, "target") && ordinary.WishActive &&
            ordinary.ChooseUpgrade(ordinary.Run.choices[0]), "Returning exactly the stake does not satisfy an ordinary wish.");
        var earlyWin = SettledRound("target", "other", "third", targetGate: 1, otherGate: 2);
        Require(earlyWin.Results[0].NetChips > 0 && ordinary.RecordNeonShuttle("early-gain", earlyWin, "target") &&
            !ordinary.WishActive && ordinary.VisitorName == "Dex", "A positive net on gate one satisfies an ordinary wish.");
    }

    static void CheckReceiptTranslations(CasinoSession session)
    {
        int previous = PlayerPrefs.GetInt(CasinoLanguage.PreferenceKey, 0);
        try
        {
            PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 1);
            Require(session.RoundReceipt.Contains("Kit · Wish fulfilled at Neon Shuttle · Cash out at 3× or higher") &&
                CasinoLanguage.T("Book Neon Shuttle") == "Book Neon Shuttle", "English receipt and booking caption are available.");
            PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
            Require(session.RoundReceipt.Contains("基特 · 在霓虹穿梭应验 · 以至少 3 倍兑现") &&
                CasinoLanguage.T("Book Neon Shuttle") == "约到霓虹穿梭", "Chinese receipt and booking caption are available.");
        }
        finally { PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, previous); }
    }

    static void PrimeObserver(GuestTableSession guests, GuestState observer)
    {
        var ids = new[] { observer.Id };
        for (int i = 0; i < 120 &&
            guests.GetSnapshot().Guests.Single(guest => guest.Id == observer.Id).Alertness < 58m; i++)
            guests.ObserveAction("wish-smoke-prime-" + i, ids, 1);
    }

    static GuestTableSession SeatAuditRiders(string reservedName)
    {
        var options = new[] { new BetOption(NeonShuttleGame.BetOptionId, BetRisk.Standard) };
        for (int seed = 0; seed < 128; seed++)
        {
            var guests = new GuestTableSession(NeonShuttleGame.AnchorId, RouletteTable.Catalog, NeonShuttleGame.GuestCount,
                options, seed, reservedName);
            var probe = NaturalRound();
            string targetId = guests.GetSnapshot().Guests[0].Id;
            if (probe.TryLockBets(guests, targetId) && probe.Bets.Any(bet => bet.TargetGateNumber == 4))
                return guests;
        }
        throw new InvalidOperationException("Could not seat a rider who continues to gate four.");
    }

    static NeonShuttleGame NaturalRound() => new NeonShuttleGame(new[] { NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });

    static NeonShuttleGame SettledRound(string target, string other, string third, int targetGate, int otherGate,
        int targetChips = 400)
    {
        var game = NaturalRound();
        Require(game.TryPlaceBet(target, 20, targetChips) && game.TryPlaceBet(other, 20, 400) &&
            game.TryPlaceBet(third, 20, 400) && game.TryLockBets() && game.TryStart(), "Start the controlled payout fixture.");
        for (int gate = 1; gate <= Math.Max(targetGate, otherGate); gate++)
        {
            for (int tick = 0; tick < NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks; tick++) game.AdvanceStep();
            if (gate == 1) Require(game.TryCashOut(third, gate), "Lock the third guest early.");
            if (gate == targetGate) Require(game.TryCashOut(target, gate), "Lock the target guest.");
            if (gate == otherGate) Require(game.TryCashOut(other, gate), "Lock the other guest.");
        }
        return game;
    }

    static void LockAndStart(NeonShuttleTable table)
    {
        Require(table.RequestLockBets(), "Queue the real table lock.");
        table.Tick(0);
        Require(table.RequestStart(), "Queue the real table launch.");
        table.Tick(0);
    }

    static CasinoNetwork GetNetwork()
    {
        var network = Object.FindObjectOfType<CasinoNetwork>();
        network.SendMessage("OnApplicationFocus", true);
        network.SendMessage("OnApplicationPause", false);
        return network;
    }

    static CasinoSession Fixture(int visitor, int collectorWishes = 0, bool active = false)
    {
        string path = Path.Combine(Application.persistentDataPath, "neon-wish-" + Guid.NewGuid() + ".json");
        File.WriteAllText(path, SaveFixture(visitor, collectorWishes, active));
        return new CasinoSession(path);
    }

    static string SaveFixture(int visitor, int collectorWishes, bool active = false) =>
        "{\"version\":1,\"credits\":30,\"visitor\":" + visitor + ",\"tutorialStage\":0," +
        "\"fulfilled\":[0,0,0,0," + collectorWishes + ",0],\"wishActive\":" + (active ? "true" : "false") + "}";

    static void SetGame(NeonShuttleTable table, NeonShuttleGame game) =>
        typeof(NeonShuttleTable).GetField("game", Instance).SetValue(table, game);
    static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Instance).GetValue(owner);
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
