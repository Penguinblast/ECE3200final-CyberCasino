using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using DealerPrototype;
using UnityEngine;

/// <summary>The shared ledger for the mirror, table terminals and executive desk.</summary>
public sealed partial class CasinoSession
{
    public const int ExperiencePerLevel = 3;
    // The collector's rotation is part of the meaning of existing save data.
    const int WishTableCount = 6;

    private sealed class Table
    {
        public readonly string Id, Name, Signature;
        public readonly int Take;

        public Table(string id, string name, string signature, int take)
        {
            Id = "table." + id;
            Name = name;
            Signature = signature;
            Take = take;
        }
    }

    private static readonly Table[] Tables =
    {
        new Table("poker", "Texas Hold'em", "Royal flush", 16),
        new Table("blackjack", "Blackjack", "Natural blackjack", 12),
        new Table("roulette", "Roulette", "Straight-up 17", 14),
        new Table("baccarat", "Baccarat", "Natural nine", 13),
        new Table("sicbo", "Three-Dice Table", "Triple six", 15),
        new Table("vip", "VIP Poker", "Royal flush", 20),
        new Table("duckrace", "Duck Race", "", 0),
        new Table("pinball", "Pinball", "", 0),
        new Table("neonshuttle", "Neon Shuttle", "Cash out at 3× or higher", 0)
    };

    private enum Disposition { Cautious, Compulsive, Generous, Superstitious, Collector, HighRoller }

    private sealed class Patron
    {
        public readonly string Name, Trait, Detail;
        public readonly Disposition Personality;
        public readonly int Threshold, FirstCoins, Favourite;

        public Patron(string name, Disposition personality, string trait, string detail,
            int threshold, int firstCoins, int favourite)
        {
            Name = name;
            Personality = personality;
            Trait = trait;
            Detail = detail;
            Threshold = threshold;
            FirstCoins = firstCoins;
            Favourite = favourite;
        }
    }

    private static readonly Patron[] Patrons =
    {
        new Patron("Mara", Disposition.Cautious, "Cautious",
            "Needs three fulfilled wishes before trusting the mirror. Asks for ordinary wins until then.", 3, 1, 1),
        new Patron("Dex", Disposition.Compulsive, "Compulsive",
            "One hit earns his trust. He asks for triple six on his very first visit.", 1, 2, 4),
        new Patron("Sol", Disposition.Generous, "Generous",
            "After two hits, doubles every offering while keeping the request modest.", 2, 3, 3),
        new Patron("Inez", Disposition.Superstitious, "Superstitious",
            "Always plays roulette. Pays a premium for her lucky number once she believes.", 2, 2, 2),
        new Patron("Kit", Disposition.Collector, "Collector",
            "Moves to a different table after every fulfilled wish and always requests its signature result.", 2, 2, 0),
        new Patron("Vale", Disposition.HighRoller, "High roller",
            "Returns to VIP Poker. Once convinced, pays a premium for a royal flush.", 2, 3, 5)
    };

    private enum Objective { NetProfit, Coverage, LuckyGuests, MirrorWishes, RouletteProfit, HouseStreak, ArcadeProfit, CleanRound }

    private sealed class Contract
    {
        public readonly Objective Kind;
        public readonly string Title, Brief;
        public readonly int Goal, Duration, Reward, Experience, Penalty;

        public Contract(Objective kind, string title, string brief,
            int goal, int seconds, int reward, int experience, int penalty)
        {
            Kind = kind;
            Title = title;
            Brief = brief;
            Goal = goal;
            Duration = seconds;
            Reward = reward;
            Experience = experience;
            Penalty = penalty;
        }
    }

    private static readonly Contract[] Contracts =
    {
        new Contract(Objective.NetProfit, "Balance the books", "Earn 60 net credits for the casino. Guest payouts count against the total.", 60, 90, 18, 3, 8),
        new Contract(Objective.Coverage, "Wake the floor", "Settle a round at four different tables.", 4, 95, 24, 3, 10),
        new Contract(Objective.LuckyGuests, "Good publicity", "Deliver two signature results. Each must be at a different table.", 2, 75, 28, 3, 12),
        new Contract(Objective.MirrorWishes, "Repeat business", "Fulfil two guests' mirror wishes before the shift ends.", 2, 150, 36, 4, 14),
        new Contract(Objective.RouletteProfit, "Recover the wheel", "Earn 42 net casino credits at Roulette. Other tables do not count.", 42, 65, 30, 3, 12),
        new Contract(Objective.HouseStreak, "Protect the margin", "Post three consecutive house wins. A guest payout breaks the streak.", 3, 65, 32, 4, 14),
        new Contract(Objective.ArcadeProfit, "Arcade operator", "Earn a positive net result on both Duck Race and Pinball.", 2, 300, 48, 4, 10),
        new Contract(Objective.CleanRound, "Off the radar", "Finish a round at a monitored table without triggering an inspection.", 1, 180, 22, 3, 8)
    };

    [Serializable]
    private sealed class RouletteSeries
    {
        public int spins;
        public long net;
        public long earned;
        public bool fulfilledWish;
        public bool completedContract;
        public RoundRecord missionReceipt;
        public RoundRecord wishReceipt;
    }

