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

// Copy into Assets in an isolated project whose product name begins with DuckRaceValidation-.
// Launch Tuanjie with -batchmode -executeMethod DuckRaceLobbySmoke.Run and omit -quit.
public sealed class DuckRaceLobbySmoke : MonoBehaviour
{
    const string ScenePath = "Assets/CasinoFloor/CasinoLobby.scene";
    const string SaveName = "casino-hacker-v1.json";
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static string SavePath => Path.Combine(Application.persistentDataPath, SaveName);

    public static void Run()
    {
        if (!IsIsolatedProject()) throw new InvalidOperationException("Use a DuckRaceValidation- project copy");
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SetUpLegacySave()
    {
        if (!IsIsolatedProject()) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(SavePath, "{\"version\":1,\"credits\":21,\"houseProfit\":12,\"visitor\":4," +
            "\"fulfilled\":[0,0,0,0,6,0],\"wishActive\":true,\"contract\":1,\"missionActive\":true," +
            "\"seconds\":95,\"progress\":2,\"markedTables\":3,\"settledRounds\":[\"legacy-round\"]}");
        new GameObject("Duck race lobby smoke").AddComponent<DuckRaceLobbySmoke>();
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
        Debug.Log("DUCK_RACE_LOBBY_PASS " + Application.unityVersion);
        EditorApplication.Exit(0);
    }

    static IEnumerator CheckLobby()
    {
        CasinoNetwork network = Object.FindObjectOfType<CasinoNetwork>();
        Require(network && network.Zone == "lobby" && network.Panel == "", "Scene should open in the lobby");
        CasinoSession session = network.Session;
        Require(session.HouseProfit == 12 && session.MissionActive && session.MissionProgress == 2,
            "Legacy ledger and coverage bits should load");
        Require(session.WishActive && session.WishTable == "table.poker" && session.WishAction == "Royal flush",
            "The collector's seventh wish should still cycle to poker");

        CasinoAnchor anchor = Object.FindObjectsOfType<CasinoAnchor>().Single(node => node.anchorId == DuckRaceGame.AnchorId);
        Sprite mapSprite = anchor.GetComponent<SpriteRenderer>().sprite;
        Require(mapSprite && mapSprite.pixelsPerUnit == 24, "The lobby anchor should show the track sprite at the map's scale");
        Texture2D duck = Resources.Load<Texture2D>("DuckRaceDuck");
        Require(duck && duck.filterMode == FilterMode.Point, "The duck texture should import with point filtering");
        Require(network.FindTarget(anchor.transform.position) == anchor, "The duck table should have a reachable map hit area");
        AssertLocalization();
        CheckViewportLayout();
        network.Connect(anchor);
        float deadline = Time.realtimeSinceStartup + 5;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == DuckRaceTable.PanelId, "The map must connect to the live duck table");

        var table = Field<DuckRaceTable>(network, "duckRace");
        int profit = 12;
        for (int round = 1; round <= 3; round++)
        {
            var game = Field<DuckRaceGame>(table, "game");
            var before = Field<CyberCasino.GuestBehavior.GuestTableSnapshot>(table, "snapshot").Guests;
            Require(game.Phase == DuckRacePhase.Betting && before.Count == 2 && game.Bets.Count > 0 &&
                game.Bets.Count == before.Count(guest => !guest.HasLeft && guest.Chips >= 10),
                "Eligible NPCs should automatically place their wagers before a race");
            Require(!table.StartRace() && table.LockBets() && table.StartRace() && table.IsLaunching && !table.StartRace(),
                "Sealed wagers should start exactly one countdown");
            Require(table.TrySelectDuck(2) && !table.TrySelectDuck(5) && Field<int>(table, "selectedDuck") == 2 &&
                !table.TryUseSkill(DuckRaceSkill.MotorLimiter, 2) && game.ElapsedSeconds == 0,
                "A lane can be selected during the countdown while the ducks and skills wait for the signal");
            Require((string)Invoke(table, "Status") == "发令倒计时 3", "A newly started countdown should display three beats in Chinese");
            CasinoLanguage.Toggle();
            Require((string)Invoke(table, "Status") == "Starting in 3", "The live countdown should switch to English without restarting");
            CasinoLanguage.Toggle();
            network.Back();
            Require(network.Panel == DuckRaceTable.PanelId, "Returning to the lobby during a race should wait for settlement");

            // Batch mode has no focused Game view. Exercise the same focus callbacks as normal play.
            network.SendMessage("OnApplicationFocus", false);
            double pausedAt = game.ElapsedSeconds;
            yield return null;
            Require(game.ElapsedSeconds == pausedAt, "The race should pause with the unfocused game view");
            network.SendMessage("OnApplicationFocus", true);

            deadline = Time.realtimeSinceStartup + 20;
            while (!table.IsShowingResult && Time.realtimeSinceStartup < deadline) yield return null;
            Require(table.IsShowingResult && game.Phase == DuckRacePhase.Settled && game.WinningDuckNumber.HasValue,
                $"The network update should show the result. Phase {game.Phase}, elapsed {game.ElapsedSeconds:F2}, " +
                $"focus {Field<bool>(network, "focused")}, frame {Time.unscaledDeltaTime:F4}");
            Require(game.ElapsedSeconds > 6 && game.ElapsedSeconds < 8, "Race display should last around seven seconds");
            var after = Field<CyberCasino.GuestBehavior.GuestTableSnapshot>(table, "snapshot").Guests;
            Require(before.Sum(guest => guest.Chips) - after.Sum(guest => guest.Chips) == game.HouseNetChips,
                "The shared guest session must apply the same chip movements as the ledger");
            profit += (int)game.HouseNetChips;
            Require(session.HouseProfit == profit && session.LastResult.StartsWith("Duck Race / actual house net "),
                "The table must record actual house profit through the shared ledger");
            Require(session.MissionProgress == 3, "Duck Race should count once toward the coverage contract");
            Require(session.Run.choices.Length == 3 && session.Run.rewardTable == DuckRaceGame.AnchorId,
                "The shared run should offer three upgrades for Duck Race");
            var pending = new CasinoSession(SavePath);
            Require(pending.Run.HasOffer && pending.Run.rewardTable == DuckRaceGame.AnchorId,
                "Reopening a settled save should restore the pending Duck Race upgrade");

            table.ShowUpgrades();
            Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
            Require(!session.Run.HasOffer, "The network should allow claiming the shared upgrade");
            string roundId = Field<string>(table, "roundId");
            Require(!session.RecordDuckRace(roundId, game), "The live ledger should reject the same race ID twice");
            var reloaded = new CasinoSession(SavePath);
            Require(reloaded.HouseProfit == profit && !reloaded.RecordDuckRace(roundId, game) &&
                reloaded.WishTable == "table.poker", "The save should preserve IDs, legacy wishes and recorded profit");

            if (round < 3)
            {
                Invoke(network, "ContinueAfterReward");
                var nextGuests = Field<CyberCasino.GuestBehavior.GuestTableSnapshot>(table, "snapshot").Guests;
                if (after.Any(guest => !guest.HasLeft && guest.Chips >= 10))
                    Require(nextGuests.Select(guest => guest.Chips).SequenceEqual(after.Select(guest => guest.Chips)),
                        "Continuing should carry forward seated NPC bankrolls");
            }
            else Invoke(network, "ReturnAfterReward");
        }

        Require(network.Zone == "lobby" && network.Panel == "" && network.FindTarget(anchor.transform.position) == anchor,
            "The reward screen should return the player to the lobby map");
        CheckInterventions(network, anchor);
        CheckOtherTables(network);
    }

