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

// Copy into Assets in an isolated project named PinballValidation-*.
// Launch with -batchmode -executeMethod PinballLobbySmoke.Run and omit -quit.
public sealed class PinballLobbySmoke : MonoBehaviour
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static string SavePath => Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json");
    static bool IsIsolatedProject => Application.productName.StartsWith("PinballValidation-", StringComparison.Ordinal);

    public static void Run()
    {
        Require(IsIsolatedProject, "Run the smoke in a PinballValidation-* project copy");
        EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.scene");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if (!IsIsolatedProject) return;
        Application.runInBackground = true;
        Directory.CreateDirectory(Application.persistentDataPath);
        // Keep background slot income out of this test's pinball-only ledger assertions.
        File.WriteAllText(SavePath, "{\"version\":1,\"credits\":21,\"houseProfit\":12,\"visitor\":4," +
            "\"fulfilled\":[0,0,0,0,6,0],\"wishActive\":true,\"contract\":1,\"missionActive\":true," +
            "\"seconds\":95,\"progress\":2,\"markedTables\":3,\"settledRounds\":[\"legacy-round\"]," +
            "\"slotMachine\":{\"houseEdgePercent\":" + SlotMachineGame.MaxHouseEdgePercent + "}}");
        new GameObject("Pinball lobby smoke").AddComponent<PinballLobbySmoke>();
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
        Debug.Log("PINBALL_LOBBY_PASS " + Application.unityVersion);
        EditorApplication.Exit(0);
    }

    static IEnumerator CheckLobby()
    {
        CheckViewportLayout();
        CheckLocalPhysics();
        CheckSkillPhysics();
        CheckLanguages();
        CasinoNetwork network = Object.FindObjectOfType<CasinoNetwork>();
        CasinoSession session = network.Session;
        Require(network.Zone == "lobby" && network.Panel == "" && session.WishTable == "table.poker" && session.MissionProgress == 2,
            "An existing save opens in the lobby with the same collector rotation and coverage");
        var anchor = Object.FindObjectsOfType<CasinoAnchor>().Single(node => node.anchorId == PinballGame.AnchorId);
        Require(anchor.GetComponent<SpriteRenderer>().sprite && network.FindTarget(anchor.transform.position) == anchor,
            "Pinball is visible and independently selectable on the map");
        Require(!session.PlayTable(PinballGame.AnchorId, 0), "Pinball cannot use the simulated settlement path");
        network.Connect(anchor);
        float deadline = Time.realtimeSinceStartup + 6f;
        while (network.IsConnecting && Time.realtimeSinceStartup < deadline) yield return null;
        Require(network.Panel == PinballTable.PanelId, "The lobby must open the live pinball panel");

        var table = Field<PinballTable>(network, "pinball");
        var game = Field<PinballGame>(table, "game");
        var board = Field<PinballBoard>(table, "board");
        var before = Field<GuestTableSnapshot>(table, "snapshot").Guests;
        string roundId = Field<string>(table, "roundId");
        Require(before.Count == 2 && game.Bets.Count == 2 && !table.RequestLaunch() && table.LockBets() && !table.LockBets(),
            "Two eligible NPCs wager and their bets lock once");
        network.SendMessage("OnApplicationFocus", false);
        Require(table.RequestLaunch() && !table.RequestLaunch() && game.Phase == PinballPhase.BetsLocked,
            "The launch control queues one request for the next focused physics update");
        network.Back();
        yield return null;
        Require(network.Panel == PinballTable.PanelId && game.Phase == PinballPhase.BetsLocked, "The pending launch pauses when unfocused");
        table.FixedTick(.02f);
        Require(game.Phase == PinballPhase.BallInPlay && board.BallPosition == PinballBoard.LaunchPosition,
            "The first decision tick starts the ball without consuming a full physics step");
        int referenceSlot, referenceSteps = 0;
        using (var reference = new PinballBoard())
        {
            reference.Launch(.5f);
            Field<Rigidbody2D>(board, "ball").velocity = reference.BallVelocity;
            while (!reference.LandedSlot.HasValue && !reference.Faulted && referenceSteps < 510)
            {
                reference.Step(.02f);
                referenceSteps++;
            }
            Require(reference.LandedSlot.HasValue, "The fixed-strength reference ball should land");
            referenceSlot = reference.LandedSlot.Value;
        }
        double flightStarted = Time.fixedTimeAsDouble;
        network.SendMessage("OnApplicationFocus", true);

        deadline = Time.realtimeSinceStartup + 16f;
        while (!table.IsShowingResult && game.Phase != PinballPhase.Voided && Time.realtimeSinceStartup < deadline) yield return null;
        Require(table.IsShowingResult && game.Phase == PinballPhase.Settled && game.LandedSlot == board.LandedSlot && game.LandedSlot.HasValue,
            "Physics2D triggers the recorded slot before showing the real result");
        double decisionFlight = Time.fixedTimeAsDouble - flightStarted + .02d;
        double expectedFlight = Math.Ceiling(referenceSteps * 10d / 7d) * .02d;
        Require(game.LandedSlot == referenceSlot && decisionFlight >= expectedFlight - .03d && decisionFlight <= expectedFlight + .35d,
            "The slower live flight should land in the same slot after about ten real ticks per seven physics steps");
        Debug.Log($"PINBALL_DECISION_PACE_PASS normal={referenceSteps * .02d:F2}s slower={decisionFlight:F2}s slot={referenceSlot}");
        var after = Field<GuestTableSnapshot>(table, "snapshot").Guests;
        Require(session.HouseProfit == 12 + game.HouseNetChips && game.HouseNetChips == game.GetProjectedHouseNet(game.LandedRegion.Value) &&
            before.Sum(guest => guest.Chips) - after.Sum(guest => guest.Chips) == game.HouseNetChips && session.MissionProgress == 3 &&
            session.Run.successes == 1 && session.Run.HasOffer && !game.TryRecordLanding(1), "NPC balances, ledger, coverage and upgrade use the same result");
        Debug.Log("PINBALL_SETTLED slot=" + game.LandedSlot + " net=" + game.HouseNetChips);

        table.ShowUpgrades();
        yield return null;
        Require(!table.IsShowingResult && session.Run.HasOffer, "The result opens the shared upgrade screen");
        Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
        Require(!session.Run.HasOffer && !session.RecordPinball(roundId, game) && !new CasinoSession(SavePath).RecordPinball(roundId, game),
            "Round IDs remain deduplicated after choosing an upgrade and reloading the save");
        Invoke(network, "ContinueAfterReward");
        var nextGame = Field<PinballGame>(table, "game");
        Require(network.Panel == PinballTable.PanelId && nextGame != game && nextGame.Phase == PinballPhase.Betting &&
            Field<int>(table, "roundNumber") == 2, "The shared continuation action opens round two on the current table");

        int profit = session.HouseProfit, strikes = session.Run.strikes;
        Require(table.LockBets() && table.RequestLaunch(), "Launch the next round to exercise machine fault handling");
        deadline = Time.realtimeSinceStartup + 6f;
        while (nextGame.Phase == PinballPhase.BetsLocked && Time.realtimeSinceStartup < deadline) yield return null;
        Require(nextGame.Phase == PinballPhase.BallInPlay, "The second ball should be in play");
        Field<Rigidbody2D>(board, "ball").position = new Vector2(10, 0);
        deadline = Time.realtimeSinceStartup + 6f;
        while (nextGame.Phase == PinballPhase.BallInPlay && Time.realtimeSinceStartup < deadline) yield return null;
        Require(nextGame.Phase == PinballPhase.Voided && nextGame.Settlements.Count == 0 && session.HouseProfit == profit &&
            session.Run.strikes == strikes && session.Run.successes == 1 && !session.Run.HasOffer, "An out-of-bounds fault has no payout, upgrade or strike");
        table.RetryVoidedRound();
        Require(Field<PinballGame>(table, "game").Phase == PinballPhase.Betting, "Retry after a machine fault");
        CheckSkillInspection(network, table, board);
        network.Back();
        Require(network.Panel == "" && network.Zone == "lobby" && Field<PinballBoard>(table, "board") == null,
            "Returning to the lobby closes the panel and releases its physics world");
    }

    static void CheckViewportLayout()
    {
        var sizes = new[] { new Vector2Int(640, 360), new Vector2Int(1280, 720), new Vector2Int(1366, 768),
            new Vector2Int(1920, 1080), new Vector2Int(2560, 1080), new Vector2Int(1024, 768),
            new Vector2Int(1280, 1024), new Vector2Int(900, 900), new Vector2Int(720, 1280) };
        using (var board = new PinballBoard())
        {
            foreach (Vector2Int size in sizes)
            {
                float consoleScale = CasinoConsole.ViewportScale(size.x, size.y);
                Rect available = CasinoConsole.LiveTableArea(size.x / consoleScale, size.y / consoleScale);
                var layout = new PinballTable.Layout(available);
                Require(Fits(available, layout.Panel) && Vector2.Distance(available.center, layout.Panel.center) < .01f,
                    "The table must fit the available viewport and stay centered at " + size);
                Require(layout.Stacked == (size.x <= size.y), "Wide windows use columns and square or portrait windows stack at " + size);

                Rect left = layout.SkillButton(PinballSkill.Deflector, PinballSide.Left);
                Rect right = layout.SkillButton(PinballSkill.Deflector, PinballSide.Right);
                Rect magnet = layout.SkillButton(PinballSkill.Magnet, PinballSide.Left);
                var controls = new[] { layout.Status, layout.Round, layout.Exit, layout.Cabinet, layout.Region(0),
                    layout.Region(1), layout.Region(2), layout.Guest(0), layout.Guest(1), layout.ActionStatus, layout.Action,
                    left, right, magnet, layout.SkillButton(PinballSkill.Magnet, PinballSide.Right),
                    layout.InspectionButton(true), layout.InspectionButton(false), layout.InspectionNotice };
                Require(controls.All(area => Fits(layout.Bounds, area)) && !layout.Status.Overlaps(layout.Round) &&
                    !layout.Cabinet.Overlaps(layout.Region(0)) && !layout.Cabinet.Overlaps(layout.Action) &&
                    !layout.Region(2).Overlaps(layout.Guest(0)) && !layout.Guest(0).Overlaps(layout.Guest(1)) &&
                    !layout.Guest(0).Overlaps(layout.ActionStatus) && !left.Overlaps(right) && !left.Overlaps(magnet) &&
                    !layout.ActionStatus.Overlaps(left) && !layout.InspectionButton(true).Overlaps(layout.InspectionButton(false)),
                    "Pins, readouts, and simultaneously visible controls must fit without overlap at " + size);

                var panelToScreen = Matrix4x4.Scale(new Vector3(consoleScale, consoleScale, 1)) * layout.ToConsole;
                foreach (Rect control in new[] { layout.Exit, layout.Action, left, right, magnet, layout.InspectionButton(true) })
                {
                    Vector2 visibleCenter = (layout.Panel.position + control.center * layout.Scale) * consoleScale;
                    Vector2 localClick = panelToScreen.inverse.MultiplyPoint3x4(visibleCenter);
                    Require(Vector2.Distance(localClick, control.center) < .01f && control.Contains(localClick),
                        "A click at the visual button center must map to that control at " + size);
                }

                Rect field = PinballTable.PlayfieldRect(layout.Cabinet);
                float fieldScale = field.height / PinballBoard.VisibleBounds.height;
                Require(Fits(layout.Cabinet, field), "The board should keep its aspect ratio inside the cabinet at " + size);
                for (int slot = 1; slot <= PinballGame.SlotCount; slot++)
                {
                    Rect mouth = PinballTable.SlotMouth(slot, field, fieldScale);
                    float centerX = PinballTable.ToCanvas(new Vector2(PinballBoard.SlotCenter(slot), -4.83f), field, fieldScale).x;
                    Require(Fits(field, mouth) && Mathf.Abs(mouth.center.x - centerX) < .01f,
                        "The slot mouth must stay centered over its sensor at " + size);
                }

                board.Launch(.5f);
                board.StartSkill(PinballSkill.Deflector, PinballSide.Left);
                foreach (BoxCollider2D rail in board.Rails.Append(board.Deflector))
                {
                    Vector2 railCenter = PinballTable.ToCanvas(rail.transform.TransformPoint(rail.offset), field, fieldScale);
                    var railToScreen = panelToScreen * PinballTable.RailTransform(railCenter, rail.transform.eulerAngles.z);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 end = Vector2.right * (side * rail.size.x * .5f);
                        Vector2 physicalEnd = rail.transform.TransformPoint(rail.offset + end);
                        Vector2 projected = panelToScreen.MultiplyPoint3x4(PinballTable.ToCanvas(physicalEnd, field, fieldScale));
                        Vector2 drawn = railToScreen.MultiplyPoint3x4(end * fieldScale);
                        Require(Vector2.Distance(projected, drawn) < .02f,
                            "Drawn rail and deflector endpoints must coincide with their colliders at " + size);
                    }
                }
                board.StopBall();
            }
        }
        Debug.Log("PINBALL_VIEWPORT_LAYOUT_PASS " + string.Join(", ", sizes.Select(size => size.x + "x" + size.y)));
    }

    static bool Fits(Rect outer, Rect inner) => inner.width > 0 && inner.height > 0 &&
        outer.xMin <= inner.xMin + .01f && outer.yMin <= inner.yMin + .01f &&
        outer.xMax >= inner.xMax - .01f && outer.yMax >= inner.yMax - .01f;

    static void CheckSkillPhysics()
    {
        using (var board = new PinballBoard())
        {
            var ball = Field<Rigidbody2D>(board, "ball");
            ball.gravityScale = 0;
            PlaceBall(board, ball, new Vector2(0, -.69f), Vector2.down * 4);
            for (int i = 0; i < 6; i++) board.Step(.02f);
            Require(Mathf.Abs(ball.velocity.x) < .01f && ball.velocity.y < -3.8f, "An unassisted ball passes the center hinge");

            foreach (var side in new[] { PinballSide.Left, PinballSide.Right })
            {
                PlaceBall(board, ball, new Vector2(0, -.69f), Vector2.down * 4);
                board.StartSkill(PinballSkill.Deflector, side);
                for (int i = 0; i < 6; i++) board.Step(.02f);
                Require(board.Deflector.enabled && (int)side * ball.velocity.x > 1f,
                    "The physical deflector changes the ball's velocity toward " + side);

                foreach (float x in new[] { -1.75f, 0f, 1.75f })
                foreach (float y in new[] { 3.36f, 2.37f, -3.1f })
                {
                    var start = new Vector2(x, y);
                    PlaceBall(board, ball, start, Vector2.zero);
                    board.StartSkill(PinballSkill.Magnet, side);
                    for (int i = 0; i < 4; i++) board.Step(.13f);
                    float speed = (int)side * ball.velocity.x;
                    Require(!board.ActiveSkill.HasValue && speed > 3f && speed <= 3.25f &&
                        (int)side * (ball.position.x - start.x) > .6f && Mathf.Abs(ball.position.y - start.y) < .01f,
                        "The global pulse pulls from " + start + " toward " + side + " for half a second");
                    board.Step(.02f);
                    Require((int)side * ball.velocity.x <= speed, "An expired magnet ceases to accelerate the ball");
                }
            }

            PlaceBall(board, ball, new Vector2(2.91f, 2.34f), Vector2.down * .35f);
            board.StartSkill(PinballSkill.Deflector, PinballSide.Left);
            for (int i = 0; i < 6; i++) board.Step(.13f);
            Require(board.Deflector.enabled && Mathf.Abs(board.SkillSecondsRemaining - .12f) < .0001f,
                "A missed deflector remains live for its full duration");
            board.Step(.13f);
            Require(!board.Deflector.enabled && !board.ActiveSkill.HasValue && Mathf.Abs(ball.velocity.x) < .01f,
                "A ball that misses the deflector receives no horizontal impulse");

            ball.gravityScale = .8f;
            int deflected = CountChangedLandings(board, ball, PinballSkill.Deflector, new Vector2(0, -.72f));
            int pulled = CountChangedLandings(board, ball, PinballSkill.Magnet, new Vector2(-2.25f, 2.37f));
            Require(deflected > 0 && pulled > 0, "Each intervention changes at least one physical slot across paired shots");
            Debug.Log("PINBALL_SKILL_LANDINGS deflector=" + deflected + " magnet=" + pulled + " out of 9 paired shots per skill");
        }
        Debug.Log("PINBALL_SKILL_PHYSICS_PASS global magnet at nine positions in both directions, deflector collision and miss, skill expiry");
    }

    static int CountChangedLandings(PinballBoard board, Rigidbody2D ball, PinballSkill skill, Vector2 center)
    {
        int changes = 0;
        for (int sample = -4; sample <= 4; sample++)
        {
            Vector2 start = center + Vector2.right * (sample * .1f);
            int? original = LandFrom(start, null);
            int? assisted = LandFrom(start, skill);
            if (original.HasValue && assisted.HasValue && original.Value != assisted.Value) changes++;
        }
        return changes;

        int? LandFrom(Vector2 start, PinballSkill? intervention)
        {
            PlaceBall(board, ball, start, Vector2.down * 4);
            if (intervention.HasValue) board.StartSkill(intervention.Value, PinballSide.Right);
            for (int step = 0; step < 510 && !board.Faulted && !board.LandedSlot.HasValue; step++) board.Step(.02f);
            return board.LandedSlot;
        }
    }

    static void PlaceBall(PinballBoard board, Rigidbody2D ball, Vector2 position, Vector2 velocity)
    {
        board.StopBall();
        board.Launch(.5f);
        ball.position = position;
        ball.velocity = velocity;
    }

    static void CheckSkillInspection(CasinoNetwork network, PinballTable table, PinballBoard board)
    {
        CasinoSession session = network.Session;
        var ball = Field<Rigidbody2D>(board, "ball");
        int previousRank = session.Run.ranks[(int)UpgradeId.NoiseProtocol];
        session.Run.ranks[(int)UpgradeId.NoiseProtocol] = 3;
        StartControlledBall(table);
        ball.gravityScale = 0;
        ball.position = new Vector2(0, 2.37f);
        ball.velocity = Vector2.zero;
        GuestTableSnapshot beforePulse = Snapshot(table);
        Require(!table.TryUseSkill(PinballSkill.Magnet, (PinballSide)0) && !table.SkillUsed &&
            table.TryUseSkill(PinballSkill.Magnet, PinballSide.Left) && !table.TryUseSkill(PinballSkill.Deflector, PinballSide.Right),
            "An invalid direction spends nothing and a legal activation immediately reserves the shared chance");
        for (int step = 0; step < 4; step++) table.FixedTick(.13f);
        int exposure = Mathf.RoundToInt(3 * session.Run.ExposureMultiplier(skill: true));
        var afterPulse = Snapshot(table).Guests;
        Require(exposure < 3 && ball.velocity.x < -3f && !board.ActiveSkill.HasValue && table.SkillUsed && !table.HasInspection &&
            afterPulse.Where(guest => !guest.HasLeft).All(guest => guest.Alertness - beforePulse.Guests.Single(before => before.Id == guest.Id).Alertness ==
                ObservedRisk(guest, exposure)) && !table.TryUseSkill(PinballSkill.Deflector, PinballSide.Right),
            "The pulse pulls from the center, applies the modified exposure once, and spends the shared use");
        session.Run.ranks[(int)UpgradeId.NoiseProtocol] = previousRank;
        ball.gravityScale = .8f;
        ball.position = new Vector2(10, 0);
        table.FixedTick(.02f);
        table.RetryVoidedRound();

        StartControlledBall(table);
        PrimeInspection(table);
        var timedRound = Field<PinballGame>(table, "game");
        ball.position = new Vector2(0, 2.37f);
        ball.velocity = new Vector2(-.2f, -1.3f);
        ball.angularVelocity = 42f;
        Require(table.TryUseSkill(PinballSkill.Deflector, PinballSide.Left), "Start a deflector that will trigger inspection");
        table.FixedTick(.02f);
        Require(table.HasInspection, "The exposure requests inspection before the flight step");
        var position = ball.position;
        var velocity = ball.velocity;
        float spin = ball.angularVelocity, remaining = board.SkillSecondsRemaining;
        Require(remaining == PinballBoard.DeflectorSeconds, "Inspection reserves the entire unstepped effect");
        for (int step = 0; step < 30; step++) table.FixedTick(.02f);
        Require(ball.position == position && ball.velocity == velocity && ball.angularVelocity == spin &&
            board.SkillSecondsRemaining == remaining && timedRound.Phase == PinballPhase.BallInPlay,
            "The ball, its velocities and its active timer freeze together");
        session.Run.ranks[(int)UpgradeId.EmergencyPurge] = 1;
        int cost = session.Run.Value(UpgradeId.EmergencyPurge), credits = session.Credits;
        Require(table.TryPurgeInspection() && !table.TryPurgeInspection() && session.Credits == credits - cost &&
            !table.HasInspection && ball.velocity == velocity && ball.angularVelocity == spin && board.SkillSecondsRemaining == remaining &&
            !table.TryUseSkill(PinballSkill.Magnet, PinballSide.Right), "Clearing spends the upgraded cost once and preserves the skill and momentum");
        table.FixedTick(.02f);
        Require(ball.position != position && Mathf.Abs(board.SkillSecondsRemaining - (remaining - .02f)) < .0001f,
            "The first resumed step advances the original ball and the original skill timer");
        ball.position = new Vector2(10, 0);
        table.FixedTick(.02f);
        table.RetryVoidedRound();

        StartControlledBall(table);
        PrimeInspection(table);
        ball.position = new Vector2(PinballBoard.SlotCenter(3), -4.66f);
        ball.velocity = Vector2.down * 3.2f;
        var landingRound = Field<PinballGame>(table, "game");
        string roundId = Field<string>(table, "roundId");
        int profit = session.HouseProfit, successes = session.Run.successes;
        var chips = Snapshot(table).Guests.Select(guest => guest.Chips).ToArray();
        Require(table.TryUseSkill(PinballSkill.Deflector, PinballSide.Right), "Queue a skill immediately before entering the slot sensor");
        table.FixedTick(.02f);
        Require(table.HasInspection && !board.LandedSlot.HasValue && !session.Run.HasOffer && session.HouseProfit == profit &&
            Snapshot(table).Guests.Select(guest => guest.Chips).SequenceEqual(chips), "Inspection takes priority over the same-step landing and payout");
        Require(table.TryPurgeInspection(), "Clear the same-step inspection");
        table.FixedTick(.02f);
        for (int i = 0; i < 5; i++) table.FixedTick(.02f);
        Require(landingRound.Phase == PinballPhase.Settled && landingRound.LandedSlot == 3 && session.Run.successes == successes + 1 &&
            session.HouseProfit - profit == landingRound.HouseNetChips && !landingRound.TryRecordLanding(3),
            "The deferred sensor fires when resumed and credits the ledger once");
        table.ShowUpgrades();
        Invoke(network, "ClaimUpgrade", session.Run.choices[0]);
        Require(!session.RecordPinball(roundId, landingRound) && !new CasinoSession(SavePath).RecordPinball(roundId, landingRound),
            "A repeated callback or reloaded round ID does not post a second payout");
        Invoke(network, "ContinueAfterReward");

        StartControlledBall(table);
        PrimeInspection(table);
        var voidedRound = Field<PinballGame>(table, "game");
        int strikes = session.Run.strikes;
        profit = session.HouseProfit;
        credits = session.Credits;
        chips = Snapshot(table).Guests.Select(guest => guest.Chips).ToArray();
        Require(table.TryUseSkill(PinballSkill.Deflector, PinballSide.Right), "A new ball grants one new intervention");
        table.FixedTick(.02f);
        Require(table.HasInspection && table.TryConfirmTampering() && !table.TryConfirmTampering() && !table.TryPurgeInspection(),
            "Confirm a pending inspection exactly once");
        table.FixedTick(.02f);
        Require(voidedRound.Phase == PinballPhase.Voided && voidedRound.Settlements.Count == 0 && !board.ActiveSkill.HasValue &&
            Snapshot(table).Failure != null && session.Run.strikes == strikes + 1 && !session.Run.HasOffer && session.HouseProfit == profit &&
            session.Credits == credits && Snapshot(table).Guests.Select(guest => guest.Chips).SequenceEqual(chips),
            "Confirmed cheating produces one strike and no payout or upgrade");
        Debug.Log("PINBALL_INSPECTION_PASS spend, pause, resume, same-step priority, dedupe and confirmed strike");
    }

    static void StartControlledBall(PinballTable table)
    {
        Require(!table.SkillUsed && !table.TryUseSkill(PinballSkill.Deflector, PinballSide.Right) && table.LockBets() && table.RequestLaunch(),
            "Each new ball starts with a fresh skill and waits for launch");
        table.FixedTick(.02f);
    }

    static GuestTableSnapshot Snapshot(PinballTable table) => Field<GuestTableSnapshot>(table, "snapshot");

    static void PrimeInspection(PinballTable table)
    {
        var guests = Field<GuestTableSession>(table, "guests");
        string id = guests.GetSnapshot().Guests.First(guest => !guest.HasLeft).Id;
        string roundId = Field<string>(table, "roundId");
        var observer = new[] { id };
        GuestTableSnapshot state = guests.GetSnapshot();
        for (int i = 0; i < 160 && state.Guests.Single(guest => guest.Id == id).Alertness < 58.5m; i++)
        {
            guests.ObserveAction(roundId + "-prime-" + i, observer, 1);
            state = guests.GetSnapshot();
        }
        Require(state.PendingInspection == null && state.Guests.Single(guest => guest.Id == id).Alertness >= 58.5m,
            "Prime an active guest just below the shared inspection threshold");
        typeof(PinballTable).GetField("snapshot", PrivateInstance).SetValue(table, state);
    }

    static decimal ObservedRisk(GuestState guest, int exposure)
    {
        object profile = typeof(GuestState).GetProperty("Profile", PrivateInstance).GetValue(guest);
        return (decimal)profile.GetType().GetMethod("ObserveRisk", PrivateInstance).Invoke(profile, new object[] { exposure });
    }

    static void CheckLocalPhysics()
    {
        using (var board = new PinballBoard())
        {
            var ball = Field<Rigidbody2D>(board, "ball");
            for (int slot = 1; slot <= PinballGame.SlotCount; slot++)
            {
                board.Launch(.5f);
                ball.position = new Vector2(PinballBoard.SlotCenter(slot), -4f);
                ball.velocity = Vector2.down;
                for (int step = 0; step < 80 && !board.LandedSlot.HasValue; step++) board.Step(.02f);
                Require(board.LandedSlot == slot, "The physical sensor must uniquely identify slot " + slot);
            }

            var slots = new int[PinballGame.SlotCount];
            int faults = 0;
            for (int sample = 0; sample <= 60; sample++)
            {
                board.Launch(sample / 60f);
                for (int step = 0; step < 510 && !board.Faulted && !board.LandedSlot.HasValue; step++) board.Step(.02f);
                if (board.LandedSlot is int slot) slots[slot - 1]++;
                else faults++;
            }
            Debug.Log("PINBALL_LAUNCH_SAMPLES slots=" + string.Join(",", slots) + " faults=" + faults);
            Require(faults <= 5 && slots.Count(count => count > 0) >= 3, "Normal launches should reach several slots with few faults");

            board.Launch(.5f);
            ball.position = new Vector2(-3, 4);
            ball.velocity = Vector2.zero;
            ball.gravityScale = 0;
            for (int step = 0; step < 60 && !board.Faulted; step++) board.Step(.02f);
            Require(board.Faulted && !board.LandedSlot.HasValue, "A stationary ball triggers a machine fault");
        }
    }

    static void CheckLanguages()
    {
        var keys = new[] { "Pinball", "Left zone", "Center zone", "Right zone", "Launch ball", "Ball in play", "Slot {0} · {1}",
            "{0} · {1}× return", "House net if hit: {0}", "{0} · {1} chips wagered", "Machine fault · round void", "No eligible wagers", "Next round",
            "Deflector", "Magnet pulse", "Left", "Right", "Intervention ready", "Intervention used", "{0} · exposure +{1}",
            "{0} · {1} · {2:0.0} s left", "Inspection pending · ball paused", "Tampering confirmed · ball voided" };
        PlayerPrefs.SetInt(CasinoLanguage.PreferenceKey, 0);
        Require(keys.All(CasinoLanguage.HasTranslation), "Every pinball HUD key should have a Simplified Chinese translation");
        foreach (char character in keys.SelectMany(CasinoLanguage.T).Where(character => character > 127).Distinct())
            Require(CasinoLanguage.UiFont.HasCharacter(character), "Missing pinball UI glyph U+" + ((int)character).ToString("X4"));
        CasinoLanguage.Toggle();
        Require(keys.All(key => CasinoLanguage.T(key) == key), "The live language switch restores English");
        CasinoLanguage.Toggle();
    }

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
    static void Invoke(object target, string name, params object[] arguments) =>
        target.GetType().GetMethod(name, PrivateInstance).Invoke(target, arguments);
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