    [Serializable] private sealed class TableReception
    {
        public string table;
        public long net, earned;
        public bool wish, contract, inspected, hadLoss;
        public RoundRecord wishReceipt, missionReceipt;
    }
    internal const int ReceptionProfitGoal=200;
    [Serializable]
    private sealed class Ledger
    {
        public int version = 1;
        public int tutorialStage;
        public List<string> acknowledgedTableRules = new List<string>();
        public int slotCycleSpins;
        public long slotCycleNet;
        public SlotLever lever = new SlotLever();
        public RoundRecord receipt;
        public int credits = 200;
        public int[] marketItems = new int[6];
        public int streak, runIncome;
        public bool metJohnny, ownsFactoryReset;
        public bool endingStarted;
        public string legendName;
        public int experience;
        public int houseProfit;
        public int visitor;
        public int[] fulfilled = new int[Patrons.Length];
        public bool wishActive;
        public string wishTableOverride;
        public int contract;
        public bool missionActive;
        public float seconds;
        public int progress;
        public int markedTables;
        public float cooldown;
        public string result = "";
        public string missionReport = "";
        public CasinoRun run = new CasinoRun();
        public RouletteSeries roulette = new RouletteSeries();
        public SlotMachineGame.Snapshot slotMachine;
        public string diceState = "";
        public int diceOwned = 1;
        public List<TableReception> receptions=new List<TableReception>();
        public List<string> settledRounds = new List<string>();
    }

    private Ledger state;
    private readonly string path;
    readonly SlotMachineSkillSettings slotSkillSettings;
    private float unsavedSeconds;
    public string SaveWarning { get; private set; } = "";
    internal SlotMachineGame SlotMachine { get; }

    public CasinoSession() : this(SlotPath(activeSlot)) { }

    internal CasinoSession(SlotMachineSkillSettings settings) : this(SlotPath(activeSlot), settings) { }

    public CasinoSession(string savePath) : this(savePath, null) { }

    internal CasinoSession(string savePath, SlotMachineSkillSettings settings) : this(savePath, settings, false) { }

    internal static CasinoSession CreatePractice() => new CasinoSession(null, null, true);
    internal bool IsPractice { get; }

    private CasinoSession(string savePath, SlotMachineSkillSettings settings, bool practice)
    {
        IsPractice = practice;
        if (!practice && string.IsNullOrEmpty(savePath)) throw new ArgumentException("A save file path is required.", nameof(savePath));
        path = practice ? null : Path.GetFullPath(savePath);
        slotSkillSettings = settings ?? new SlotMachineSkillSettings();
        state = practice ? new Ledger() : LoadLedger(path) ?? LoadLedger(path + ".bak") ?? new Ledger();
        if(state.receptions==null)state.receptions=new List<TableReception>();
        SlotMachine = new SlotMachineGame(state.slotMachine);
        if (state.roulette == null) state.roulette = new RouletteSeries();
        if (state.run == null) state.run = new CasinoRun();
        state.run.Repair();
        if (state.settledRounds == null) state.settledRounds = new List<string>();
        recordedTableRounds = new HashSet<string>(state.settledRounds, StringComparer.Ordinal);
    }

    internal CasinoRun Run => state.run;

    internal void EnterTable(string tableId)
    {
        roundInspected = false;
        if (FindTable(tableId) >= 0 && BeginRunIfNeeded()) Save();
    }

    bool BeginRunIfNeeded()
    {
        if (Run.active) return false;
        state.runIncome = state.streak = 0;
        state.run = new CasinoRun { active = true, seed = Guid.NewGuid().GetHashCode() };
        return true;
    }

    internal bool WithdrawRun()
    {
        if (!Run.CanWithdraw) return false;
        state.credits += ExtractionBonus;
        Run.End(cashedOut: true);
        Save();
        return true;
    }

    internal bool ChooseUpgrade(UpgradeId id)
    {
        if (!Run.Choose(id)) return false;
        if (id == UpgradeId.Cash) state.credits += CasinoRun.CashAward;
        Save();
        return true;
    }

    internal bool RerollUpgrades()
    {
        if (!Run.TryReroll()) return false;
        Save();
        return true;
    }

    bool roundInspected;
    internal void NoteInspection() => roundInspected = true;

    internal void RecordRunStrike(bool forfeitRoulette = false)
    {
        if (!Run.active || Run.HasOffer) return;
        if (forfeitRoulette) state.roulette = new RouletteSeries();
        state.receptions.Clear();
        ApplyRunStrike();
        Save();
    }

    void ApplyRunStrike()
    {
        if (Run.ShieldedStrike()) return;
        state.streak = 0;
        Run.strikes++;
        if (Run.strikes >= CasinoRun.StrikeLimit)
        {
            state.credits -= Math.Min(Math.Max(0, Credits), state.runIncome / 5);
            Run.End(cashedOut: false);
        }
    }

    internal int RouletteSpinsCompleted => state.roulette.spins;
    internal int RouletteExitFee => RouletteSpinsCompleted == 0 ? 0 : 3 * (RouletteGame.SpinsPerRound - RouletteSpinsCompleted);