    static void CheckInterventions(CasinoNetwork network, CasinoAnchor anchor)
    {
        var session = network.Session;
        var table = OpenRace(network, anchor);
        var game = Field<DuckRaceGame>(table, "game");
        int strikes = session.Run.strikes;
        Require(table.TryUseSkill(DuckRaceSkill.MotorLimiter, 1), "The motor limiter should work during a live race");
        var initialAlertness = GuestSnapshot(table).Guests.Select(guest => guest.Alertness).ToArray();
        Require(initialAlertness.Any(alertness => alertness > 0) && !table.TryUseSkill(DuckRaceSkill.MotorLimiter, 4) &&
            initialAlertness.SequenceEqual(GuestSnapshot(table).Guests.Select(guest => guest.Alertness)),
            "The first skill raises alertness, and repeated clicks add no exposure");

        int steps = 0;
        while (game.Phase == DuckRacePhase.Racing && Progress(game).Max() < 0.90 && steps++ < 600)
            table.Tick((float)DuckRaceGame.StepSeconds);
        Require(game.Phase == DuckRacePhase.Racing && Progress(game).Max() >= 0.90, "The inspection fixture should reach the last part of the race");
        PrimeInspection(table);
        Require(table.TryUseSkill(DuckRaceSkill.SpareCapacitor, 2) && GuestSnapshot(table).PendingInspection != null,
            "A late intervention should trigger the shared inspection");
        var capacitor = game.GetIntervention(DuckRaceSkill.SpareCapacitor);
        double pausedAt = game.ElapsedSeconds;
        double[] pausedProgress = Progress(game);
        int houseProfit = session.HouseProfit;
        int credits = session.Credits;
        int cost = session.Run.Value(UpgradeId.EmergencyPurge);
        network.Back();
        table.Tick(30);
        Require(network.Panel == DuckRaceTable.PanelId && game.ElapsedSeconds == pausedAt &&
            Progress(game).SequenceEqual(pausedProgress) && game.RemainingSeconds(capacitor) == 2 && session.HouseProfit == houseProfit,
            "Inspection should freeze both clocks, block the normal exit and prevent settlement even just before the finish");
        Require(!table.TryUseSkill(DuckRaceSkill.SpareCapacitor, 3) && table.TryPurgeInspection() && !table.TryPurgeInspection() &&
            session.Credits == credits - cost && GuestSnapshot(table).PendingInspection == null,
            "Clearing should charge once and preserve the accepted skill target");
        Require(game.ElapsedSeconds == pausedAt && Progress(game).SequenceEqual(pausedProgress) &&
            game.RemainingSeconds(capacitor) == 2 && capacitor.DuckNumber == 2, "Clearing should resume the exact paused state");
        table.Tick(0.1f);
        Require(game.ElapsedSeconds > pausedAt && game.RemainingSeconds(capacitor) < 2,
            "The race and skill clocks should resume together after clearing");
        table.Tick(3);
        Require(game.Phase == DuckRacePhase.Settled && session.HouseProfit == houseProfit + game.HouseNetChips &&
            session.Run.strikes == strikes && session.Run.HasOffer, "A cleared race should settle and grant its normal upgrade");
        table.Tick(30);
        Require(session.HouseProfit == houseProfit + game.HouseNetChips && !table.TryPurgeInspection(),
            "Later frames and stale purge clicks cannot pay or charge again");
        table.ShowUpgrades();
        Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
        Invoke(network, "ReturnAfterReward");

        table = OpenRace(network, anchor);
        if (session.Credits > 0) Require(session.SpendCredits(session.Credits), "Set up the insufficient-credit fixture");
        PrimeInspection(table);
        Require(table.TryUseSkill(DuckRaceSkill.MotorLimiter, 1) && GuestSnapshot(table).PendingInspection != null,
            "Set up an inspection with no credits");
        Require(!table.TryPurgeInspection() && !table.TryPurgeInspection() && session.Credits == 0 && GuestSnapshot(table).PendingInspection != null,
            "Failed or repeated purge clicks must not clear or charge when credit is insufficient");
        CheckVoid(network, table, strikes, confirmed: true);

        table = OpenRace(network, anchor);
        Require(table.TryUseSkill(DuckRaceSkill.SpareCapacitor, 3), "Set up an active intervention before leaving mid-race");
        table.Tick(1);
        Require(GuestSnapshot(table).PendingInspection == null, "Voluntary exit should be tested outside inspection");
        CheckVoid(network, table, strikes + 1, confirmed: false);
    }

