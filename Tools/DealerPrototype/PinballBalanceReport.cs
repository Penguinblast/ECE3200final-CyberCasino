#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy into Assets in a PinballValidation-Balance-* project and run Tuanjie with
// -batchmode -nographics -executeMethod PinballBalanceReport.Run (omit -quit).
// Add -pinballSamples <csv-path> to export each trial.
public sealed class PinballBalanceReport : MonoBehaviour
{
    const int SampleSize = 4096;
    const int StressSize = 1024;
    const int Seed = 3200;
    const float Step = .02f;
    static bool IsIsolated => Application.productName.StartsWith("PinballValidation-Balance-", StringComparison.Ordinal);
    static readonly CasinoRun NoUpgrades = new CasinoRun();

    bool runner, deflectorContact;

    public static void Run()
    {
        if (!IsIsolated) throw new InvalidOperationException("Use an isolated PinballValidation-Balance-* project");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartReport()
    {
        if (IsIsolated && Environment.GetCommandLineArgs().Contains("PinballBalanceReport.Run"))
            new GameObject("Pinball balance report").AddComponent<PinballBalanceReport>().runner = true;
    }

    void Start()
    {
        if (!runner) return;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            RunReport();
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.rigidbody != null) deflectorContact = true;
    }

    static void RunReport()
    {
        using (var samples = OpenSamples())
        using (var board = new PinballBoard())
        {
            var probe = board.Deflector.gameObject.AddComponent<PinballBalanceReport>();
            var unassisted = new Totals();
            var deflector = new Totals();
            var magnet = new Totals();
            var stressDeflector = new Totals();
            var stressMagnet = new Totals();
            var random = new System.Random(Seed);
            for (int sample = 0; sample < SampleSize; sample++)
            {
                float strength = (float)((sample + random.NextDouble()) / SampleSize);
                int guestSeed = random.Next(), betSeed = random.Next();
                Shot baseline = Shoot(board, probe, strength, guestSeed, betSeed, null, stress: false);
                Record(unassisted, "baseline", baseline);
                Record(deflector, "deflector", Shoot(board, probe, strength, guestSeed, betSeed, PinballSkill.Deflector, stress: false));
                Record(magnet, "magnet", Shoot(board, probe, strength, guestSeed, betSeed, PinballSkill.Magnet, stress: false));
                if (sample % (SampleSize / StressSize) == 0)
                {
                    Record(stressDeflector, "stress_deflector", Shoot(board, probe, strength, guestSeed, betSeed, PinballSkill.Deflector, stress: true));
                    Record(stressMagnet, "stress_magnet", Shoot(board, probe, strength, guestSeed, betSeed, PinballSkill.Magnet, stress: true));
                }

                void Record(Totals totals, string policy, Shot shot)
                {
                    totals.Add(shot, baseline);
                    if (samples == null) return;
                    var game = shot.Game;
                    var first = game.Bets[0];
                    var second = game.Bets[1];
                    long grossReturn = game.LandedSlot.HasValue ? (long)first.Amount + second.Amount - game.HouseNetChips : 0;
                    string trigger = shot.Side.HasValue
                        ? $"{shot.Side},{shot.TriggerPosition.x:R},{shot.TriggerPosition.y:R},{shot.TriggerVelocity.x:R},{shot.TriggerVelocity.y:R}"
                        : ",,,,";
                    samples.WriteLine($"{policy},{sample},{strength:R},{guestSeed},{betSeed},{first.Region},{first.Amount},{second.Region},{second.Amount}," +
                        $"{baseline.Game.LandedSlot},{game.LandedSlot},{shot.Fault},{shot.Steps * (double)Step:F2},{shot.Used},{shot.Affected}," +
                        $"{shot.Inspected},{trigger},{grossReturn},{game.HouseNetChips}");
                }
            }

            Debug.Log($"PINBALL_SAMPLE seed={Seed} step={Step} fresh={SampleSize} stress={StressSize} stress_target=50..58.5 engine={Application.unityVersion}");
            unassisted.Print("baseline");
            deflector.Print("deflector");
            magnet.Print("magnet");
            stressDeflector.Print("stress_deflector");
            stressMagnet.Print("stress_magnet");
        }
    }