    internal bool LeaveRoulette(bool authorizeFee)
    {
        int fee = RouletteExitFee;
        if (fee == 0) return true;
        if (!authorizeFee || Credits < fee) return false;
        state.credits -= fee;
        state.receptions.RemoveAll(r => r.table == RouletteGame.AnchorId);
        state.roulette = new RouletteSeries();
        Save();
        return true;
    }

    public int Credits => state.credits;

    internal void AddCheatCredits()
    {
        const int amount = 10000;
        if (IsPractice || state.endingStarted || Credits > int.MaxValue - amount) return;
        state.credits += amount;
        Save();
    }

    internal const int FactoryResetPrice = 10000;
    internal bool MetJohnny => state.metJohnny;
    internal bool OwnsFactoryReset => state.ownsFactoryReset;

    internal void FinishJohnnyIntro()
    {
        if (MetJohnny) return;
        state.metJohnny = true;
        Save();
    }

    internal bool BuyFactoryReset()
    {
        if (!MetJohnny || OwnsFactoryReset || Credits < FactoryResetPrice || IsPractice) return false;
        state.credits -= FactoryResetPrice;
        state.ownsFactoryReset = true;
        if (WriteSave(createOnly: false)) return true;
        state.credits += FactoryResetPrice;
        state.ownsFactoryReset = false;
        return false;
    }
    public int Level => 1 + state.experience / ExperiencePerLevel;
    public int Experience => state.experience;
    public int HouseProfit => state.houseProfit;
    internal bool NeedsRules(string table) => state.acknowledgedTableRules == null || !state.acknowledgedTableRules.Contains(table);

    internal void AcknowledgeRules(string table)
    {
        if (!NeedsRules(table)) return;
        if (state.acknowledgedTableRules == null) state.acknowledgedTableRules = new List<string>();
        state.acknowledgedTableRules.Add(table);
        Save();
    }

    public int VisitorIndex => state.visitor;
    internal static string PatronName(int i) => Patrons[i].Name;
    internal static string PatronTrait(int i) => Patrons[i].Trait;
    internal static int PatronCount => Patrons.Length;
    internal bool MirrorOccupied { get; set; }
    internal int SeatedPatron { get; private set; } = -1;
    internal string SeatedTable { get; private set; }
    internal void SeatPatron(string table, int patron)
    {
        SeatedTable = table;
        SeatedPatron = Tracks(table) ? VisitorIndex : patron;
    }

    internal string SeatName(string table) => Tracks(table) ? VisitorName :
        SeatedTable == table && SeatedPatron >= 0 ? Patrons[SeatedPatron].Name : null;
    internal CasinoCharacterArt.Look SeatLook => SeatedPatron >= 0 ? CasinoCharacterArt.PatronLook(SeatedPatron) : VisitorLook;
    internal bool Tracks(string table) => WishActive && WishTable == table;
    internal bool HasRareWishAt(string table) => Tracks(table) && WantsSignature;
    internal string TrackedLabel => CasinoLanguage.T("Wish guest") + " / " + CasinoLanguage.T(VisitorName);
    internal CasinoCharacterArt.Look VisitorLook => CasinoCharacterArt.PatronLook(VisitorIndex);
    internal string FavouriteTable(int index)
    {
        return Tables[PreferredTableIndex(index)].Id;
    }

    int PreferredTableIndex(int index)
    {
        var guest = Patrons[index];
        int choice = guest.Personality == Disposition.Collector
            ? (guest.Favourite + state.fulfilled[index] % WishTableCount) % WishTableCount : guest.Favourite;
        return Tables[choice].Id == "table.vip" ? FindTable("table.poker") : choice;
    }

    // The first stop and dwell time distinguish a brief cautious visit from a long gambling session.
    internal string FirstStop(int index, System.Random random)
    {
        switch (Patrons[index].Personality)
        {
            case Disposition.Cautious: return "table.baccarat";
            case Disposition.Compulsive: return random.Next(2) == 0 ? "table.sicbo" : "table.slots";
            case Disposition.Generous: return "table.duckrace";
            case Disposition.Superstitious: return "table.roulette";
            case Disposition.Collector:
                string pick = Tables[random.Next(Tables.Length)].Id;
                return pick == "table.vip" ? NeonShuttleGame.AnchorId : pick;
            default: return "table.poker";
        }
    }

    internal float VisitSeconds(int index, System.Random random)
    {
        return (Patrons[index].Personality == Disposition.Compulsive ? 16 :
            Patrons[index].Personality == Disposition.Cautious ? 4 : 8) + random.Next(5);
    }

    private Patron Current => Patrons[VisitorIndex];
    public int VisitorSuccesses => state.fulfilled[VisitorIndex];
    public string VisitorName => Current.Name;
    public string TraitName => Current.Trait;
    public string TraitDescription => Current.Detail;
    public int TrustNeeded => Math.Max(1, Current.Threshold - Run.TrustBonus);
    public bool VisitorBelieves => VisitorSuccesses >= TrustNeeded;
    public bool WishActive => state.wishActive;

    private int WishTableIndex => WishActive && state.wishTableOverride == NeonShuttleGame.AnchorId
        ? FindTable(NeonShuttleGame.AnchorId) : PreferredTableIndex(VisitorIndex);