    static void CheckVoid(CasinoNetwork network, DuckRaceTable table, int strikesBefore, bool confirmed)
    {
        CasinoSession session = network.Session;
        var game = Field<DuckRaceGame>(table, "game");
        string roundId = Field<string>(table, "roundId");
        int credits = session.Credits, profit = session.HouseProfit, mission = session.MissionProgress;
        int wins = session.Run.successes;
        var chips = GuestSnapshot(table).Guests.Select(guest => guest.Chips).ToArray();
        Require(table.TryVoidRace() && !table.TryVoidRace(), "A confirmed or abandoned race should be voided only once");
        table.Tick(30);
        Require((GuestSnapshot(table).Failure != null) == confirmed && game.Phase == DuckRacePhase.Voided &&
            game.Settlements.Count == 0 && !session.RecordDuckRace(roundId, game), "A void race cannot pay out or be recorded");
        Require(GuestSnapshot(table).Guests.Select(guest => guest.Chips).SequenceEqual(chips) && session.Credits == credits &&
            session.HouseProfit == profit && session.MissionProgress == mission && session.Run.successes == wins &&
            session.Run.strikes == strikesBefore + 1 && !session.Run.HasOffer, "Voiding adds exactly one strike and no payout or upgrade");
        network.Back();
        Require(network.Panel == "" && network.Zone == "lobby" && !table.TryVoidRace(), "No void race remains after returning to the lobby");
        var reloaded = new CasinoSession(SavePath);
        Require(reloaded.Run.strikes == strikesBefore + 1 && reloaded.HouseProfit == profit && reloaded.Credits == credits &&
            !reloaded.Run.HasOffer, "The saved ledger must preserve the strike and the previous balances");
    }

