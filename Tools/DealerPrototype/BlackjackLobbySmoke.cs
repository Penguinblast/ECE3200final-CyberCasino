#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CyberCasino.GuestBehavior;
using DealerPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into Assets in a BlackjackValidation-* project copy and launch with
// -batchmode -executeMethod BlackjackLobbySmoke.Run. The test exits the editor.
public sealed class BlackjackLobbySmoke : MonoBehaviour
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static string SavePath => Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json");
    static bool IsIsolated => Application.productName.StartsWith("BlackjackValidation-", StringComparison.Ordinal);

    public static void Run()
    {
        Require(IsIsolated, "Use a BlackjackValidation-* project copy with separate save data");
        EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if (!IsIsolated) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(SavePath, "{\"version\":1,\"credits\":21,\"houseProfit\":12,\"wishActive\":true," +
            "\"slotMachine\":{\"houseEdgePercent\":" + SlotMachineGame.MaxHouseEdgePercent + "}}");
        new GameObject("Blackjack lobby smoke").AddComponent<BlackjackLobbySmoke>();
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
        Debug.Log("BLACKJACK_LOBBY_PASS " + Application.unityVersion);
        EditorApplication.Exit(0);
    }

    static IEnumerator CheckLobby()
    {
        CheckPolicy();
        CheckLedger();
        CheckSkills();
        CheckExtraWagers();
        CheckDealerControls();
        var network = Object.FindObjectOfType<CasinoNetwork>();
        network.SendMessage("OnApplicationFocus", true);
        CasinoSession session = network.Session;
        Require(session.WishActive && session.VisitorName == "Mara" && session.WishTable == BlackjackGame.AnchorId,
            "The existing save must offer Mara's Blackjack wish");
        Require(!session.PlayTable(BlackjackGame.AnchorId, 0), "Blackjack cannot settle through the old result controls");
        ClickAnchor(network, BlackjackGame.AnchorId);
        float deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == BlackjackTable.PanelId, "Clicking the existing anchor should open live Blackjack");
        yield return null;
        Require(Field<CasinoPauseMenu>(network, "pauseMenu").ShowingRules, "First entry displays table rules");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(!session.NeedsRules(BlackjackGame.AnchorId), "Dismissing rules saves acknowledgement");
        CheckLanguages();
        CheckTableArea();

        var table = Field<BlackjackTable>(network, "blackjack");
        var initial = Field<BlackjackGame>(table, "game");
        var before = Field<GuestTableSnapshot>(table, "snapshot").Guests;
        string roundId = Field<string>(table, "roundId");
        string wishGuestId = Field<string>(table, "wishGuestId");
        Require(initial.Seats.Count == 3 && initial.Seats.All(seat => seat.Wager > 0 && seat.Wager % 2 == 0) &&
            before.Single(guest => guest.Id == wishGuestId).Name == "Mara" && table.CanLeave,
            "Three guests use table-session wagers and the wish visitor occupies an identified seat");

        var game = new BlackjackGame(Deck("TC", "9H", "KD", "9C", "2C", "8H", "QD", "7C", "9D", "4C"));
        foreach (BlackjackSeat seat in initial.Seats)
            Require(game.TryPlaceBet(seat.Seat, seat.GuestId, seat.Wager, before[seat.Seat].Chips), "Replay the live guest bets");
        typeof(BlackjackTable).GetField("game", PrivateInstance).SetValue(table, game);
        Require(table.LockBets() && !table.LockBets() && !table.CanLeave, "Locking wagers starts the deal and blocks departure");
        var pause = Field<CasinoPauseMenu>(network, "pauseMenu");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(pause.IsOpen && network.Panel == BlackjackTable.PanelId, "Escape pauses a locked round without leaving the table");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(!pause.IsOpen, "Escape resumes the current round");
        network.SendMessage("OnApplicationFocus", false);
        yield return null;
        Require(game.CardsRemaining == BlackjackGame.DeckSize, "The unfocused table must wait before dealing");

        DealInitial(table, game);
        Require(table.VisibleDealerCount == 1 && game.DealerCardCount == 2 && game.VisibleDealerCards.Count == 1,
            "Only the upcard is public during the first guest's decision");
        network.SendMessage("OnApplicationFocus", true);
        network.HandleFloorInput(Vector2.zero, false, true);
        int remaining = game.CardsRemaining;
        var pending = game.PendingDeal;
        yield return new WaitForSecondsRealtime(BlackjackTable.ActionInterval + .2f);
        Require(pause.IsOpen && game.CardsRemaining == remaining && game.PendingDeal == pending,
            "Pausing freezes guest decisions and preserves the shoe");
        network.HandleFloorInput(Vector2.zero, false, true);
        table.Tick(10f);
        Require(game.PendingDeal == BlackjackDealRequest.GuestHit && table.CanDealNext && game.CardsRemaining == 44 &&
            game.Seats[0].Value.Total == 12 && !table.CanRequestDealerHit && !table.CanStandDealer,
            "A guest decision enables the Deal button alone");
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(game.CardsRemaining == 44 && table.TryDealNext() && !table.TryDealNext() &&
            game.CardsRemaining == 43 && game.Seats[0].Value.Total == 21 && game.ActiveGuest.Seat == 1,
            "Only a player deal draws the requested card and advances a guest on 21");
        table.Tick(10f);
        Require(game.ActiveGuest.Seat == 2 && game.CardsRemaining == 43, "A stand advances exactly one guest with no draw");
        table.Tick(10f);
        Require(game.Phase == BlackjackPhase.DealerTurn && table.VisibleDealerCount == 1 && !table.CanRequestDealerHit && !table.CanStandDealer,
            "The last guest's stand and the dealer reveal are paced separately");
        table.Tick(10f);
        Require(table.VisibleDealerCount == 2 && game.CardsRemaining == 43, "The next tick only reveals the dealer's hole card");

        Require(table.TryRequestDealerHit() && !table.TryRequestDealerHit() && !table.TryStandDealer(),
            "The hit button queues one draw and disables both dealer decisions");
        table.Tick(10f);
        Require(game.CardsRemaining == 43 && table.TryDealNext() && game.CardsRemaining == 42 &&
            !table.TryDealNext() && !table.TryStandDealer(),
            "The dealer's card must land before another decision");
        table.Tick(BlackjackTable.DealDuration);
        Require(table.TryStandDealer() && !table.TryStandDealer() && !table.CanLeave, "The dealer stands and waits for settlement");

        network.SendMessage("OnApplicationFocus", true);
        deadline = Time.realtimeSinceStartup + 8f;
        while (!table.IsShowingResult && Time.realtimeSinceStartup < deadline) yield return null;
        var after = Field<GuestTableSnapshot>(table, "snapshot").Guests;
        Require(table.IsShowingResult && table.CanLeave && game.Phase == BlackjackPhase.Settled && game.HasValidCardInventory() &&
            game.Settlements.Single(row => row.GuestId == wishGuestId).Outcome == BlackjackOutcome.Win &&
            game.Settlements.All(row => after[row.Seat].Chips - (long)before[row.Seat].Chips == row.ChipDelta),
            "After a manual stand the live update settles all wallets against the real results");
        Require(!session.WishActive && session.VisitorIndex == 1 && session.HouseProfit - 12 == game.HouseNetChips &&
            session.Run.successes == 1 && session.Run.HasOffer && !RewardVisible(network),
            "Mara's own win counts and the real result stays open before the shared upgrade");

        table.ShowUpgrades();
        Require(RewardVisible(network), "The result opens the existing upgrade screen");
        Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
        Require(!session.Run.HasOffer && !session.RecordBlackjackRound(roundId, game, wishGuestId) &&
            !new CasinoSession(SavePath).RecordBlackjackRound(roundId, game, wishGuestId),
            "A paid round is deduplicated even after reloading the save");
        Invoke(network, "ContinueAfterReward");
        var nextGame = Field<BlackjackGame>(table, "game");
        var nextGuests = Field<GuestTableSnapshot>(table, "snapshot").Guests;
        Require(network.Panel == BlackjackTable.PanelId && nextGame != game && nextGame.Phase == BlackjackPhase.Betting &&
            nextGame.CardsRemaining == BlackjackGame.DeckSize && Field<int>(table, "roundNumber") == 2 &&
            !table.IsDealing && !table.IsShowingPeek &&
            nextGuests.Select(guest => (guest.Id, guest.Chips)).SequenceEqual(after.Select(guest => (guest.Id, guest.Chips))),
            "Continuation starts a fresh deck on the same table and carries guest wallets forward");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(pause.IsOpen && network.Panel == BlackjackTable.PanelId, "Escape opens the shared pause menu between rounds");
        network.HandleFloorInput(Vector2.zero, false, true);
        network.Back();
        Require(!pause.IsOpen && network.Zone == "lobby" && network.Panel == "",
            "The table's leave action returns to the lobby before locking the new round");
        network.HandleFloorInput(Vector2.zero, false, true);
        Require(pause.IsOpen, "The same pause menu opens in the lobby");
        network.HandleFloorInput(Vector2.zero, false, true);

        ClickAnchor(network, "table.baccarat");
        deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        var activeTable = Field<CasinoAnchor>(network, "activeTable");
        var console = Field<CasinoConsole>(network, "console");
        Require(network.Panel == "table" && activeTable.anchorId == "table.baccarat", "Baccarat opens");
        network.HandleFloorInput(Vector2.zero, false, true);
        var baccarat = new BaccaratRound(new System.Random(9));
        Require(baccarat.LockBet(BaccaratSide.Player) && baccarat.Swap() && baccarat.Reveal(), "Baccarat wager and reveal");
        if (baccarat.Step == BaccaratStep.Draw) baccarat.DrawThird();
        Require(baccarat.Settle(session) && !baccarat.Settle(session), "Baccarat pays once");
        Debug.Log("BLACKJACK_BACCARAT_REGRESSION_PASS");
    }

    static void DealInitial(BlackjackTable table, BlackjackGame game)
    {
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(game.CardsRemaining == 52 && table.CanDealNext && !table.CanRequestDealerHit && !table.CanStandDealer,
            "A locked table waits indefinitely with only Deal enabled");
        int recipients = game.Seats.Count + 1;
        for (int draw = 0; draw < 2 * recipients; draw++)
        {
            Require(table.TryDealNext() && table.IsDealing && !table.TryDealNext() &&
                game.CardsRemaining == 51 - draw && game.HasValidCardInventory(),
                "Each initial Deal consumes one card and blocks repeated clicks in flight");
            int recipient = draw % recipients;
            int seat = recipient == game.Seats.Count ? -1 : game.Seats[recipient].Seat;
            var flight = Field<object>(table, "cardInFlight");
            Require(Field<int>(flight, "Seat") == seat && Field<int>(flight, "Index") == draw / recipients &&
                (Field<Card?>(flight, "Face").HasValue == (seat != -1 || draw < recipients)),
                "Each initial card flies to its seat, and the dealer's hole card stays face down");
            table.Tick(BlackjackTable.DealDuration * .5f);
            Require(table.IsDealing && !table.TryDealNext(), "A half-finished flight still blocks input");
            table.Tick(BlackjackTable.DealDuration * .5f);
            Require(!table.IsDealing, "The landing releases the input lock");
        }
        Require(!table.TryDealNext(), "The end of initial dealing waits for the next decision");
    }

    static void CheckTableArea()
    {
        foreach (var screen in new[] { new Vector2Int(960, 600), new Vector2Int(1280, 720),
            new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) })
        {
            float scale = CasinoConsole.ViewportScale(screen.x, screen.y);
            float width = screen.x / scale, height = screen.y / scale;
            Rect table = CasinoConsole.BlackjackArea(width, height);
            Require(table.width >= 1200 && table.height >= 598 && table.xMin >= 24 &&
                table.xMax <= width - 24 && table.yMin >= 66 && table.yMax <= height - 56,
                "The larger table fits between the console bars at " + screen);
        }
    }

    static void CheckLedger()
    {
        CasinoSession streak = Fixture("streak", "\"contract\":5,\"missionActive\":true,\"seconds\":65,\"progress\":1");
        BlackjackGame houseWin = Settled(new[] { 10, 10 }, "9C", "TC", "9H", "7C", "8C", "9D");
        BlackjackGame allPush = Settled(new[] { 10 }, "TC", "TD", "QC", "QD");
        BlackjackGame mixed = Settled(new[] { 10, 20 }, "TC", "9C", "9D", "QH", "7C", "TH");
        Record(streak, houseWin, "house-1", null);
        Require(streak.MissionProgress == 2, "A loss plus a push with no guest wins advances the house streak");
        Record(streak, allPush, "push", null);
        Require(streak.MissionProgress == 0, "All pushes break the house streak");
        Record(streak, houseWin, "house-2", null);
        Record(streak, mixed, "mixed", null);
        Require(mixed.HouseNetChips > 0 && streak.MissionProgress == 0, "Positive house net with a guest win breaks the streak");

        CasinoSession wish = Fixture("signature", "\"contract\":2,\"missionActive\":true,\"seconds\":75," +
            "\"wishActive\":true,\"fulfilled\":[3,0,0,0,0,0]");
        BlackjackGame bothNatural = Settled(new[] { 10, 10 }, "AC", "9C", "AD", "TC", "8C", "QD");
        Record(wish, bothNatural, "natural-push", "seat-0");
        Require(wish.MissionProgress == 0 && wish.WishActive, "A natural push is neither a signature nor a fulfilled wish");

        BlackjackGame otherNatural = Settled(new[] { 10, 10 }, "TC", "AC", "9D", "QH", "QC", "TH");
        Record(wish, otherNatural, "other-natural", "seat-0");
        Require(wish.MissionProgress == 1 && wish.WishActive && otherNatural.Settlements[0].Outcome == BlackjackOutcome.Win,
            "A winning natural counts for the contract but cannot combine with another guest's ordinary win to fulfill their wish");

        BlackjackGame targetNatural = Settled(new[] { 10, 10 }, "AC", "9C", "9D", "TC", "7C", "QH");
        Record(wish, targetNatural, "target-natural", "seat-0");
        Require(!wish.WishActive && wish.VisitorIndex == 1, "Only the wish guest's own winning natural fulfills their signature wish");

        CasinoSession ordinary = Fixture("ordinary", "\"wishActive\":true");
        Record(ordinary, mixed, "other-ordinary", "seat-1");
        Require(ordinary.WishActive, "Another seat's win cannot fulfill an ordinary wish either");
        Debug.Log("BLACKJACK_LEDGER_PASS");
    }

    static void CheckSkills()
    {
        CasinoSession session = Fixture("skills", "\"credits\":12,\"houseProfit\":11");
        session.EnterTable(BlackjackGame.AnchorId);
        session.Run.ranks[(int)UpgradeId.FastInjection] = 1;
        session.Run.ranks[(int)UpgradeId.NoiseProtocol] = 3;
        session.Run.ranks[(int)UpgradeId.EmergencyPurge] = 1;
        var table = SkillRound(session, "TC", "9C", "2C", "8C", "9D", "5C");
        var game = Field<BlackjackGame>(table, "game");
        var before = Field<GuestTableSnapshot>(table, "snapshot");
        Require(!table.TryStartSkill(BlackjackSkill.PeekShoe) && table.LockBets() && !table.CanLeave &&
            !table.TryStartSkill(BlackjackSkill.DivertHit) && !table.TryStartSkill(BlackjackSkill.BuryTop),
            "The hands are locked, but the hit and dealer windows have not opened");
        Require(table.TryStartSkill(BlackjackSkill.PeekShoe) && !table.TryStartSkill(BlackjackSkill.PeekShoe) &&
            !table.TryStartSkill(BlackjackSkill.BuryTop) && !table.TryDealNext() && !table.TryRequestDealerHit() &&
            !table.TryStandDealer(), "A running skill blocks all manual commands");
        table.Tick(.7f);
        Require(game.CardsRemaining == 52 && game.PeeksLeft == 2 && !game.KnownShoeCard(0).HasValue &&
            !game.KnownShoeCard(1).HasValue && table.CancelSkill() && !table.CancelSkill(),
            "A pending peek makes no deal, spends nothing and reveals nothing before cancellation");
        Require(Field<GuestTableSnapshot>(table, "snapshot").Guests.All(guest => guest.Alertness == 0m),
            "Cancellation produces no exposure");
        DealInitial(table, game);
        Require(game.Seats[0].Value.Total == 12 && !table.TryStartSkill(BlackjackSkill.DivertHit),
            "The canceled peek leaves the starting deal unchanged, and a hit must be confirmed first");
        table.Tick(10f);
        Require(game.PendingDeal == BlackjackDealRequest.GuestHit && table.TryStartSkill(BlackjackSkill.DivertHit) &&
            Math.Abs(Field<float>(table, "skillSecondsRemaining") - 1.35f) < .001f && table.CancelSkill() &&
            game.InterventionsLeft == 1 && !table.HasInspection,
            "Fast Injection shortens the action and canceling an intervention does not use its charge");
        Require(table.TryStartSkill(BlackjackSkill.DivertHit), "Retry the canceled diversion in the same window");
        table.Tick(1f);
        Require(game.CardsRemaining == 48 && game.InterventionsLeft == 1 && game.PendingDeal == BlackjackDealRequest.GuestHit &&
            !table.TryDealNext(), "The manual draw remains pending during diversion");
        table.Tick(10f);
        Require(table.HasInspection && game.CardsRemaining == 48 && game.InterventionsLeft == 0 &&
            Field<int>(table, "skillActionSerial") == 1 && !table.CanLeave, "Committed exposure opens inspection before the pending hit is dealt");
        var exposed = Field<GuestTableSnapshot>(table, "snapshot");
        foreach (GuestState guest in exposed.Guests)
        {
            decimal multiplier = (guest.Personality.Contains("多疑") ? 1.5m : 1m) *
                (guest.Personality.Contains("轻信") ? .5m : 1m);
            Require(guest.Alertness == 4 * multiplier, "Noise Protocol modifies exposure before guest traits");
        }
        table.Tick(10f);
        Require(ReferenceEquals(exposed, Field<GuestTableSnapshot>(table, "snapshot")) && game.CardsRemaining == 48 &&
            !table.TryDealNext() && !table.TryRequestDealerHit() && !table.TryStandDealer() &&
            !table.TryStartSkill(BlackjackSkill.PeekShoe) && !session.Run.HasOffer, "Inspection blocks all play without duplicate exposure");
        Require(table.TryPurgeInspection() && !table.HasInspection && session.Credits == 9 && !table.TryPurgeInspection(),
            "Clearing uses the discounted purge cost once");
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(game.PendingDeal == BlackjackDealRequest.GuestHit && game.CardsRemaining == 48 &&
            table.TryDealNext() && !table.TryDealNext() && game.Seats[0].Cards.Last().ToString() == "5C" && game.CardsRemaining == 47 &&
            game.HasValidCardInventory(), "Clearing resumes the exact committed second-card draw once");
        table.Tick(10f);
        table.Tick(10f);
        Require(table.TryStandDealer(), "The dealer can stop at 17 after the diverted hit");
        table.Tick(10f);
        Require(table.IsShowingResult && game.Phase == BlackjackPhase.Settled && session.Run.HasOffer &&
            session.HouseProfit == 11 + game.HouseNetChips && before.Guests[0].Id == game.Settlements[0].GuestId,
            "A cleared hand settles through the shared ledger and offers one reward");

        CasinoSession failed = Fixture("skill-void", "\"credits\":12,\"houseProfit\":17,\"contract\":1,\"missionActive\":true,\"seconds\":60,\"progress\":1");
        failed.EnterTable(BlackjackGame.AnchorId);
        var voidTable = SkillRound(failed, "TC", "9C", "QC", "7C", "TD", "5C");
        var voidGame = Field<BlackjackGame>(voidTable, "game");
        int chips = Field<GuestTableSnapshot>(voidTable, "snapshot").Guests[0].Chips;
        Require(voidTable.LockBets(), "Lock the dealer intervention hand");
        DealInitial(voidTable, voidGame);
        voidTable.Tick(10f);
        Require(voidGame.Phase == BlackjackPhase.DealerTurn && !voidTable.TryStartSkill(BlackjackSkill.BuryTop),
            "Dealer still needs a publicly revealed hole card before the skill opens");
        voidTable.Tick(10f);
        Require(!voidTable.TryStartSkill(BlackjackSkill.BuryTop) && voidTable.TryRequestDealerHit() &&
            voidTable.TryStartSkill(BlackjackSkill.BuryTop) && !voidTable.TryDealNext(), "Burying requires a confirmed dealer hit");
        voidTable.Tick(10f);
        Require(voidTable.HasInspection && voidGame.CardsRemaining == 48 && !voidTable.TryDealNext() && voidGame.HasValidCardInventory(),
            "Burying commits a real rotation and inspection blocks the pending draw");
        Require(voidTable.TryConfirmInspection() && !voidTable.TryConfirmInspection() && !voidTable.TryPurgeInspection(),
            "Confirming one inspection voids the hand once");
        voidTable.Tick(10f);
        Require(voidGame.Phase == BlackjackPhase.Voided && voidTable.CanLeave && !voidTable.IsShowingResult &&
            !voidTable.TryDealNext() && voidGame.PendingDeal == BlackjackDealRequest.None &&
            voidGame.Settlements.Count == 0 && voidGame.CardsRemaining == 48 && voidGame.HasValidCardInventory() &&
            failed.HouseProfit == 17 && failed.Credits == 12 && failed.MissionProgress == 1 && failed.Run.strikes == 1 &&
            !failed.Run.HasOffer && failed.Run.successes == 0 && Field<GuestTableSnapshot>(voidTable, "snapshot").Guests[0].Chips == chips &&
            !failed.RecordBlackjackRound("void-hand", voidGame, null), "A confirmed inspection keeps the ledger, wallets and rewards unchanged and records one strike");
        Debug.Log("BLACKJACK_SKILLS_PASS");
    }

    static BlackjackTable SkillRound(CasinoSession session, params string[] cards) => FixedRound(session, 1, cards);

    static BlackjackTable FixedRound(CasinoSession session, int inspectionThreshold, params string[] cards)
    {
        var table = new BlackjackTable();
        table.Open(session);
        var guests = new GuestTableSession(BlackjackGame.AnchorId, RouletteTable.Catalog, 3,
            new[] { new BetOption("blackjack", BetRisk.Standard) }, seed: 0, inspectionThreshold: inspectionThreshold);
        GuestTableSnapshot snapshot = guests.GetSnapshot();
        var game = new BlackjackGame(Deck(cards));
        Require(game.TryPlaceBet(0, snapshot.Guests[0].Id, 10, snapshot.Guests[0].Chips), "Place the fixed skill-test wager");
        typeof(BlackjackTable).GetField("guests", PrivateInstance).SetValue(table, guests);
        typeof(BlackjackTable).GetField("snapshot", PrivateInstance).SetValue(table, snapshot);
        typeof(BlackjackTable).GetField("game", PrivateInstance).SetValue(table, game);
        return table;
    }

    static void CheckExtraWagers()
    {
        string path = Path.Combine(Application.persistentDataPath, "split-reentry-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "{\"version\":1,\"houseProfit\":17,\"contract\":5,\"missionActive\":true,\"seconds\":60,\"progress\":1}");
        var session = new CasinoSession(path);
        session.EnterTable(BlackjackGame.AnchorId);
        var table = SkillRound(session, "8C", "9C", "8D", "9D", "3C", "KC", "9H");
        var game = Field<BlackjackGame>(table, "game");
        string roundId = Field<string>(table, "roundId");
        GuestState guest = Field<GuestTableSnapshot>(table, "snapshot").Guests[0];
        Require(table.LockBets(), "Lock the split test hand");
        DealInitial(table, game);
        table.Tick(10f);
        table.Tick(10f);
        Require(game.ActiveGuest.Hands.Count == 2 && game.ActiveHand.Cards.Count == 1 && game.CardsRemaining == 48 &&
            game.PendingDeal == BlackjackDealRequest.Split && !table.TryStartSkill(BlackjackSkill.DivertHit),
            "The NPC chooses to split eights and waits for its first starter");
        Require(table.TryDealNext() && !table.TryDealNext() && game.ActiveHandIndex == 0 &&
            game.ActiveHand.Value.Total == 11 && game.CardsRemaining == 47 && !game.CanDouble(0),
            "The first split hand alone receives its starter and cannot double on 11");
        table.Tick(10f);
        Require(game.PendingDeal == BlackjackDealRequest.GuestHit && table.TryDealNext() && game.CardsRemaining == 46 &&
            game.ActiveHandIndex == 1 && game.ActiveHand.Cards.Count == 1 && game.PendingDeal == BlackjackDealRequest.Split,
            "Making 21 on the first hand advances to a separate request for the second starter");
        table.Tick(10f);
        Require(game.CardsRemaining == 46 && table.TryDealNext() && !table.TryDealNext() && game.CardsRemaining == 45 &&
            game.ActiveHandIndex == 1 && game.ActiveHand.Value.Total == 17 && game.HasValidCardInventory(),
            "The second starter waits for its own click and cannot repeat");
        table.Tick(10f);
        table.Tick(10f);
        Require(table.TryStandDealer(), "The dealer stands on 18 against both split hands");
        table.Tick(10f);
        var after = Field<GuestTableSnapshot>(table, "snapshot").Guests[0];
        Require(table.IsShowingResult && game.Settlements.Count == 2 && game.Settlements[0].Outcome == BlackjackOutcome.Win &&
            game.Settlements[1].Outcome == BlackjackOutcome.Loss && game.SeatSettlements.Single().ChipDelta == 0 &&
            guest.Chips == after.Chips && guest.Wins == after.Wins && guest.ConsecutiveLosses == after.ConsecutiveLosses &&
            session.HouseProfit == 17 && session.MissionProgress == 0 && session.Run.successes == 1 && session.Run.HasOffer,
            "One split win and one split loss are one push for the guest wallet and house streak");
        Require(session.ChooseUpgrade(session.Run.choices[0]), "The split round grants a single shared reward");
        table.Close();
        var reopened = new CasinoSession(path);
        table.Open(reopened);
        Require(!session.RecordBlackjackRound(roundId, game, null) && !reopened.RecordBlackjackRound(roundId, game, null) &&
            reopened.HouseProfit == 17 && reopened.Run.successes == 1 && !reopened.Run.HasOffer,
            "After reopening and loading the save, the old split round cannot pay or confer another upgrade");

        var doubled = SkillRound(reopened, "5C", "6C", "6D", "TC", "7C", "AD");
        var doubleGame = Field<BlackjackGame>(doubled, "game");
        Require(doubled.LockBets(), "Lock the doubled test hand");
        DealInitial(doubled, doubleGame);
        doubled.Tick(10f);
        doubled.Tick(10f);
        Require(doubleGame.PendingDeal == BlackjackDealRequest.Double && doubleGame.ActiveHand.IsDoubled && doubleGame.ActiveHand.Wager == 20 &&
            doubleGame.CardsRemaining == 48 && !doubled.TryStartSkill(BlackjackSkill.DivertHit),
            "The NPC doubles 11 against a six and the mandatory draw is distinct from a regular hit");
        Require(doubled.TryDealNext() && !doubled.TryDealNext() && doubleGame.ActiveGuest == null &&
            doubleGame.Seats[0].Value.Total == 18 && doubleGame.CardsRemaining == 47 && doubleGame.HasValidCardInventory(),
            "After exactly one card the surviving double stands");
        doubled.Tick(10f);
        Require(doubled.CanRequestDealerHit && doubled.TryStandDealer() && !doubled.TryStandDealer() && doubleGame.CardsRemaining == 47,
            "The dealer can stand below 17 without drawing a card");
        for (int i = 0; i < 4; i++) doubled.Tick(10f);
        Require(doubled.IsShowingResult && doubleGame.Settlements.Single().ChipDelta == 20 && reopened.HouseProfit == -3,
            "The live ledger pays the winning doubled stake exactly once");
        Debug.Log("BLACKJACK_DOUBLE_SPLIT_PASS");
    }

    static void CheckDealerControls()
    {
        CasinoSession session = Fixture("dealer-controls", "\"houseProfit\":11");
        session.EnterTable(BlackjackGame.AnchorId);
        var table = FixedRound(session, 100, "TC", "9C", "QC", "8C", "TD", "4C");
        var game = Field<BlackjackGame>(table, "game");
        Require(table.LockBets(), "Lock the dealer action test hand");
        DealInitial(table, game);
        table.Tick(10f);
        Require(table.VisibleDealerCount == 1 && !table.TryRequestDealerHit() && !table.TryStandDealer(),
            "Dealer decisions wait for the public reveal");
        table.Tick(10f);
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(game.CardsRemaining == 48 && table.CanStandDealer && table.CanRequestDealerHit &&
            !table.TryDealNext() && !table.TryStartSkill(BlackjackSkill.BuryTop) && table.TryRequestDealerHit(),
            "At 17 the dealer can stand or request a hit, but has to request it before burying");
        Require(table.TryStartSkill(BlackjackSkill.PeekShoe) && !table.TryDealNext() && !table.TryRequestDealerHit() && !table.TryStandDealer(),
            "The pending dealer draw allows peeking and all operations are disabled during the skill");
        table.Tick(10f);
        Require(table.IsShowingPeek && game.PeeksLeft == 1 && game.CardsRemaining == 48 &&
            game.KnownShoeCard(0)?.ToString() == "TD" && game.KnownShoeCard(1)?.ToString() == "4C",
            "The preview exposes the two actual ordered cards without drawing them");
        table.ClosePeek();
        Require(!table.IsShowingPeek && game.PeeksLeft == 1 && table.TryStartSkill(BlackjackSkill.BuryTop),
            "Closing the preview spends nothing and the pending draw still allows burying");
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(!table.HasInspection && game.PendingDeal == BlackjackDealRequest.DealerHit && game.CardsRemaining == 48 &&
            game.KnownShoeCard(0)?.ToString() == "4C" && table.TryDealNext() && !table.TryDealNext() &&
            game.CardsRemaining == 47 && game.VisibleDealerCards.Last().ToString() == "4C" && game.HasValidCardInventory(),
            "The completed skills still wait for one manual draw from the rotated shoe");
        table.Tick(BlackjackTable.DealDuration);
        Require(!table.CanRequestDealerHit && table.TryStandDealer() && !table.TryStandDealer(), "Only Stand works at 21");
        for (int i = 0; i < 4; i++) table.Tick(10f);
        Require(table.IsShowingResult && session.HouseProfit == 21 && session.Run.successes == 1,
            "A stand settles and pays once even when Tick repeats");

        CasinoSession bust = Fixture("dealer-bust", "\"houseProfit\":11");
        bust.EnterTable(BlackjackGame.AnchorId);
        var bustTable = SkillRound(bust, "TC", "9C", "QC", "8C", "TD");
        var bustGame = Field<BlackjackGame>(bustTable, "game");
        Require(bustTable.LockBets(), "Lock the dealer bust hand");
        DealInitial(bustTable, bustGame);
        bustTable.Tick(10f);
        bustTable.Tick(10f);
        Require(bustTable.TryRequestDealerHit() && bustTable.TryDealNext() && !bustTable.TryDealNext() &&
            !bustTable.TryStandDealer() && !bustTable.TryRequestDealerHit(), "The dealer bust closes the hand immediately");
        for (int i = 0; i < 4; i++) bustTable.Tick(10f);
        Require(bustTable.IsShowingResult && bust.HouseProfit == 1 && bust.Run.successes == 1 && bustGame.CardsRemaining == 47,
            "A bust settles and pays once with no further player action");
        Debug.Log("BLACKJACK_DEALER_CONTROLS_PASS");
    }

    static void Record(CasinoSession session, BlackjackGame game, string roundId, string target)
    {
        Require(session.RecordBlackjackRound(roundId, game, target) && session.Run.HasOffer &&
            session.ChooseUpgrade(session.Run.choices[0]), "Each recorded result should open and release one upgrade");
    }

    static CasinoSession Fixture(string name, string properties)
    {
        string path = Path.Combine(Application.persistentDataPath, name + "-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "{\"version\":1," + properties + "}");
        return new CasinoSession(path);
    }

    static BlackjackGame Settled(int[] bets, params string[] cards)
    {
        var game = new BlackjackGame(Deck(cards));
        for (int seat = 0; seat < bets.Length; seat++)
            Require(game.TryPlaceBet(seat, "seat-" + seat, bets[seat], 100), "Place the fixed wager");
        Require(game.TryLockBets(), "Lock the fixed wagers");
        while (game.TryDealNext()) { }
        while (game.ActiveGuest != null) game.TryStand(game.ActiveGuest.Seat);
        while (game.CanRequestDealerHit && new BlackjackHandValue(game.VisibleDealerCards).Total < 17)
            Require(game.TryRequestDealerHit() && game.TryDealNext(), "Request and manually deal each scripted dealer hit");
        if (game.CanStandDealer) Require(game.TryStandDealer(), "Stand with the scripted dealer hand");
        Require(game.TrySettle(), "Settle the fixed deal");
        return game;
    }

    static Card[] Deck(params string[] faces)
    {
        Card[] prefix = faces.Select(CardFor).ToArray();
        return prefix.Concat(Enumerable.Range(0, 52).Where(id => prefix.All(card => card.Id != id)).Select(id => new Card(id))).ToArray();
    }

    static Card CardFor(string face) => new Card(13 * "CDHS".IndexOf(face[1]) + "23456789TJQKA".IndexOf(face[0]));

    static void CheckPolicy()
    {
        var hardTwelve = new BlackjackHandValue(new[] { CardFor("7C"), CardFor("5D") });
        var softEighteen = new BlackjackHandValue(new[] { CardFor("AC"), CardFor("7C") });
        Require(BlackjackTable.ShouldHit(hardTwelve, CardFor("4C"), "胆大") &&
            !BlackjackTable.ShouldHit(hardTwelve, CardFor("4C"), "谨慎") &&
            BlackjackTable.ShouldHit(hardTwelve, CardFor("9C"), "谨慎") &&
            !BlackjackTable.ShouldHit(softEighteen, CardFor("5C"), "多疑") &&
            BlackjackTable.ShouldHit(softEighteen, CardFor("9C"), "多疑"),
            "The strategy accounts for the guest's total, soft aces, the public dealer card and personality");
    }

    static void CheckLanguages()
    {
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
        var keys = new[] { "Blackjack", "Dealer", "Deal", "Hit", "Stand", "Natural pays 3:2", "Dealer receives the upcard",
            "Dealer receives a face-down card", "Dealer reveals the hole card", "Dealer draws a card", "{0} is dealt a card",
            "{0} asks for a hit", "{0} draws a card", "{0} draws and busts", "{0} · Hand {1} stands", "Soft {0}", "Bust {0}",
            "Upcard {0}", "{0} points", "Push", "Natural win", "Wish guest", "Left the table", "{0} · Net {1}",
            "Card shoe", "{0} cards remaining", "Shoe preview", "Close preview", "Known hole card",
            "Peek at shoe ({0})", "Divert hit ({0})", "Bury top card ({0})", "Alert {0}/100",
            "Skill in progress · {0:0.0} s", "Cancel action", "Divert and bury share one use", "Available now",
            "Action in progress", "Inspection pending", "No uses left", "Wait for a guest hit", "Wait for a dealer draw",
            "Too few cards in shoe", "Available during play", "Action canceled", "Skill window closed", "Skill complete",
            "Trace cleared", "{0} requests an inspection", "Tampering confirmed · hand voided", "{0} doubles", "{0} draws once and stands",
            "{0} splits", "{0} receives a split card", "Hand {0} · Bet {1}", "Doubled wager", "Waiting for card",
            "Dealer draws and busts", "Dealer hit · Waiting to deal", "Dealer stands", "Wagers locked · Waiting to deal",
            "Waiting to deal", "Double · Waiting to deal", "Split · Waiting to deal", "Choosing an action" };
        Require(keys.All(key => CasinoLanguage.T(key) != key), "The live panel text switches to Simplified Chinese");
        string text = string.Concat(keys.Select(CasinoLanguage.T)) + "♣♦♥♠";
        string missing = new string(text.Where(character => character > 127 && !CasinoLanguage.UiFont.HasCharacter(character)).Distinct().ToArray());
        Require(missing.Length == 0, "Missing Blackjack UI glyphs: " + missing);
        CasinoLanguage.Toggle();
        Require(keys.All(key => CasinoLanguage.T(key) == key), "The shared live table toggle switches to English");
        CasinoLanguage.Toggle();
        Debug.Log("BLACKJACK_LOCALIZATION_PASS");
    }

    static void ClickAnchor(CasinoNetwork network, string id)
    {
        var anchor = Object.FindObjectsOfType<CasinoAnchor>().Single(node => node.anchorId == id);
        Require(network.FindTarget(anchor.transform.position) == anchor, "The map hit area must still select " + id);
        network.HandleFloorInput(Camera.main.WorldToScreenPoint(anchor.transform.position), true, false);
        Require(network.IsConnecting, "A map click should connect to " + id);
    }

    static bool RewardVisible(CasinoNetwork network) =>
        (bool)typeof(CasinoNetwork).GetProperty("RewardVisible", PrivateInstance).GetValue(network);

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);

    static void Invoke(CasinoNetwork network, string method, params object[] args) =>
        typeof(CasinoNetwork).GetMethod(method, PrivateInstance).Invoke(network, args);

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