    private bool WantsSignature
    {
        get
        {
            switch (Current.Personality)
            {
                case Disposition.Cautious: return VisitorBelieves && VisitorSuccesses % 2 == 1;
                case Disposition.Compulsive: return VisitorSuccesses % 2 == 0;
                case Disposition.Generous: return false;
                case Disposition.Superstitious: return true;
                case Disposition.Collector: return true;
                default: return VisitorBelieves;
            }
        }
    }

    public string WishTable => Tables[WishTableIndex].Id;
    public string WishTableName => Tables[WishTableIndex].Name;
    internal string NeonShuttleWishAction => WantsSignature
        ? Tables[FindTable(NeonShuttleGame.AnchorId)].Signature : "Finish with a net chip gain";
    public string WishAction => WishTable == NeonShuttleGame.AnchorId ? NeonShuttleWishAction
        : WantsSignature ? Tables[WishTableIndex].Signature : "Guest win";
    internal string WishTier => WantsSignature ? Local("稀有愿望", "Rare wish") : Local("普通愿望", "Ordinary wish");
    public string WishTitle
    {
        get
        {
            if (WishTable == NeonShuttleGame.AnchorId)
                return WantsSignature ? "I want to cash out at 3× or higher." : "I want to finish the ride with more chips.";
            if (!WantsSignature)
            {
                if (Current.Personality == Disposition.Generous) return "Just a little more than I came in with.";
                return "One winning hand would do. Can you arrange that?";
            }
            switch (WishTableIndex)
            {
                case 0:
                case 5: return "A royal flush. All five cards, same suit.";
                case 1: return "An ace and a ten on the opening deal.";
                case 2: return "Let the ball land on seventeen.";
                case 3: return "Give me a natural nine on the first two cards.";
                default: return "Three sixes together. I want to see every pip.";
            }
        }
    }

    public int Offering
    {
        get
        {
            if (!VisitorBelieves) return Math.Min(30, Current.FirstCoins * 10);
            int visits = Math.Min(10, VisitorSuccesses - TrustNeeded);
            if (WantsSignature) return Math.Min(1000, 500 + visits * 50 +
                (Current.Personality == Disposition.HighRoller ? 150 : 0));
            return Math.Min(300, (100 + 20 * visits) * (Current.Personality == Disposition.Generous ? 2 : 1));
        }
    }

    private Contract CurrentMission => Contracts[state.contract];
    public bool MissionActive => state.missionActive;
    public int MissionProgress => Mathf.Clamp(state.progress, 0, MissionGoal);
    public int MissionGoal => CurrentMission.Goal;
    public int MissionReward => AdjustedPay(CurrentMission);
    public int MissionXP => CurrentMission.Experience;
    public int MissionPenalty => CurrentMission.Penalty;
    public float MissionSeconds => MissionActive ? state.seconds : CurrentMission.Duration + Run.ContractSeconds;
    public string MissionTitle => CurrentMission.Title;
    public string MissionDescription => CurrentMission.Brief;
    public string MissionReport => state.missionReport;
    public string LastResult => state.result;
    public float RoundDelay => Mathf.Max(0.8f, 3.2f / (1f + (Level - 1) * 0.2f));
    public float Cooldown => state.cooldown;

    public void AcceptWish() => TryAcceptWish(null);

    internal bool TryAcceptNeonShuttleWish() => TryAcceptWish(NeonShuttleGame.AnchorId);

    bool TryAcceptWish(string tableOverride)
    {
        if (WishActive) return false;
        state.wishTableOverride = tableOverride;
        state.wishActive = true;
        state.credits += Offering;
        Save();
        return true;
    }

    public void NextVisitor()
    {
        if (WishActive) return;
        AdvanceVisitor();
        Save();
    }

    private void AdvanceVisitor()
    {
        MirrorOccupied = false;
        state.visitor = (VisitorIndex + 1) % Patrons.Length;
    }

    internal void AcceptMission(int choice)
    {
        if (MissionActive || choice < 0 || choice >= 3) return;
        state.contract = BoardIndex(choice);
        AcceptMission();
    }

    int BoardIndex(int choice) => (state.contract + choice * 3) % Contracts.Length;
    internal string BoardTitle(int choice) => Contracts[BoardIndex(choice)].Title;
    internal string BoardBrief(int choice) => Contracts[BoardIndex(choice)].Brief;
    internal int BoardGoal(int choice) => Contracts[BoardIndex(choice)].Goal;
    internal int BoardSeconds(int choice) => Contracts[BoardIndex(choice)].Duration + Run.ContractSeconds;
    internal int BoardXP(int choice) => Contracts[BoardIndex(choice)].Experience;
    internal int BoardPay(int choice) => AdjustedPay(Contracts[BoardIndex(choice)]);
    internal int BoardPenalty(int choice) => Contracts[BoardIndex(choice)].Penalty;
    int AdjustedPay(Contract contract) => contract.Reward * (100 + Run.Value(UpgradeId.PerformanceBonus)) / 10;
    public void AcceptMission()
    {
        if (MissionActive) return;
        state.progress = 0;
        state.markedTables = 0;
        state.seconds = CurrentMission.Duration + Run.ContractSeconds;
        state.missionActive = true;
        Save();
    }