    static DuckRaceTable OpenRace(CasinoNetwork network, CasinoAnchor anchor)
    {
        OpenTable(network, anchor.anchorId);
        var table = Field<DuckRaceTable>(network, "duckRace");
        Require(network.Panel == DuckRaceTable.PanelId && table.LockBets() && table.StartRace(), "Reopen and start the duck race");
        table.Tick(DuckRaceTable.CountdownSeconds);
        Require(!table.IsLaunching && ((string)Invoke(table, "Status")) == CasinoLanguage.T("Go!") &&
            Field<DuckRaceGame>(table, "game").ElapsedSeconds == 0, "The start signal must precede the first simulation tick");
        return table;
    }

    static void PrimeInspection(DuckRaceTable table)
    {
        var guests = Field<GuestTableSession>(table, "guests");
        var snapshot = guests.GetSnapshot();
        string[] observer = { snapshot.Guests[0].Id };
        const decimal target = DuckRaceGame.InspectionThreshold - 1.5m;
        for (int i = 0; i < 200 && snapshot.Guests[0].Alertness < target; i++)
        {
            guests.ObserveAction("smoke-prime-" + i, observer, 1);
            snapshot = guests.GetSnapshot();
        }
        Require(snapshot.Guests[0].Alertness >= target && snapshot.PendingInspection == null,
            "Prime guest alertness just below the shared inspection threshold");
        typeof(DuckRaceTable).GetField("snapshot", PrivateInstance).SetValue(table, snapshot);
    }

    static GuestTableSnapshot GuestSnapshot(DuckRaceTable table) => Field<GuestTableSnapshot>(table, "snapshot");

    static double[] Progress(DuckRaceGame game) => Enumerable.Range(1, DuckRaceGame.DuckCount).Select(game.GetProgress).ToArray();

    static void CheckViewportLayout()
    {
        foreach (var size in new[] { new Vector2Int(640, 360), new Vector2Int(1280, 720), new Vector2Int(1024, 768), new Vector2Int(1920, 720) })
        {
            float scale = CasinoConsole.ViewportScale(size.x, size.y);
            Rect table = CasinoConsole.LiveTableArea(size.x / scale, size.y / scale);
            Require(table.xMin * scale >= 0 && table.xMax * scale <= size.x + .01f &&
                table.yMin * scale >= 0 && table.yMax * scale <= size.y + .01f && table.height >= 570,
                "The scaled table, result cards and bottom controls should fit viewport " + size);
        }
        Debug.Log("DUCK_RACE_VIEWPORT_LAYOUT_PASS 640x360 1280x720 1024x768 1920x720");
    }

