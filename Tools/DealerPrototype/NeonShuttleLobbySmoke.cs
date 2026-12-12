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
using Object = UnityEngine.Object;

// Copy into Assets in an isolated project with a product name starting with NeonShuttleValidation-.
// Run with -batchmode -neonShuttleLobbySmoke -executeMethod NeonShuttleLobbySmoke.Run and omit -quit.
public sealed class NeonShuttleLobbySmoke : MonoBehaviour
{
    const string LobbyScene = "Assets/CasinoFloor/CasinoLobby.unity";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    static bool IsIsolated => Application.productName.StartsWith("NeonShuttleValidation-", StringComparison.Ordinal);
    static string SavePath => Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json");

    public static void Run()
    {
        Require(IsIsolated && EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == LobbyScene),
            "Run against the configured build lobby in an isolated validation project.");
        EditorSceneManager.OpenScene(LobbyScene);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        if (!IsIsolated || !Environment.GetCommandLineArgs().Contains("-neonShuttleLobbySmoke")) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(SavePath, LedgerFixture(2));
        new GameObject("Neon Shuttle lobby smoke").AddComponent<NeonShuttleLobbySmoke>();
    }

    IEnumerator Start()
    {
        IEnumerator checks = CheckLobby();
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
        Debug.Log("NEON_SHUTTLE_LOBBY_PASS anchor, rules, pause, ledger and guests, rewards, exit, audit, contracts");
        EditorApplication.Exit(0);
    }

    static IEnumerator CheckLobby()
    {
        var network = Object.FindObjectOfType<CasinoNetwork>();
        network.SendMessage("OnApplicationFocus", true);
        var ledger = network.Session;
        var pause = Field<CasinoPauseMenu>(network, "pauseMenu");
        var table = Field<NeonShuttleTable>(network, "neonShuttle");
        var anchors = Object.FindObjectsOfType<CasinoAnchor>();
        var anchor = anchors.Single(node => node.anchorId == NeonShuttleGame.AnchorId);
        var ground = GameObject.Find("South Arcade Extension").GetComponent<SpriteRenderer>().bounds;
        var cabinet = anchor.GetComponent<SpriteRenderer>();
        Require(cabinet != null && cabinet.enabled && cabinet.sprite != null &&
            ground.Contains(anchor.transform.position) && network.FindTarget(anchor.transform.position) == anchor &&
            anchors.Where(node => node != anchor && node.anchorId.StartsWith("table.", StringComparison.Ordinal))
                .All(node => !node.HitRect.Overlaps(anchor.HitRect)),
            "The unique visible anchor occupies the south arcade without overlapping another table.");
        Require(!ledger.PlayTable(NeonShuttleGame.AnchorId, 0) &&
            CasinoRun.FitsTable(UpgradeId.NoiseProtocol, NeonShuttleGame.AnchorId) &&
            CasinoRun.FitsTable(UpgradeId.EmergencyPurge, NeonShuttleGame.AnchorId), "Use live wagers and applicable upgrades.");
        CheckLanguages(ledger, anchor);

        network.Connect(anchor);
        float deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == NeonShuttleTable.PanelId && pause.ShowingRules && table.CanLeave &&
            table.State.Phase == NeonShuttlePhase.Betting && table.State.Riders.Count == 3,
            "The live panel seats three guests and opens first-visit rules.");
        Require(network.HandleRulesKey() && !pause.IsOpen && !ledger.NeedsRules(NeonShuttleGame.AnchorId),
            "F1 dismisses the rules and records acknowledgement.");

        var game = NeonShuttlePreview.CreateGame(NeonShuttleDemo.NaturalPass);
        var guests = NeonShuttlePreview.CreateGuests(primeInspection: false);
        InjectRound(table, game, guests);
        string roundId = Field<string>(table, "roundId");
        network.SendMessage("OnApplicationFocus", true);
        network.SendMessage("OnApplicationPause", false);
        Require(table.RequestLockBets() && !table.RequestLockBets(), "Queue only one lock request.");
        deadline = Time.realtimeSinceStartup + 6f;
        while (game.Phase == NeonShuttlePhase.Betting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(game.Phase == NeonShuttlePhase.BetsLocked && game.Bets.Count == 3 && !table.CanLeave &&
            !network.CanMenuExit(false) && !network.CanMenuExit(true),
            $"Locked wagers prohibit all normal exit paths (phase={game.Phase}, bets={game.Bets.Count}, " +
            $"leave={table.CanLeave}, menu={pause.IsOpen}, focused={Field<bool>(network, "focused")}).");
        network.Back();
        Require(network.Panel == NeonShuttleTable.PanelId && pause.IsOpen, "Back cannot discard a locked round.");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(!pause.IsOpen && table.RequestStart() && !table.RequestStart(), "Resume and queue one launch.");
        network.SendMessage("OnApplicationFocus", false);
        yield return null;
        Require(game.Phase == NeonShuttlePhase.BetsLocked, "Focus loss freezes pending launch.");
        network.SendMessage("OnApplicationFocus", true);
        deadline = Time.realtimeSinceStartup + 6f;
        while (game.Phase == NeonShuttlePhase.BetsLocked && Time.realtimeSinceStartup < deadline) yield return null;
        Require(game.Phase == NeonShuttlePhase.Preparing && network.HandleRulesKey() && pause.ShowingRules,
            "The lobby update starts the round and F1 pauses it.");
        int ticks = game.PhaseTicks;
        yield return null;
        yield return null;
        Require(game.PhaseTicks == ticks && network.HandleRulesKey() && !pause.IsOpen, "Rules freeze and resume the same tick.");

        int profit = ledger.HouseProfit, successes = ledger.Run.successes;
        var openingChips = Chips(guests);
        table.Tick(NeonShuttleGame.GateCount * (NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks) *
            NeonShuttleGame.StepSeconds);
        Require(game.Phase == NeonShuttlePhase.Completed && table.IsShowingResult && table.CanLeave &&
            ledger.Run.HasOffer && ledger.Run.rewardTable == NeonShuttleGame.AnchorId &&
            ledger.Run.successes == successes + 1 && ledger.MissionProgress == 1 &&
            ledger.HouseProfit - profit == game.HouseNetChips &&
            openingChips.Sum() - Chips(guests).Sum() == game.HouseNetChips,
            "One result updates NPC balances, the casino ledger, the signature contract and the upgrade flow.");
        var closingChips = Chips(guests);
        int closingProfit = ledger.HouseProfit;
        table.Tick(20);
        guests.SettleRound(roundId, game.Settlements);
        Require(!ledger.RecordNeonShuttle(roundId, game) && closingChips.SequenceEqual(Chips(guests)) &&
            ledger.HouseProfit == closingProfit, "The round ID prevents duplicate guest and ledger settlement.");

        Require(table.RequestUpgrades() && !table.RequestUpgrades(), "Request the shared upgrade display once.");
        deadline = Time.realtimeSinceStartup + 6f;
        while (table.IsShowingResult && Time.realtimeSinceStartup < deadline) yield return null;
        Require(!table.IsShowingResult && ledger.Run.HasOffer, "The result hands off to the upgrade overlay.");
        Invoke(network, "ClaimUpgrade", ledger.Run.choices[0]);
        Require(!ledger.Run.HasOffer && !ledger.RecordNeonShuttle(roundId, game) &&
            !new CasinoSession(SavePath).RecordNeonShuttle(roundId, game), "Duplicate rejection survives claiming and reload.");
        Invoke(network, "ContinueAfterReward");
        Require(network.Panel == NeonShuttleTable.PanelId && table.State.Phase == NeonShuttlePhase.Betting &&
            Field<NeonShuttleGame>(table, "game") != game && Field<string>(table, "roundId") != roundId &&
            ReferenceEquals(Field<GuestTableSession>(table, "guests"), guests) && closingChips.SequenceEqual(Chips(guests)),
            "Continue opens a fresh unlocked round on the same machine with updated guest balances.");
        network.Back();
        Require(network.Panel == "" && network.Zone == "lobby" && table.State == null, "Back leaves an unlocked round.");

        network.Connect(anchor);
        deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == NeonShuttleTable.PanelId && !pause.IsOpen, "The acknowledged table reopens directly.");
        CheckForceClose(network, table);
        CheckAudit(network, table);
        CheckContracts();
    }

    static void CheckForceClose(CasinoNetwork network, NeonShuttleTable table)
    {
        var ledger = network.Session;
        var game = NeonShuttlePreview.CreateGame(NeonShuttleDemo.NaturalPass);
        var guests = NeonShuttlePreview.CreateGuests(primeInspection: false);
        InjectRound(table, game, guests);
        string roundId = Field<string>(table, "roundId");
        int openingProfit = ledger.HouseProfit;
        int[] openingChips = Chips(guests);
        Require(table.RequestLockBets(), "Lock the wagers in the live panel.");
        table.Tick(0);
        Require(table.RequestStart(), "Start the live crossing.");
        table.Tick(0);
        table.Tick(3.4);
        Require(table.RequestForceClose(1) && !ledger.HasRecordedRound(roundId) && game.Phase == NeonShuttlePhase.Running,
            "Live input locks the target without posting a result.");
        table.Tick((NeonShuttleGame.CrossingTicks - 20) * NeonShuttleGame.StepSeconds);
        Require(game.Phase == NeonShuttlePhase.Failed && table.HasCrashed && !ledger.HasRecordedRound(roundId),
            "The live ledger holds the result briefly after the collision.");
        table.Tick(.5);
        Require(table.HasCrashed && table.IsShowingResult && ledger.HasRecordedRound(roundId) &&
            ledger.HouseProfit - openingProfit == game.HouseNetChips &&
            openingChips.Sum() - Chips(guests).Sum() == game.HouseNetChips,
            "The collision posts one live ledger result and debits the unsettled riders once.");
        int[] closingChips = Chips(guests);
        table.Tick(.5);
        Require(!ledger.RecordNeonShuttle(roundId, game) && closingChips.SequenceEqual(Chips(guests)) &&
            new CasinoSession(SavePath).HasRecordedRound(roundId), "The forced result is idempotent across save and reload.");
        if (ledger.Run.HasOffer)
            Require(ledger.ChooseUpgrade(ledger.Run.choices[0]), "Resolve the live run offer before continuing.");
        table.ContinueAfterReward();
        Require(table.State.Phase == NeonShuttlePhase.Betting && table.State.ForcedCloseGate == null &&
            !table.Motion(1).ForcedClose && !Field<NeonShuttleGame>(table, "game").HasUsedForceClose,
            "The live restart resets the lock and the skill use.");
    }

    static void CheckAudit(CasinoNetwork network, NeonShuttleTable table)
    {
        var ledger = network.Session;
        var game = NeonShuttlePreview.CreateGame(NeonShuttleDemo.NaturalPass);
        var guests = NeonShuttlePreview.CreateGuests(primeInspection: true);
        InjectRound(table, game, guests);
        string roundId = Field<string>(table, "roundId");
        var before = Chips(guests);
        int profit = ledger.HouseProfit, successes = ledger.Run.successes, strikes = ledger.Run.strikes;
        Require(table.RequestLockBets(), "Lock the audit fixture.");
        table.Tick(0);
        Require(table.RequestStart(), "Start the audit fixture.");
        table.Tick(0);
        table.Tick((NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks) * NeonShuttleGame.StepSeconds);
        Require(game.ClearedGateCount == 1 && game.Bets.Any(bet => bet.CashOutGateNumber == 1) &&
            table.RequestDelay(2), "Trigger inspection after a guest has already locked a return.");
        table.Tick(NeonShuttleGame.StepSeconds);
        Require(table.HasInspection && !network.CanMenuExit(false) && !network.CanMenuExit(true) &&
            table.RequestInspectionResolution(confirmed: true) && !table.RequestInspectionResolution(confirmed: true),
            "Pending audit overrides normal exit and confirmation queues once.");
        table.Tick(0);
        table.Tick(10);
        Require(!table.RequestInspectionResolution(confirmed: true) && game.Phase == NeonShuttlePhase.Voided &&
            game.Settlements.Count == 0 && !game.Bets.Any(bet => bet.CashOutGateNumber.HasValue) &&
            ledger.HouseProfit == profit && ledger.Run.successes == successes && ledger.Run.strikes == strikes + 1 &&
            !ledger.Run.HasOffer && before.SequenceEqual(Chips(guests)) && !ledger.RecordNeonShuttle(roundId, game),
            "Confirmation voids all returns and records a single strike without payment or upgrades.");
        network.Back();
        Require(network.Panel == "" && table.State == null, "The confirmed void unlocks normal return to the lobby.");
    }

    static void CheckContracts()
    {
        var clean = ContractLedger(7);
        var examined = ContractLedger(7);
        var arcade = ContractLedger(6);
        var signature = ContractLedger(2);
        var early = BuildResult(2);
        var exactlyThree = BuildResult(3);
        var fail = BuildResult(0);
        examined.NoteInspection();
        Require(clean.RecordNeonShuttle("clean", early) && !clean.MissionActive &&
            examined.RecordNeonShuttle("examined", early) && examined.MissionActive,
            "A clean round qualifies, and an inspected round does not.");
        Require(fail.HouseNetChips > 0 && arcade.RecordNeonShuttle("arcade", fail) &&
            arcade.MissionActive && arcade.MissionProgress == 0 && !arcade.ContractScope(0).Contains("Neon"),
            "The Duck Race / Pinball contract stays exclusive to those machines.");
        Require(signature.RecordNeonShuttle("early", early) && signature.MissionProgress == 0 &&
            signature.ChooseUpgrade(signature.Run.choices[0]) && signature.RecordNeonShuttle("three", exactlyThree) &&
            signature.MissionProgress == 1 && exactlyThree.Results.Count(result => result.CashOutGateNumber >= 3) == 1,
            "One guest locking exactly 3× qualifies for the signature while gate two does not.");
    }

    static NeonShuttleGame BuildResult(int gate)
    {
        var game = new NeonShuttleGame(new[] { gate == 0 ? NeonShuttleGame.HardCloseTick : NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick, NeonShuttleGame.NaturalPassTick });
        foreach (string guest in new[] { "a", "b", "c" })
            Require(game.TryPlaceBet(guest, 20, 400), "Place the contract wager.");
        Require(game.TryLockBets() && game.TryStart(), "Start the contract fixture.");
        const int leg = NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks;
        for (int i = 0; i < leg * Math.Max(1, gate); i++)
        {
            game.AdvanceStep();
            if (i == leg - 1 && gate > 0)
                Require(game.TryCashOut("b", 1) && game.TryCashOut("c", 1), "Two guests cash out early.");
        }
        if (gate > 0) Require(game.TryCashOut("a", gate), "The remaining guest chooses the tested multiplier.");
        return game;
    }

    static void CheckLanguages(CasinoSession session, CasinoAnchor anchor)
    {
        int previous = PlayerPrefs.GetInt(CasinoLanguage.PreferenceKey, 0);
        var rules = typeof(CasinoPauseMenu).GetMethod("Rules", BindingFlags.Static | BindingFlags.NonPublic);
        try
        {
            PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
            Require(CasinoLanguage.T(anchor.displayName) == "\u9713\u8679\u7a7f\u68ad" &&
                ((string)rules.Invoke(null, new object[] { anchor.anchorId })).Contains("强制落闸"),
                "Chinese cabinet label and rules are available.");
            PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 1);
            Require(CasinoLanguage.T(session.TableName(anchor.anchorId)) == "Neon Shuttle" &&
                ((string)rules.Invoke(null, new object[] { anchor.anchorId })).Contains("Force Close"),
                "English cabinet label and rules are available.");
        }
        finally { PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, previous); }
    }

    static CasinoSession ContractLedger(int contract)
    {
        string path = Path.Combine(Application.persistentDataPath, "neon-contract-" + contract + "-" + Guid.NewGuid() + ".json");
        File.WriteAllText(path, LedgerFixture(contract));
        return new CasinoSession(path);
    }

    static string LedgerFixture(int contract) => "{\"version\":1,\"credits\":30,\"houseProfit\":12," +
        "\"tutorialStage\":0,\"contract\":" + contract + ",\"missionActive\":true,\"seconds\":95," +
        "\"slotMachine\":{\"houseEdgePercent\":" + SlotMachineGame.MaxHouseEdgePercent + "}}";

    static void InjectRound(NeonShuttleTable table, NeonShuttleGame game, GuestTableSession guests)
    {
        typeof(NeonShuttleTable).GetField("game", Instance).SetValue(table, game);
        typeof(NeonShuttleTable).GetField("guests", Instance).SetValue(table, guests);
    }

    static int[] Chips(GuestTableSession guests) => guests.GetSnapshot().Guests.Select(guest => guest.Chips).ToArray();
    static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Instance).GetValue(owner);
    static void Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Instance).Invoke(owner, args);

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