    public string TableName(string tableId)
    {
        int index = FindTable(tableId);
        return tableId == SlotMachineGame.AnchorId ? "Slot machine" : index >= 0 ? Tables[index].Name : "";
    }

    public string OutcomeName(string tableId, int mode)
    {
        int index = FindTable(tableId);
        if (index < 0 || mode < 0 || mode > 2) return "";
        if (mode == 0) return "House win";
        return mode == 1 ? "Guest win" : Tables[index].Signature;
    }

    public int HouseDelta(string tableId, int mode)
    {
        int index = FindTable(tableId);
        if (index < 0 || mode < 0 || mode > 2) return 0;
        int take = Tables[index].Take;
        if (mode == 0) return take;
        return mode == 1 ? -take / 2 : -take * 2;
    }

    private static int FindTable(string id)
    {
        for (int i = 0; i < Tables.Length; i++)
            if (Tables[i].Id == id) return i;
        return -1;
    }

    public bool PlayTable(string tableId, int mode)
    {
        int tableIndex = FindTable(tableId);
        if (tableIndex < 0 || mode < 0 || mode > 2 || Cooldown > 0f || Run.HasOffer ||
            tableId == "table.baccarat" || tableId == RouletteGame.AnchorId || tableId == DiceTerminal.AnchorId || tableId == DuckRaceGame.AnchorId ||
            tableId == PinballGame.AnchorId || tableId == BlackjackGame.AnchorId || tableId == NeonShuttleGame.AnchorId ||
            RouletteSpinsCompleted > 0) return false;

        int delta = HouseDelta(tableId, mode);
        state.cooldown = RoundDelay;
        state.result = Tables[tableIndex].Name + " / " + OutcomeName(tableId, mode)
            + " / House " + delta.ToString("+0;-0;0") + " cr.";
        CompleteRound(tableIndex, mode, delta, targetWon: mode > 0, signature: mode == 2);
        return true;
    }

    readonly HashSet<string> recordedTableRounds;
    internal bool HasRecordedRound(string roundId) => recordedTableRounds.Contains(roundId);

    internal bool HasSettledTable(string id)
    {
        string prefix = id == BlackjackGame.AnchorId ? "blackjack-" : id + "-";
        return state.settledRounds.Exists(round => round != null && round.StartsWith(prefix, StringComparison.Ordinal));
    }

    internal DiceTableGame LoadDice()
    {
        var game = new DiceTableGame();
        if (!string.IsNullOrEmpty(state.diceState)) JsonUtility.FromJsonOverwrite(state.diceState, game);
        if(!string.IsNullOrEmpty(state.diceState)&&!state.diceState.Contains("initialCash"))game.initialCash=(int[])game.cash.Clone();
        if(DiceTestKit && (game.settled||game.round==0||game.betting))game.GrantTestKit();
        return game;
    }

    internal bool DiceTestKit { get; private set; } = true;
    internal bool OwnsDice(int type) => type >= 0 && type < DiceTableGame.Price.Count &&
        (DiceTestKit || type == 0 || (state.diceOwned & (1 << type)) != 0);

    internal bool BuyDice(int type)
    {
        if (type <= 0 || type >= DiceTableGame.Price.Count || OwnsDice(type)) return false;
        int price = DiceTableGame.Price[type];
        if (Credits < price) return false;
        state.credits -= price;
        state.diceOwned |= 1 << type;
        Save();
        return true;
    }

    internal void CheckpointDice(DiceTableGame game)
    {
        state.diceState = JsonUtility.ToJson(game);
        Save();
    }

    internal bool RecordDiceRound(DiceTableGame game)
    {
        if (!game.settled || Run.HasOffer || RouletteSpinsCompleted > 0 ||
            string.IsNullOrEmpty(game.roundId) || !recordedTableRounds.Add(game.roundId)) return false;

        state.settledRounds.Add(game.roundId);
        state.diceState = JsonUtility.ToJson(game);
        state.result = "Three-Dice Table / actual house net " + game.net.ToString("+0;-0;0") + " chips.";
        if (game.failed)
        {
            state.receipt = NewRecord(DiceTerminal.AnchorId, game.net);
            state.houseProfit += game.net;
            state.receptions.RemoveAll(r=>r.table==DiceTerminal.AnchorId);
            if (Run.active) ApplyRunStrike();
            Save();
        }
        else
        {
            bool signature = game.Triple && game.Total == 18;
            bool guestWon = game.AnyGuestWon;
            int mode = signature ? 2 : guestWon ? 1 : 0;
            CompleteRound(FindTable(DiceTerminal.AnchorId), mode, game.net,
                game.GuestWon(0) || (game.stakes[0] > 0 && WantsSignature && signature), signature, baseCredits: 0,
                houseWon: !guestWon, endReception: game.ReceptionEnded);
        }
        return true;
    }

    public bool RecordPokerHand(string handId, string tableId, int houseNet, bool guestWon, bool targetWon, bool signature, bool guestLeft = false)
    {
        if (tableId != "table.poker" && tableId != "table.vip") return false;
        return RecordSettledRound(handId, tableId, houseNet, guestWon, targetWon, signature, endReception:guestLeft);
    }

