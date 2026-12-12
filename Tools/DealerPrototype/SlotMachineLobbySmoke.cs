#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Copy into Assets in an isolated project named SlotMachineValidation-*.
// Launch with -batchmode -executeMethod SlotMachineLobbySmoke.Run and omit -quit.
// Add -slotQuickControlsOnly to run only the lobby foldout checks.
public sealed class SlotMachineLobbySmoke : MonoBehaviour
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    const string LobbyScene = "Assets/CasinoFloor/CasinoLobby.unity";
    static string SavePath => Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json");
    static bool IsIsolated => Application.productName.StartsWith("SlotMachineValidation-", StringComparison.Ordinal);
    static bool QuickControlsOnly => Environment.GetCommandLineArgs().Contains("-slotQuickControlsOnly");

    public static void Run()
    {
        Require(IsIsolated, "Use an isolated SlotMachineValidation-* project");
        EditorSceneManager.OpenScene(LobbyScene);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if (!IsIsolated) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(SavePath, LegacySave());
        var host = new GameObject("Slot machine lobby smoke");
        DontDestroyOnLoad(host);
        host.AddComponent<SlotMachineLobbySmoke>();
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
        Debug.Log((QuickControlsOnly ? "SLOT_QUICK_CONTROLS_PASS " : "SLOT_MACHINE_LOBBY_PASS ") + Application.unityVersion);
        EditorApplication.Exit(0);
    }

    static void CheckLedger()
    {
        string path = Path.Combine(Application.persistentDataPath, "slot-smoke-ledger.json");
        File.WriteAllText(path, LegacySave());
        var legacy = new CasinoSession(path);
        Require(legacy.HouseProfit == 12 && legacy.Credits == 21 && legacy.SlotMachine.HouseEdgePercent == 10,
            "A version-one save without slot state retains its ledger and opens the default machine");
        legacy.Tick(3);
        var batch = new CasinoSession(path);
        Require(batch.SlotMachine.Capture().spinsSettled == 2 && batch.HouseProfit == legacy.HouseProfit,
            "Idle-lobby progression and settlement batch-save without a mission or cooldown");

        int jackpotSeed = Enumerable.Range(0, 10000).First(seed => new System.Random(seed).Next(100) == 99);
        string slot = ",\"slotMachine\":" + JsonUtility.ToJson(new SlotMachineGame(jackpotSeed).Capture());
        File.WriteAllText(path, LegacySave(",\"missionActive\":true,\"seconds\":90,\"progress\":40" + slot));
        var beforeSave = new CasinoSession(path);
        beforeSave.Tick(1.125f);
        Require(beforeSave.HouseProfit == -6 && beforeSave.MissionProgress == 22 && beforeSave.Credits == 21 &&
            !beforeSave.Run.active && !File.ReadAllText(path).Contains("\"houseProfit\":-6"),
            "A real jackpot debits 18 chips from HOUSE and the net contract, before the periodic save");
        beforeSave.SlotMachine.TrySetHouseEdge(30);
        beforeSave.SlotMachine.TrySetHouseEdge(12);
        beforeSave.Tick(0.5f);
        beforeSave.Save();
        var loaded = new CasinoSession(path);
        Require(loaded.HouseProfit == -6 && loaded.MissionProgress == 22 && loaded.SlotMachine.HouseEdgePercent == 12 &&
            loaded.SlotMachine.Capture().spinsSettled == 1 && Near(loaded.SlotMachine.CurrentTraffic, 0.1) &&
            Near(loaded.SlotMachine.BetProgress, 0.025) && loaded.SlotMachine.RecentNetChips == -18 &&
            loaded.SlotMachine.GetRecentPayout(0).PayoutChips == 20,
            "Loading restores the settled ledger, recent payouts and partial recovery without replay");
        beforeSave.Tick(10);
        loaded.Tick(10);
        Require(loaded.HouseProfit == beforeSave.HouseProfit && loaded.MissionProgress == beforeSave.MissionProgress &&
            Near(loaded.SlotMachine.BetProgress, beforeSave.SlotMachine.BetProgress), "Reloaded results match uninterrupted play");

        for (int contract = 1; contract <= 5; contract++)
        {
            File.WriteAllText(path, LegacySave(",\"wishActive\":true,\"missionActive\":true,\"seconds\":60,\"progress\":1,\"contract\":" + contract + slot));
            var other = new CasinoSession(path);
            other.Tick(1.125f);
            Require(other.MissionProgress == 1 && other.WishActive && !other.Run.active && other.HouseProfit == -6,
                "Slot profit bypasses other contract, wish, and run progression " + contract);
        }

        int winSeed = Enumerable.Range(0, 100).First(seed => new System.Random(seed).Next(100) < 53);
        slot = ",\"slotMachine\":" + JsonUtility.ToJson(new SlotMachineGame(winSeed).Capture());
        File.WriteAllText(path, LegacySave(",\"missionActive\":true,\"seconds\":0.25,\"progress\":58" + slot));
        var late = new CasinoSession(path);
        late.Tick(1.125f);
        Require(late.HouseProfit == 14 && late.Credits == 13 && late.Experience == 0,
            "A winning spin after a contract deadline still pays the house without completing the contract");
        File.WriteAllText(path, LegacySave(",\"missionActive\":true,\"seconds\":30,\"progress\":58" + slot));
        var complete = new CasinoSession(path);
        complete.Tick(1.125f);
        var savedComplete = new CasinoSession(path);
        Require(!savedComplete.MissionActive && savedComplete.Credits == 39 && savedComplete.Experience == 3 &&
            savedComplete.HouseProfit == 14 && !savedComplete.Run.HasOffer,
            "Slot net profit completes and saves the ordinary contract reward without an upgrade");
    }

    static void CheckSkillLedger()
    {
        string path = Path.Combine(Application.persistentDataPath, "slot-smoke-skills.json");
        var tuning = new SlotMachineSkillSettings { payoutSkim = new SlotMachineSkillTuning(3, 100, 35) };
        File.WriteAllText(path, LegacySave().Replace("\"credits\":21", "\"credits\":2"));
        var shortOnCredits = new CasinoSession(path, tuning);
        Require(!shortOnCredits.TryActivateSlotSkill(SlotMachineSkill.PayoutSkim) && shortOnCredits.Credits == 2 &&
            shortOnCredits.SlotMachine.ActiveSkill == SlotMachineSkill.None && shortOnCredits.SlotMachine.Exposure == 0,
            "A click without sufficient credits cannot activate a skill or charge the wallet");

        File.WriteAllText(path, LegacySave());
        var paid = new CasinoSession(path, tuning);
        paid.SlotMachine.TrySetHouseEdge(30);
        Require(!paid.TryActivateSlotSkill(SlotMachineSkill.PlantGuests) && paid.Credits == 21,
            "A disabled skill at zero target traffic leaves credits intact");
        paid.SlotMachine.TrySetHouseEdge(10);
        Require(paid.TryActivateSlotSkill(SlotMachineSkill.PayoutSkim) && paid.Credits == 18 && paid.SlotMachine.IsInspecting,
            "Successful activation charges once and full exposure starts an inspection");
        Require(!paid.TryActivateSlotSkill(SlotMachineSkill.PlantGuests) && paid.Credits == 18,
            "Inspection rejects the other skill without charging");
        paid.Tick(6);
        var restored = new CasinoSession(path, tuning);
        Require(restored.Credits == 18 && restored.HouseProfit == 12 && restored.SlotMachine.InspectionSecondsRemaining == 9 &&
            restored.SlotMachine.ActiveSkill == SlotMachineSkill.PayoutSkim && restored.SlotMachine.EffectSecondsRemaining == 20,
            "An inspection reloads with only its remaining time, its paid effect and the unchanged ledger");
        restored.Tick(12, choosingDestination: true);
        Require(restored.SlotMachine.InspectionSecondsRemaining == 9,
            "The existing destination pause also freezes the inspection clock");
        restored.Tick(9);
        Require(!restored.SlotMachine.IsInspecting && restored.SlotMachine.Exposure == 0 &&
            restored.SlotMachine.Capture().spinsSettled == 0 && restored.HouseProfit == 12,
            "Completing an inspection clears exposure without reflecting any bets in the ledger");
        restored.Tick(4);
        Require(restored.SlotMachine.Capture().spinsSettled == 1 && restored.SlotMachine.EffectSecondsRemaining == 16,
            "After inspection the paid skill and new wagers resume together");
    }

    static IEnumerator CheckLobby()
    {
        if (!QuickControlsOnly)
        {
            CheckLedger();
            CheckSkillLedger();
        }
        var network = Object.FindObjectOfType<CasinoNetwork>();
        var session = network.Session;
        network.SendMessage("OnApplicationFocus", true);
        yield return new WaitForSecondsRealtime(1.5f);
        Require(session.SlotMachine.Capture().spinsSettled >= 1 && !session.Run.active,
            "The real casino scene starts background operation in the lobby");

        var cabinet = Anchor(SlotMachineGame.AnchorId);
        var camera = Camera.main;
        Require(cabinet.GetComponent<SpriteRenderer>().sprite && network.FindTarget(cabinet.transform.position) == cabinet,
            "The distinct cabinet sprite and clickable scene anchor are imported");
        CheckSlotTranslations();
        IEnumerator quickControls = CheckSlotQuickControls(network, cabinet, camera);
        while (quickControls.MoveNext()) yield return quickControls.Current;
        if (QuickControlsOnly) yield break;

        float consoleScale = CasinoConsole.ViewportScale(Screen.width, Screen.height);

        Vector2 cabinetPointer = camera.WorldToScreenPoint(cabinet.transform.position);
        network.HandleFloorInput(cabinetPointer, primaryDown: true, escapeDown: false);
        yield return new WaitForSecondsRealtime(0.75f);
        Require(network.Panel == CasinoNetwork.SlotPanelId && !session.Run.active && !session.Run.HasOffer,
            "Selecting the cabinet opens the machine instead of starting a run");
        int credits = session.Credits;
        var panel = CasinoConsole.LiveTableArea(Screen.width / consoleScale, Screen.height / consoleScale);
        Vector2 skimButton = SlotSkillPointer(panel, consoleScale, SlotMachineSkill.PayoutSkim);
        Vector2 plantButton = SlotSkillPointer(panel, consoleScale, SlotMachineSkill.PlantGuests);
        network.HandleFloorInput(skimButton, primaryDown: true, escapeDown: false);
        Require(session.Credits == credits - 3 && session.SlotMachine.EffectiveHouseEdgePercent == 14 &&
            session.SlotMachine.GetPayoutChancePercent(0) == 57, "A real skill button charges once and applies the displayed effective odds");
        network.HandleFloorInput(skimButton, primaryDown: true, escapeDown: false);
        network.HandleFloorInput(plantButton, primaryDown: true, escapeDown: false);
        Require(session.Credits == credits - 3 && session.SlotMachine.ActiveSkill == SlotMachineSkill.PayoutSkim,
            "Repeated and overlapping skill clicks leave credits and the active effect intact");
        network.HandleFloorInput(cabinetPointer, primaryDown: false, escapeDown: true);
        double pausedProgress = session.SlotMachine.BetProgress;
        yield return new WaitForSecondsRealtime(0.25f);
        Require(network.Panel == CasinoNetwork.SlotPanelId && session.SlotMachine.BetProgress == pausedProgress,
            "Escape pauses the machine without disconnecting it");
        network.HandleFloorInput(cabinetPointer, primaryDown: false, escapeDown: true);
        Require(network.Panel == CasinoNetwork.SlotPanelId, "A second Escape resumes the same machine");
        network.Back();
        int afterExit = session.SlotMachine.Capture().spinsSettled;
        yield return new WaitForSecondsRealtime(1.5f);
        Require(network.Panel == "" && network.Zone == "lobby" && !session.Run.active &&
            session.SlotMachine.Capture().spinsSettled > afterExit && session.SlotMachine.RecentPayoutCount > 0,
            "Leaving the machine returns to the map while settlement and its recent payout list continue");

        network.SendMessage("OnApplicationFocus", false);
        double progress = session.SlotMachine.BetProgress;
        double skillTime = session.SlotMachine.EffectSecondsRemaining;
        yield return new WaitForSecondsRealtime(0.25f);
        Require(session.SlotMachine.BetProgress == progress && session.SlotMachine.EffectSecondsRemaining == skillTime,
            "Focus loss freezes slot progress and the active skill");
        network.SendMessage("OnApplicationFocus", true);
        network.SendMessage("OnApplicationPause", true);
        yield return new WaitForSecondsRealtime(0.25f);
        Require(session.SlotMachine.BetProgress == progress && session.SlotMachine.EffectSecondsRemaining == skillTime,
            "Application pause freezes slot progress and the active skill even while focused");
        network.SendMessage("OnApplicationPause", false);

        network.Connect(Anchor("room.office"));
        yield return new WaitForSecondsRealtime(0.75f);
        network.Connect(Anchor("device.computer"));
        yield return new WaitForSecondsRealtime(0.75f);
        int spins = session.SlotMachine.Capture().spinsSettled;
        yield return new WaitForSecondsRealtime(1.5f);
        Require(network.Panel == "manager" && session.SlotMachine.Capture().spinsSettled > spins,
            "Slots keep settling while the office computer is open");
        session.Save();
        var restored = new CasinoSession(SavePath);
        Require(session.SlotMachine.ActiveSkill == SlotMachineSkill.PayoutSkim && session.SlotMachine.EffectSecondsRemaining < skillTime &&
            Near(restored.SlotMachine.EffectSecondsRemaining, session.SlotMachine.EffectSecondsRemaining),
            "Navigating away does not restart the paid effect and saving keeps its exact remaining duration");
        network.Back();
        network.Back();
        yield return new WaitForSecondsRealtime(0.75f);

        network.Connect(Anchor(DiceTerminal.AnchorId));
        yield return new WaitForSecondsRealtime(0.75f);
        Require(network.Panel == DiceTerminal.PanelId && session.SlotMachine.ActiveSkill == SlotMachineSkill.PayoutSkim &&
            session.SlotMachine.EffectSecondsRemaining < restored.SlotMachine.EffectSecondsRemaining,
            "The effect continues with the same duration while another live table is open");
        network.HandleFloorInput(Vector2.zero, primaryDown: false, escapeDown: true);
        progress = session.SlotMachine.BetProgress;
        yield return new WaitForSecondsRealtime(0.25f);
        Require(session.SlotMachine.BetProgress == progress, "The dice pause menu freezes slot operation");
        network.HandleFloorInput(Vector2.zero, primaryDown: false, escapeDown: true);
        network.Back();

        network.Connect(Anchor(RouletteGame.AnchorId));
        yield return new WaitForSecondsRealtime(0.75f);
        Require(network.Panel == "roulette", "Open the live roulette panel");
        var roulette = Field<RouletteTable>(network, "roulette");
        var wheel = Field<RouletteGame>(roulette, "game");
        for (int spin = 1; spin <= RouletteGame.SpinsPerRound; spin++)
        {
            if (spin > 1) Invoke(roulette, "OpenBetting");
            if (wheel.NeedsGuests) wheel.RefillSeats();
            while (wheel.CanConfirmBet) wheel.ConfirmNextBet();
            Require(roulette.HandleSpinPointer(EventType.MouseDown, true) && roulette.HandleSpinPointer(EventType.MouseUp, true),
                "Start a real roulette spin through the table's input handler");
            if (spin == 2)
            {
                var slot = session.SlotMachine.Capture();
                int profit = session.HouseProfit;
                yield return new WaitForSecondsRealtime(2.5f);
                var after = session.SlotMachine.Capture();
                int newSpins = after.spinsSettled - slot.spinsSettled;
                int expectedDelta = new SlotMachineGame(slot).Tick(after.operatingSeconds - slot.operatingSeconds).Sum(result => result.HouseNetChips);
                Require(newSpins > 0 && session.HouseProfit == profit + expectedDelta && roulette.IsSpinning &&
                    session.RouletteSpinsCompleted == 1 && !session.Run.HasOffer && session.Run.successes == 0,
                    "Slot results reach HOUSE during the second live roulette spin without generating an upgrade");
            }
            float deadline = Time.realtimeSinceStartup + 12f;
            while (roulette.IsSpinning && Time.realtimeSinceStartup < deadline) yield return null;
            Require(wheel.CompletedSpins == spin, "The roulette series still settles each wheel result");
        }

        Require(session.Run.HasOffer && session.Run.successes == 1, "The completed roulette series keeps its own upgrade");
        progress = session.SlotMachine.BetProgress;
        yield return new WaitForSecondsRealtime(1.6f);
        Require(session.SlotMachine.BetProgress == progress, "Pending upgrades freeze slot operation");
        Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
        Require(!session.Run.HasOffer, "Claim the roulette upgrade");
        yield return new WaitForSecondsRealtime(0.25f);
        Require(session.SlotMachine.BetProgress == progress, "Choosing the next destination also freezes slot operation");
        Invoke(network, "ReturnAfterReward");

        spins = session.SlotMachine.Capture().spinsSettled;
        float resumeDeadline = Time.realtimeSinceStartup + 4f;
        while (session.SlotMachine.Capture().spinsSettled == spins && Time.realtimeSinceStartup < resumeDeadline)
            yield return null;
        Require(session.SlotMachine.Capture().spinsSettled > spins, "The lobby resumes slot operation after the upgrade flow");
        network.OpenPokerPractice();
        yield return new WaitForSecondsRealtime(0.4f);
        Require(SceneManager.GetActiveScene().name == "PokerTablePreview", "Enter the separate poker practice scene");
        var saved = new CasinoSession(SavePath);
        var snapshot = saved.SlotMachine.Capture();
        int savedProfit = saved.HouseProfit;
        yield return new WaitForSecondsRealtime(1.25f);
        var paused = new CasinoSession(SavePath);
        Require(paused.HouseProfit == savedProfit && paused.SlotMachine.Capture().spinsSettled == snapshot.spinsSettled &&
            paused.SlotMachine.BetProgress == snapshot.betProgress, "The practice scene does not advance or resettle slots");
        SceneManager.LoadScene(LobbyScene);
        float sceneDeadline = Time.realtimeSinceStartup + 5f;
        while (SceneManager.GetActiveScene().name != "CasinoLobby" && Time.realtimeSinceStartup < sceneDeadline)
            yield return null;
        Require(SceneManager.GetActiveScene().name == "CasinoLobby", "Return to the actual casino scene");
        var returnedNetwork = Object.FindObjectOfType<CasinoNetwork>();
        var returned = returnedNetwork.Session;
        Require(returned.HouseProfit == savedProfit && returned.SlotMachine.Capture().spinsSettled == snapshot.spinsSettled,
            "Re-entering the casino restores the machine from its scene exit snapshot");

        returnedNetwork.SendMessage("OnApplicationFocus", true);
        Field<SlotMachineSkillSettings>(returnedNetwork, "slotSkills").plantGuests.exposure = 100;
        returnedNetwork.Connect(Anchor(SlotMachineGame.AnchorId));
        yield return new WaitForSecondsRealtime(0.75f);
        consoleScale = CasinoConsole.ViewportScale(Screen.width, Screen.height);
        panel = CasinoConsole.LiveTableArea(Screen.width / consoleScale, Screen.height / consoleScale);
        plantButton = SlotSkillPointer(panel, consoleScale, SlotMachineSkill.PlantGuests);
        returnedNetwork.HandleFloorInput(plantButton, primaryDown: true, escapeDown: false);
        Require(returned.SlotMachine.IsInspecting && returned.SlotMachine.InspectionSecondsRemaining == 15,
            "A full exposure gauge starts a 15 second inspection from an actual skill press");
        returnedNetwork.SendMessage("OnApplicationPause", true);
        yield return new WaitForSecondsRealtime(0.25f);
        Require(returned.SlotMachine.InspectionSecondsRemaining == 15, "Application pause freezes the real scene inspection timer");
        returnedNetwork.SendMessage("OnApplicationPause", false);
        int inspectedSpinCount = returned.SlotMachine.Capture().spinsSettled;
        yield return new WaitForSecondsRealtime(1.5f);
        Require(returned.SlotMachine.InspectionSecondsRemaining < 15 && returned.SlotMachine.Capture().spinsSettled == inspectedSpinCount,
            "Foreground time advances the inspection and produces no wagers in the scene");
    }

    static string LegacySave(string fields = "") =>
        "{\"version\":1,\"credits\":21,\"houseProfit\":12,\"visitor\":0,\"fulfilled\":[0,0,0,0,0,0]" + fields + "}";

    static void CheckSlotTranslations()
    {
        int preference = PlayerPrefs.GetInt(CasinoLanguage.PreferenceKey);
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
        string chinese = CasinoLanguage.T("Slot machine") + CasinoLanguage.T("Recent payouts") + CasinoLanguage.T("Base house edge") +
            CasinoLanguage.T("Payout skim") + CasinoLanguage.T("Plant guests") + CasinoLanguage.F("Inspection · {0:0.0} s", 15);
        Require(chinese.StartsWith("老虎机最近派彩基础抽成返还截流托客带场停机检查") && chinese.All(CasinoLanguage.UiFont.HasCharacter),
            "The translated name, status and payout label use glyphs supplied by the casino font");
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 1);
        Require(CasinoLanguage.T("Slot machine") == "Slot machine" && CasinoLanguage.F("{0} chips", 2) == "2 chips",
            "Slot labels and formatted payout values switch to English");
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, preference);
    }

    static IEnumerator CheckSlotQuickControls(CasinoNetwork network, CasinoAnchor cabinet, Camera camera)
    {
        CheckSlotQuickLayout();
        var game = network.Session.SlotMachine;
        float scale = CasinoConsole.ViewportScale(Screen.width, Screen.height);
        float width = Screen.width / scale;
        Rect card = CasinoConsole.SlotQuickArea(width);
        Vector2 toggle = SlotQuickPointer(CasinoConsole.SlotQuickToggleArea(width).center, scale);
        Vector2 plus = SlotQuickPointer(card.position + new Vector2(227, 22), scale);
        Vector2 minus = SlotQuickPointer(card.position + new Vector2(155, 22), scale);
        var underCard = new GameObject("Slot quick controls click-through probe").AddComponent<CasinoAnchor>();
        underCard.anchorId = "table.slot-quick-probe";
        underCard.transform.position = camera.ScreenToWorldPoint(new Vector3(plus.x, plus.y, -camera.transform.position.z));
        underCard.hitSize = Vector2.one * 0.8f;
        var tables = Field<List<CasinoAnchor>>(network, "tables");
        tables.Insert(0, underCard);
        Require(camera.pixelRect.Contains(plus) && network.FindTarget(underCard.transform.position) == underCard,
            "The quick-control position would hit the underlying map without UI ownership");

        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(network.FocusedTarget == underCard.anchorId, "The controls start collapsed and their footprint belongs to the map");
        network.HandleFloorInput(toggle, primaryDown: true, escapeDown: false);
        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(network.FocusedTarget == "" && !network.IsConnecting, "Opening the panel gives the UI ownership of its footprint");
        network.HandleFloorInput(plus, primaryDown: true, escapeDown: false);
        Require(game.HouseEdgePercent == 11 && network.FocusedTarget == "" && !network.IsConnecting && network.Panel == "",
            "A press in the plus control raises the edge by one point without connecting to the map behind it");
        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(game.HouseEdgePercent == 11, "Hovering or releasing does not apply another step");
        network.HandleFloorInput(minus, primaryDown: true, escapeDown: false);
        Require(game.HouseEdgePercent == 10 && !network.IsConnecting,
            "The minus control lowers the edge by one point without opening a panel");
        network.HandleFloorInput(toggle, primaryDown: true, escapeDown: false);
        int hiddenSpins = game.Capture().spinsSettled;
        yield return new WaitForSecondsRealtime(1.5f);
        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(network.FocusedTarget == underCard.anchorId && game.Capture().spinsSettled > hiddenSpins,
            "The map gets its hit area back and slot data continues to update with the panel collapsed");
        network.HandleFloorInput(toggle, primaryDown: true, escapeDown: false);
        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(network.FocusedTarget == "", "The same toggle reopens the panel after a data refresh");

        network.HandleFloorInput(camera.WorldToScreenPoint(cabinet.transform.position), primaryDown: true, escapeDown: false);
        yield return new WaitForSecondsRealtime(0.75f);
        Require(network.Panel == CasinoNetwork.SlotPanelId, "The cabinet remains clickable while the quick controls are open");
        if (network.Session.NeedsRules(SlotMachineGame.AnchorId))
            network.HandleFloorInput(Vector2.zero, primaryDown: false, escapeDown: true);
        network.Back();
        network.HandleFloorInput(plus, primaryDown: false, escapeDown: false);
        Require(network.Panel == "" && network.FocusedTarget == underCard.anchorId,
            "Returning to the lobby collapses the quick controls again");
        tables.Remove(underCard);
        Destroy(underCard.gameObject);
    }

    static void CheckSlotQuickLayout()
    {
        foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(1440, 1080), new Vector2Int(2560, 1080) })
        {
            float scale = CasinoConsole.ViewportScale(size.x, size.y);
            float width = size.x / scale;
            Rect toggle = CasinoConsole.SlotQuickToggleArea(width);
            Rect card = CasinoConsole.SlotQuickArea(width);
            Require(toggle.yMin > 58 && card.yMin > toggle.yMax && card.yMax < size.y / scale - 48 &&
                card.xMax == toggle.xMax && toggle.xMax < width && card.xMin > width / 2 && card.width < 300,
                "The right-aligned compact panel and toggle fit between the HUD and footer at " + size);
        }
    }

    static Vector2 SlotQuickPointer(Vector2 position, float scale) =>
        new Vector2(position.x * scale, Screen.height - position.y * scale);

    static Vector2 SlotSkillPointer(Rect panel, float scale, SlotMachineSkill skill)
    {
        Vector2 position = (panel.position + CasinoConsole.SlotSkillButton(panel.height, skill).center) * scale;
        return new Vector2(position.x, Screen.height - position.y);
    }

    static CasinoAnchor Anchor(string id) => Object.FindObjectsOfType<CasinoAnchor>().Single(anchor => anchor.anchorId == id);
    static T Field<T>(object instance, string name) => (T)instance.GetType().GetField(name, PrivateInstance).GetValue(instance);
    static void Invoke(object instance, string method, params object[] args) => instance.GetType().GetMethod(method, PrivateInstance).Invoke(instance, args);
    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;
    static void Require(bool passed, string message) { if (!passed) throw new InvalidOperationException(message); }
}
#endif