    static StreamWriter OpenSamples()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-pinballSamples");
        if (index < 0) return null;
        if (index + 1 >= args.Length) throw new ArgumentException("Specify a CSV path after -pinballSamples");
        var output = new StreamWriter(args[index + 1]);
        output.WriteLine("policy,sample,launch_strength,guest_seed,bet_seed,bet1_region,bet1_chips,bet2_region,bet2_chips," +
            "baseline_slot,landed_slot,fault,physics_seconds,skill_used,physically_affected,inspected," +
            "skill_side,trigger_x,trigger_y,trigger_vx,trigger_vy,gross_return_chips,house_net_chips");
        return output;
    }

    static Shot Shoot(PinballBoard board, PinballBalanceReport probe, float strength, int guestSeed, int betSeed, PinballSkill? skill, bool stress)
    {
        var guests = PinballTable.SeatGuests(guestSeed);
        var initial = guests.GetSnapshot();
        var game = PinballTable.TakeBets(guests, initial, new System.Random(betSeed));
        if (game.Bets.Count != PinballGame.SeatCount || !game.TryLockBets() || !game.TryLaunch())
            throw new InvalidOperationException("The seeded NPC fixture must produce two valid wagers");

        var shot = new Shot { Game = game };
        string[] observers = initial.Guests.Select(guest => guest.Id).ToArray();
        long[] net = { game.GetProjectedHouseNet(PinballRegion.Left), game.GetProjectedHouseNet(PinballRegion.Center),
            game.GetProjectedHouseNet(PinballRegion.Right) };
        probe.deflectorContact = false;
        board.Launch(strength);
        while (!board.LandedSlot.HasValue && !board.Faulted)
        {
            if (++shot.Steps > 510) throw new InvalidOperationException("The board did not reach a terminal result");
            if (!shot.Used && skill is PinballSkill available && ChooseSide(board, available, net) is PinballSide side)
            {
                if (stress) PrimeAlertness(guests, observers[0], 50m + (guestSeed % 18) * .5m);
                shot.Side = side;
                shot.TriggerPosition = board.BallPosition;
                shot.TriggerVelocity = board.BallVelocity;
                board.StartSkill(available, side);
                shot.Used = true;
                var inspection = guests.ObserveAction("skill", observers, PinballTable.SkillExposure(available, NoUpgrades)).NewInspection;
                if (inspection != null)
                {
                    shot.Inspected = true;
                    // Model immediate clearing. The run pays in credits and no physics time passes during review.
                    guests.ResolveInspection(inspection.Id, confirmed: false);
                }
            }

            if (board.ActiveSkill is { } active && active.Skill == PinballSkill.Magnet) shot.Affected = true;
            board.Step(Step);
        }

        shot.Affected |= probe.deflectorContact;
        shot.Fault = board.Fault;
        if (board.LandedSlot is int slot)
        {
            if (!game.TryRecordLanding(slot) || !game.TrySettle()) throw new InvalidOperationException("Could not settle slot " + slot);
            guests.SettleRound("round", game.Settlements);
        }
        else if (!game.TryVoid()) throw new InvalidOperationException("A machine fault must void the round");
        return shot;
    }

    static PinballSide? ChooseSide(PinballBoard board, PinballSkill skill, long[] net)
    {
        Vector2 position = board.BallPosition, velocity = board.BallVelocity;
        if (velocity.y >= -.4f) return null;
        PinballRegion forecast = RegionAt(position.x + .3f * velocity.x);
        if (skill == PinballSkill.Deflector)
        {
            float distance = position.y - board.Deflector.transform.position.y;
            float time = distance / -velocity.y;
            if (distance < .20f || time > .22f || Mathf.Abs(position.x + time * velocity.x) > .80f) return null;
        }

        long leftNet = net[(int)PinballRegion.Left], rightNet = net[(int)PinballRegion.Right];
        PinballSide side = leftNet == rightNet ? (velocity.x < 0f ? PinballSide.Left : PinballSide.Right)
            : (leftNet > rightNet ? PinballSide.Left : PinballSide.Right);
        PinballRegion target = side == PinballSide.Left ? PinballRegion.Left : PinballRegion.Right;
        return net[(int)target] > net[(int)forecast] ? side : (PinballSide?)null;
    }

    static PinballRegion RegionAt(float x)
    {
        for (int slot = 1; slot < PinballGame.SlotCount; slot++)
            if (x < PinballBoard.SlotRightEdge(slot)) return PinballGame.RegionForSlot(slot);
        return PinballRegion.Right;
    }

    static void PrimeAlertness(GuestTableSession guests, string observer, decimal target)
    {
        string[] observers = { observer };
        for (int i = 0; guests.GetSnapshot().Guests[0].Alertness < target; i++)
            guests.ObserveAction("prime-" + i, observers, 1);
        if (guests.GetSnapshot().PendingInspection != null) throw new InvalidOperationException("Priming opened an inspection prematurely");
    }

    struct Shot
    {
        internal PinballGame Game;
        internal int Steps;
        internal PinballFault Fault;
        internal bool Used, Affected, Inspected;
        internal PinballSide? Side;
        internal Vector2 TriggerPosition, TriggerVelocity;
    }

    sealed class Totals
    {
        readonly int[] slots = new int[PinballGame.SlotCount];
        readonly int[] faults = new int[4];
        readonly int[] bets = new int[3], wins = new int[3];
        readonly long[] stakes = new long[3], returned = new long[3];
        int count, ticks, used, affected, inspected, differentSlots, differentRegions;
        long net;

        internal void Add(Shot shot, Shot baseline)
        {
            count++;
            ticks += shot.Steps;
            if (shot.Used) used++;
            if (shot.Affected) affected++;
            if (shot.Inspected) inspected++;
            faults[(int)shot.Fault]++;
            if (!shot.Game.LandedSlot.HasValue) return;

            slots[shot.Game.LandedSlot.Value - 1]++;
            if (shot.Used && baseline.Game.LandedSlot.HasValue)
            {
                if (shot.Game.LandedSlot != baseline.Game.LandedSlot) differentSlots++;
                if (shot.Game.LandedRegion != baseline.Game.LandedRegion) differentRegions++;
            }
            net += shot.Game.HouseNetChips;
            for (int i = 0; i < shot.Game.Bets.Count; i++)
            {
                PinballBet bet = shot.Game.Bets[i];
                RoundSettlement result = shot.Game.Settlements[i];
                int region = (int)bet.Region;
                bets[region]++;
                stakes[region] += bet.Amount;
                if (result.Outcome != GuestRoundOutcome.Win) continue;
                wins[region]++;
                returned[region] += (long)bet.Amount + result.ChipDelta;
            }
        }

        internal void Print(string name)
        {
            int[] regions = { slots[0] + slots[1], slots[2], slots[3] + slots[4] };
            Debug.Log($"PINBALL_BALANCE {name} n={count} slots={string.Join(",", slots)} regions={string.Join(",", regions)} " +
                $"faults(stall,timeout,out)={faults[1]},{faults[2]},{faults[3]} mean_s={ticks * (double)Step / count:F5} " +
                $"used={used} affected={affected} changed_slot={differentSlots} changed_region={differentRegions} inspected={inspected} " +
                $"house_net={net} net_per_ball={net / (double)count:F5} " +
                $"wins={string.Join(",", wins)} bets={string.Join(",", bets)} returned={string.Join(",", returned)} stakes={string.Join(",", stakes)}");
        }
    }
}
#endif