    public bool RecordRouletteSpin(string roundId, int houseNet, bool guestWon, int number, bool guestLeft = false,
        bool targetPlayed = false, bool targetWon = false)
    {
        if (number < 0 || number >= RouletteGame.PocketCount) return false;
        bool signature = number == 17;
        return RecordSettledRound(roundId, RouletteGame.AnchorId, houseNet, guestWon,
            targetWon || (targetPlayed && WantsSignature && signature), signature, rouletteSpin: true, endReception: guestLeft);
    }

    internal bool RecordDuckRace(string roundId, DuckRaceGame race)
    {
        if (race.Phase != DuckRacePhase.Settled) return false;
        int houseNet = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, race.HouseNetChips));
        bool guestWon = race.Bets.Any(bet => bet.DuckNumber == race.WinningDuckNumber);
        return RecordSettledRound(roundId, DuckRaceGame.AnchorId, houseNet, guestWon,
            targetWon: false, signature: false);
    }

    internal bool RecordBlackjackRound(string roundId, BlackjackGame game, string wishGuestId)
    {
        if (game.Phase != BlackjackPhase.Settled) return false;

        bool guestWon = game.SeatSettlements.Any(result => result.ChipDelta > 0);
        bool signature = game.Settlements.Any(result => result.Outcome == BlackjackOutcome.NaturalWin);
        bool houseWon = !guestWon && game.SeatSettlements.Any(result => result.ChipDelta < 0);
        var target = game.SeatSettlements.FirstOrDefault(result => result.GuestId == wishGuestId);
        bool targetSignature = game.Settlements.Any(result => result.GuestId == wishGuestId && result.Outcome == BlackjackOutcome.NaturalWin);
        int houseNet = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, game.HouseNetChips));
        return RecordSettledRound(roundId, BlackjackGame.AnchorId, houseNet, guestWon,
            targetWon: target != null && target.ChipDelta > 0, signature: signature,
            houseWon: houseWon, targetSignature: targetSignature);
    }

    internal bool RecordPinball(string roundId, PinballGame game)
    {
        if (game.Phase != PinballPhase.Settled) return false;
        int houseNet = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, game.HouseNetChips));
        bool guestWon = game.Bets.Any(bet => bet.Region == game.LandedRegion);
        return RecordSettledRound(roundId, PinballGame.AnchorId, houseNet, guestWon,
            targetWon: false, signature: false);
    }

    internal bool RecordNeonShuttle(string roundId, NeonShuttleGame game, string wishGuestId = null)
    {
        if (game.Phase != NeonShuttlePhase.Completed && game.Phase != NeonShuttlePhase.Failed) return false;

        bool guestWon = game.Results.Any(result => result.CashOutGateNumber.HasValue);
        bool signature = game.Results.Any(IsNeonShuttleSignature);
        var target = game.Results.FirstOrDefault(result => result.GuestId == wishGuestId);
        bool targetSignature = IsNeonShuttleSignature(target);
        bool targetWon = HasRareWishAt(NeonShuttleGame.AnchorId) ? targetSignature : target?.NetChips > 0;
        return RecordSettledRound(roundId, NeonShuttleGame.AnchorId, (int)game.HouseNetChips, guestWon,
            targetWon: targetWon, signature: signature, targetSignature: targetSignature);
    }

    static bool IsNeonShuttleSignature(NeonShuttleGuestResult result) =>
        result?.CashOutGateNumber is int gate && NeonShuttleGame.GetCashOutMultiplier(gate) >= 3m;

    readonly System.Random leverRandom = new System.Random();
    internal SlotLever Lever => state.lever ??= new SlotLever();

    internal bool PullLever()
    {
        if (IsPractice || state.endingStarted || Run.HasOffer || Credits > int.MaxValue - SlotLever.Prize
            || !Lever.Pull(leverRandom)) return false;
        Save();
        return true;
    }

    internal void TickLever(float dt)
    {
        if (!Lever.Busy || Run.HasOffer) return;
        int stopped = Lever.Stopped;
        int prize = Lever.Tick(dt);
        if (Lever.Stopped == stopped) return;
        CasinoSfx.Play(CasinoCue.Switch, .54f);
        if (prize > 0)
        {
            state.credits = (int)Math.Min(int.MaxValue, (long)Credits + prize);
            CasinoSfx.Play(CasinoCue.QteSuccess, .8f);
        }
        // Commit the stopped reels and the prize together, even when a frame skips past the stop.
        if (!Lever.spinning) Save();
    }

    void RecordSlotSpin(SlotMachineSpin spin)
    {
        if (state.slotCycleSpins < SlotCycleLength)
        {
            state.slotCycleSpins++;
            state.slotCycleNet += spin.HouseNetChips;
        }
        state.houseProfit += spin.HouseNetChips;
        if (MissionActive && CurrentMission.Kind == Objective.NetProfit)
            ApplyNetProfitProgress(spin.HouseNetChips);
    }

    internal SlotMachineSkillTuning SlotSkillTuning(SlotMachineSkill skill) => slotSkillSettings.For(skill);

    internal bool CanActivateSlotSkill(SlotMachineSkill skill)
    {
        var tuning = SlotSkillTuning(skill);
        return !Run.HasOffer && Credits >= tuning.credits && SlotMachine.CanActivate(skill, tuning);
    }

    internal bool TryActivateSlotSkill(SlotMachineSkill skill)
    {
        var tuning = SlotSkillTuning(skill);
        if (Run.HasOffer || Credits < tuning.credits || !SlotMachine.TryActivate(skill, tuning)) return false;

        state.credits -= tuning.credits;
        Save();
        return true;
    }

    bool RecordSettledRound(string roundId, string tableId, int houseNet, bool guestWon, bool targetWon, bool signature,
        bool rouletteSpin = false, bool endReception=false, bool? houseWon = null, bool? targetSignature = null)
    {
        int index = FindTable(tableId);
        if (Run.HasOffer || (!rouletteSpin && RouletteSpinsCompleted > 0) ||
            string.IsNullOrEmpty(roundId) || index < 0 || !recordedTableRounds.Add(roundId)) return false;

        state.settledRounds.Add(roundId);
        int mode = guestWon ? (signature ? 2 : 1) : 0;
        state.result = Tables[index].Name + " / actual house net " + houseNet.ToString("+0;-0;0") + " chips.";
        CompleteRound(index, mode, houseNet, targetWon, signature, rouletteSpin,
            endReception:endReception, houseWon: houseWon, targetSignature: targetSignature);
        return true;
    }

    void CompleteRound(int tableIndex, int mode, int houseNet, bool targetWon, bool signature,
        bool rouletteSpin = false, bool endReception=false, int baseCredits = 0, bool? houseWon = null, bool? targetSignature = null)
    {
        BeginRunIfNeeded();
        var receipt = NewRecord(Tables[tableIndex].Id, houseNet);
        int creditsBefore = Credits;
        state.houseProfit += houseNet;
        state.credits += baseCredits;
        string tableId = Tables[tableIndex].Id;
        bool fulfilled = WishActive && tableId == WishTable && targetWon && (!WantsSignature || (targetSignature ?? signature));
        if (fulfilled)
        {
            if (tableId == NeonShuttleGame.AnchorId) receipt.wishAction = WishAction;
            bool trusted = VisitorBelieves;
            state.fulfilled[VisitorIndex]++;
            state.result += " " + VisitorName + "'s wish fulfilled.";
            if (!trusted && VisitorBelieves) state.result += " " + VisitorName + " now believes.";
            receipt.wish = VisitorName;
            receipt.trust = VisitorSuccesses;
            receipt.threshold = TrustNeeded;
            receipt.nextOffering = Offering;
            state.wishActive = false;
            state.wishTableOverride = null;
            AdvanceVisitor();
            state.credits += Run.Value(UpgradeId.MirrorTip);
        }

        bool hadMission = MissionActive;
        if (hadMission) RecordMissionRound(tableIndex, houseWon ?? mode == 0, mode == 2, houseNet, fulfilled);
        FinalizeMissionProgress(receipt, hadMission);
        bool inspected = roundInspected;
        roundInspected = false;
        long earned = Credits - (long)creditsBefore;
        receipt.player = earned;
        state.receipt = receipt;
        bool completedContract = hadMission && !MissionActive;
        var reception = state.receptions.Find(r => r.table == tableId);
        if (reception == null)
        {
            reception = new TableReception { table = tableId };
            state.receptions.Add(reception);
        }
        reception.inspected |= inspected;
        reception.hadLoss |= houseNet < 0;
        reception.net += houseNet;
        reception.earned += earned;
        reception.wish |= fulfilled;
        reception.contract |= completedContract;
        if (fulfilled) reception.wishReceipt = receipt;
        if (completedContract) reception.missionReceipt = receipt;
        if (rouletteSpin) state.roulette.spins = (state.roulette.spins + 1) % RouletteGame.SpinsPerRound;
        bool multiRound = rouletteSpin || tableId == DiceTerminal.AnchorId || tableId == "table.poker" || tableId == "table.vip";
        if (rouletteSpin ? RouletteSpinsCompleted != 0 : multiRound && !endReception && reception.net < ReceptionProfitGoal)
        {
            Save();
            return;
        }

        long bonusBasis = reception.net;
        earned = reception.earned;
        fulfilled = reception.wish;
        completedContract = reception.contract;
        state.receptions.Remove(reception);
        if (rouletteSpin) state.roulette = new RouletteSeries();

        var wishReceipt = reception.wishReceipt;
        if (wishReceipt != null)
        {
            receipt.wish = wishReceipt.wish;
            receipt.wishAction = wishReceipt.wishAction;
            receipt.trust = wishReceipt.trust;
            receipt.threshold = wishReceipt.threshold;
            receipt.nextOffering = wishReceipt.nextOffering;
        }
        var missionReceipt = reception.missionReceipt;
        if (missionReceipt != null)
        {
            receipt.contract = missionReceipt.contract;
            receipt.goal = missionReceipt.goal;
            receipt.progress = missionReceipt.progress;
            receipt.startProgress = missionReceipt.startProgress;
            receipt.paid = missionReceipt.paid;
            receipt.xp = missionReceipt.xp;
        }
        receipt.house = bonusBasis;
        receipt.player = earned;

        PayRound(receipt, reception.inspected, reception.hadLoss);
        Run.RegisterSuccess(fulfilled, completedContract);
        Save();
    }

    public bool SpendCredits(int amount)
    {
        if (amount <= 0 || Credits < amount) return false;
        state.credits -= amount;
        Save();
        return true;
    }

    private void RecordMissionRound(int tableIndex, bool houseWon, bool signature, int delta, bool fulfilledWish)
    {
        switch (CurrentMission.Kind)
        {
            case Objective.NetProfit: ApplyNetProfitProgress(delta); return;
            case Objective.RouletteProfit:
                if (Tables[tableIndex].Id == "table.roulette") state.progress += delta;
                break;
            case Objective.MirrorWishes:
                if (fulfilledWish) state.progress++;
                break;
            case Objective.HouseStreak: state.progress = houseWon ? state.progress + 1 : 0; break;
            case Objective.CleanRound:
                if (!roundInspected && IsMonitored(Tables[tableIndex].Id)) state.progress++;
                break;
            case Objective.ArcadeProfit:
                if (delta <= 0 || (Tables[tableIndex].Id != DuckRaceGame.AnchorId && Tables[tableIndex].Id != PinballGame.AnchorId)) break;
                goto case Objective.Coverage;
            case Objective.Coverage:
            case Objective.LuckyGuests:
                if (CurrentMission.Kind == Objective.LuckyGuests && !signature) break;
                int bit = 1 << tableIndex;
                if ((state.markedTables & bit) == 0)
                {
                    state.markedTables |= bit;
                    state.progress++;
                }
                break;
        }
        if (state.progress >= MissionGoal) FinishMission(true);
    }

    void ApplyNetProfitProgress(int delta)
    {
        state.progress += delta;
        if (state.progress >= MissionGoal) FinishMission(true);
    }

    private void FinishMission(bool success)
    {
        string title = MissionTitle;
        if (success)
        {
            int oldLevel = Level;
            int reward = MissionReward;
            state.credits += reward;
            state.experience += MissionXP;
            state.missionReport = title + " complete. +" + reward + " cr / +" + MissionXP + " XP.";
            if (Level > oldLevel) state.missionReport += " Link upgraded to level " + Level + ".";
        }
        else
        {
            state.credits -= MissionPenalty;
            state.missionReport = title + " expired. -" + MissionPenalty + " cr.";
        }

        state.missionActive = false;
        state.seconds = 0;
        state.progress = 0;
        state.markedTables = 0;
        state.contract = (state.contract + 1) % Contracts.Length;
    }

    /// <summary>Advance only by elapsed active play time. No wall-clock penalty between sessions.</summary>
    public void Tick(float dt, bool choosingDestination = false)
    {
        if (dt <= 0 || float.IsInfinity(dt) || float.IsNaN(dt)) return;
        bool playing = !Run.HasOffer && !choosingDestination;
        bool hadCooldown = Cooldown > 0f;
        if (!playing && !hadCooldown) return;

        bool hadMission = MissionActive;
        state.cooldown = Mathf.Max(0f, Cooldown - dt);
        if (playing)
        {
            // Split a frame at the contract deadline so later spins only affect the house ledger.
            float contractTime = hadMission ? Mathf.Clamp(state.seconds, 0f, dt) : dt;
            AdvanceSlotMachine(contractTime);
            if (MissionActive)
            {
                state.seconds = Mathf.Max(0f, state.seconds - dt);
                if (state.seconds <= 0f) FinishMission(false);
            }
            if (contractTime < dt) AdvanceSlotMachine(dt - contractTime);
        }

        unsavedSeconds += dt;
        if (unsavedSeconds >= 3 || (hadMission && !MissionActive) ||
            (hadCooldown && !MissionActive && Cooldown <= 0f)) Save();
    }

    void AdvanceSlotMachine(float dt)
    {
        foreach (var spin in SlotMachine.Tick(dt)) RecordSlotSpin(spin);
    }

    private static Ledger LoadLedger(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            var candidate = JsonUtility.FromJson<Ledger>(File.ReadAllText(file));
            if (candidate == null || candidate.version != 1 || candidate.fulfilled == null
                || candidate.fulfilled.Length != Patrons.Length || candidate.visitor < 0
                || candidate.visitor >= Patrons.Length || candidate.contract < 0
                || candidate.contract >= Contracts.Length || candidate.experience < 0
                || Array.Exists(candidate.fulfilled, count => count < 0)) return null;
            return candidate;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
    }

    public void Save() => WriteSave(createOnly: false);

    bool WriteSave(bool createOnly)
    {
        if (IsPractice) return true;
        // A separate staging file keeps readers and other running instances from seeing a partial ledger.
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            state.slotMachine = SlotMachine.Capture();
            File.WriteAllText(pending, JsonUtility.ToJson(state));
            if (!createOnly && File.Exists(path)) File.Replace(pending, path, path + ".bak");
            else File.Move(pending, path);
            unsavedSeconds = 0;
            SaveWarning = "";
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException
            || error is PlatformNotSupportedException)
        {
            if (SaveWarning.Length == 0) Debug.LogWarning("Casino save: " + error.Message);
            SaveWarning = "Progress could not be saved.";
            unsavedSeconds = 0;
            return false;
        }
        finally
        {
            if (File.Exists(pending))
            {
                try { File.Delete(pending); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