    static void CheckOtherTables(CasinoNetwork network)
    {
        CasinoSession session = network.Session;
        OpenTable(network, "table.poker");
        var poker = Field<PokerTerminal>(network, "poker");
        var hand = Field<DealerPrototype.DealerGame>(poker, "hand");
        int profit = session.HouseProfit, houseStack = hand.Bets.Stacks[2], allChips = hand.Bets.Stacks.Sum();
        for (int step = 0; step < 3000 && !session.Run.HasOffer; step++) poker.Tick(.1f);
        Require(hand.Phase == DealerPrototype.Phase.Finished && hand.Bets.Stacks.Sum() == allChips &&
            session.HouseProfit - profit == hand.Bets.Stacks[2] - houseStack, "Live poker should conserve chips and settle through the shared ledger");
        LeaveSettledTable(network);
        Debug.Log("POKER_LOBBY_REGRESSION_PASS");

        OpenTable(network, RouletteGame.AnchorId);
        var wheel = Field<RouletteTable>(network, "roulette");
        var roulette = Field<RouletteGame>(wheel, "game");
        for (int spin = 1; spin <= RouletteGame.SpinsPerRound; spin++)
        {
            while (roulette.CanConfirmBet) roulette.ConfirmNextBet();
            profit = session.HouseProfit;
            Require(wheel.HandleSpinPointer(EventType.MouseDown, true) && wheel.HandleSpinPointer(EventType.MouseUp, true),
                "A confirmed roulette wager should be accepted by the spin control");
            for (int step = 0; step < 40 && wheel.IsSpinning; step++) wheel.Tick(.2f);
            Require(!wheel.IsSpinning && roulette.CompletedSpins == spin && roulette.LastNumber.HasValue &&
                session.HouseProfit - profit == -roulette.LastSettlements.Sum(settlement => settlement.ChipDelta),
                "The physical roulette wheel should settle each spin once");
            if (spin < RouletteGame.SpinsPerRound) Invoke(wheel, "OpenBetting");
        }
        Require(roulette.SeriesComplete && session.RouletteSpinsCompleted == 0, "The completed roulette series should release its checkpoint");
        LeaveSettledTable(network);
        Debug.Log("ROULETTE_LOBBY_REGRESSION_PASS");

        OpenTable(network, DiceTerminal.AnchorId);
        var dice = Field<DiceTerminal>(network, "dice");
        var diceGame = Field<DealerPrototype.DiceTableGame>(dice, "game");
        for (int guest = 0; guest < diceGame.visitors; guest++)
            Require(diceGame.PlaceBet(guest, guest % 2 == 0), "Each dice guest should be able to place a bet");
        Require(diceGame.Shake() && diceGame.Shake() && diceGame.Roll(), "The dice round should accept two shakes and reveal the throw");
        profit = session.HouseProfit;
        Require(diceGame.Settle(), "The revealed dice should settle");
        Invoke(dice, "Commit");
        Require(session.HouseProfit - profit == diceGame.net, "Dice settlement should post its actual net");
        LeaveSettledTable(network);
        Require(!session.RecordDiceRound(diceGame), "The settled dice round should reject a duplicate entry");
        Debug.Log("THREE_DICE_LOBBY_REGRESSION_PASS");
    }

    static void OpenTable(CasinoNetwork network, string id)
    {
        var anchor = Object.FindObjectsOfType<CasinoAnchor>().Single(node => node.anchorId == id);
        network.Connect(anchor);
        Require(network.IsConnecting, "The lobby should accept table " + id);
        Invoke(network, "FinishConnection");
    }

    static void LeaveSettledTable(CasinoNetwork network)
    {
        CasinoSession session = network.Session;
        Require(session.Run.HasOffer && session.ChooseUpgrade(session.Run.choices[0]), "A settled table should offer an upgrade");
        network.Back();
        Require(network.Panel == "" && network.Zone == "lobby", "A settled table should return to the lobby");
    }

    static void AssertLocalization()
    {
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
        string chinese = CasinoLanguage.T("Duck Race") + CasinoLanguage.T("Start race") +
            CasinoLanguage.T("House if won: {0}") + CasinoLanguage.T("Lock wagers") +
            CasinoLanguage.T("Motor limiter") + CasinoLanguage.T("Spare capacitor") + CasinoLanguage.T("Confirm tampering");
        Require(chinese.Contains("小鸭赛跑") && chinese.Contains("开始比赛") && chinese.Contains("赌场净收益"),
            "Duck Race should use the Simplified Chinese dictionary");
        foreach (char character in chinese.Where(character => character > 127).Distinct())
            Require(CasinoLanguage.UiFont.HasCharacter(character), "Missing UI glyph U+" + ((int)character).ToString("X4"));
        CasinoLanguage.Toggle();
        Require(CasinoLanguage.T("Duck Race") == "Duck Race" && CasinoLanguage.T("Start race") == "Start race",
            "The shared toggle should switch to English");
        CasinoLanguage.Toggle();
    }

    static bool IsIsolatedProject() => Application.productName.StartsWith("DuckRaceValidation-", StringComparison.Ordinal);

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);

    static object Invoke(object target, string name, params object[] arguments) =>
        target.GetType().GetMethod(name, PrivateInstance).Invoke(target, arguments);

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
