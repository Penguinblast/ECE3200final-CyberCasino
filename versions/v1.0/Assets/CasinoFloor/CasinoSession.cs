using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The shared ledger for the mirror, table terminals and executive desk.</summary>
public sealed class CasinoSession
{
    public const int ExperiencePerLevel = 3;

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
        new Table("sicbo", "三骰收钱桌", "Triple six", 15),
        new Table("vip", "VIP Poker", "Royal flush", 20)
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
            "Always plays roulette. Leaves three extra credits for her lucky number once she believes.", 2, 2, 2),
        new Patron("Kit", Disposition.Collector, "Collector",
            "Moves to a different table after every fulfilled wish and always requests its signature result.", 2, 2, 0),
        new Patron("Vale", Disposition.HighRoller, "High roller",
            "Returns to VIP Poker. Once convinced, pays six more credits per visit for a royal flush.", 2, 3, 5)
    };

    private enum Objective { NetProfit, Coverage, LuckyGuests, MirrorWishes, RouletteProfit, HouseStreak }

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
        new Contract(Objective.HouseStreak, "Protect the margin", "Post three consecutive house wins. A guest payout breaks the streak.", 3, 65, 32, 4, 14)
    };

    [Serializable]
    private sealed class Ledger
    {
        public string diceState="",diceRound="";public int diceOwned=1;
        public int version = 1;
        public int credits = 12;
        public int experience;
        public int houseProfit;
        public int visitor;
        public int[] fulfilled = new int[Patrons.Length];
        public bool wishActive;
        public int contract;
        public bool missionActive;
        public float seconds;
        public int progress;
        public int markedTables;
        public float cooldown;
        public string result = "";
        public string missionReport = "";
    }

    private Ledger state;
    private readonly string path;
    private float unsavedSeconds;
    public string SaveWarning { get; private set; } = "";

    public CasinoSession() : this(Path.Combine(Application.persistentDataPath, "casino-hacker-v1.json")) { }

    public CasinoSession(string savePath)
    {
        if (string.IsNullOrEmpty(savePath)) throw new ArgumentException("A save file path is required.", nameof(savePath));
        path = Path.GetFullPath(savePath);
        state = LoadLedger(path) ?? LoadLedger(path + ".bak") ?? new Ledger();
    }

    public int Credits => state.credits;
    public int Level => 1 + state.experience / ExperiencePerLevel;
    public int Experience => state.experience;
    public int HouseProfit => state.houseProfit;
    public int VisitorIndex => state.visitor;
    private Patron Current => Patrons[VisitorIndex];
    public int VisitorSuccesses => state.fulfilled[VisitorIndex];
    public string VisitorName => Current.Name;
    public string TraitName => Current.Trait;
    public string TraitDescription => Current.Detail;
    public int TrustNeeded => Current.Threshold;
    public bool VisitorBelieves => VisitorSuccesses >= TrustNeeded;
    public bool WishActive => state.wishActive;

    private int WishTableIndex => Current.Personality == Disposition.Collector
        ? (Current.Favourite + VisitorSuccesses % Tables.Length) % Tables.Length : Current.Favourite;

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
    public string WishAction => WantsSignature ? Tables[WishTableIndex].Signature : "Guest win";
    public string WishTitle
    {
        get
        {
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
            if (!VisitorBelieves) return Current.FirstCoins;
            int trustedVisits = VisitorSuccesses - TrustNeeded;
            int coins = Current.FirstCoins + 4 + trustedVisits * 2;
            switch (Current.Personality)
            {
                case Disposition.Generous: return coins * 2;
                case Disposition.Superstitious: return coins + 3;
                case Disposition.HighRoller: return coins + trustedVisits * 4;
                default: return coins;
            }
        }
    }

    private Contract CurrentMission => Contracts[state.contract];
    public bool MissionActive => state.missionActive;
    public int MissionProgress => Mathf.Clamp(state.progress, 0, MissionGoal);
    public int MissionGoal => CurrentMission.Goal;
    public int MissionReward => CurrentMission.Reward;
    public int MissionXP => CurrentMission.Experience;
    public int MissionPenalty => CurrentMission.Penalty;
    public float MissionSeconds => MissionActive ? state.seconds : CurrentMission.Duration;
    public string MissionTitle => CurrentMission.Title;
    public string MissionDescription => CurrentMission.Brief;
    public string MissionReport => state.missionReport;
    public string LastResult => state.result;
    public float RoundDelay => Mathf.Max(0.8f, 3.2f / (1f + (Level - 1) * 0.2f));
    public float Cooldown => state.cooldown;

    public void AcceptWish()
    {
        if (WishActive) return;
        state.wishActive = true;
        state.credits += Offering;
        Save();
    }

    public void NextVisitor()
    {
        if (WishActive) return;
        AdvanceVisitor();
        Save();
    }

    private void AdvanceVisitor()
    {
        state.visitor = (VisitorIndex + 1) % Patrons.Length;
    }

    public void AcceptMission()
    {
        if (MissionActive) return;
        state.progress = 0;
        state.markedTables = 0;
        state.seconds = CurrentMission.Duration;
        state.missionActive = true;
        Save();
    }

    public string TableName(string tableId)
    {
        int index = FindTable(tableId);
        return index >= 0 ? Tables[index].Name : "";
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
        if (tableIndex < 0 || mode < 0 || mode > 2 || Cooldown > 0f) return false;

        int delta = HouseDelta(tableId, mode);
        state.houseProfit += delta;
        state.cooldown = RoundDelay;
        state.result = Tables[tableIndex].Name + " / " + OutcomeName(tableId, mode)
            + " / House " + delta.ToString("+0;-0;0") + " cr.";
        bool fulfilledWish = WishActive && tableId == WishTable && mode > 0 && (!WantsSignature || mode == 2);
        if (fulfilledWish)
        {
            bool trustedBefore = VisitorBelieves;
            state.fulfilled[VisitorIndex]++;
            state.result += " " + VisitorName + "'s wish fulfilled.";
            if (!trustedBefore && VisitorBelieves) state.result += " " + VisitorName + " now believes.";
            state.wishActive = false;
            AdvanceVisitor();
        }

        if (MissionActive) RecordMissionRound(tableIndex, mode, delta, fulfilledWish);
        Save();
        return true;
    }

    readonly HashSet<string> recordedPokerHands=new HashSet<string>();
    // Poker uses actual settled house net, not the fixed reward from the older remote-operation demo.
    public bool RecordPokerHand(string handId,string tableId,int houseNet,bool guestWon,bool targetWon,bool signature)
    {
        int index=FindTable(tableId);
        if(string.IsNullOrEmpty(handId)||index<0||(tableId!="table.poker"&&tableId!="table.vip")||!recordedPokerHands.Add(handId))return false;
        state.houseProfit+=houseNet;
        int mode=signature?2:guestWon?1:0;
        state.result=Tables[index].Name+" / actual house net "+houseNet.ToString("+0;-0;0")+" chips.";
        bool fulfilled=WishActive&&tableId==WishTable&&targetWon&&(!WantsSignature||signature);
        if(fulfilled){bool trusted=VisitorBelieves;state.fulfilled[VisitorIndex]++;state.result+=" "+VisitorName+"'s wish fulfilled.";if(!trusted&&VisitorBelieves)state.result+=" Trust gained.";state.wishActive=false;AdvanceVisitor();}
        if(MissionActive)RecordMissionRound(index,mode,houseNet,fulfilled);
        Save();return true;
    }

    public string DiceState => state.diceState;
    public bool OwnsDice(int type)=>type>=0&&type<=4&&(state.diceOwned&(1<<type))!=0;
    public bool BuyDice(int type){int[] prices={0,6,10,15,12};if(type<1||type>4||OwnsDice(type)||Credits<prices[type])return false;state.credits-=prices[type];state.diceOwned|=1<<type;Save();return true;}
    public void CheckpointDice(string json){state.diceState=json;Save();}
    public bool SettleDice(string id,string json,int net,bool caught){if(string.IsNullOrEmpty(id)||state.diceRound==id)return false;state.diceRound=id;state.diceState=json;state.houseProfit+=net;state.credits+=caught?0:Math.Max(1,Math.Max(0,net)/10);Save();return true;}

    public bool SpendCredits(int amount)
    {
        if (amount <= 0 || Credits < amount) return false;
        state.credits -= amount;
        Save();
        return true;
    }

    private void RecordMissionRound(int tableIndex, int mode, int delta, bool fulfilledWish)
    {
        switch (CurrentMission.Kind)
        {
            case Objective.NetProfit: state.progress += delta; break;
            case Objective.RouletteProfit:
                if (Tables[tableIndex].Id == "table.roulette") state.progress += delta;
                break;
            case Objective.MirrorWishes:
                if (fulfilledWish) state.progress++;
                break;
            case Objective.HouseStreak: state.progress = mode == 0 ? state.progress + 1 : 0; break;
            case Objective.Coverage:
            case Objective.LuckyGuests:
                if (CurrentMission.Kind == Objective.LuckyGuests && mode != 2) break;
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

    private void FinishMission(bool success)
    {
        string title = MissionTitle;
        if (success)
        {
            int oldLevel = Level;
            state.credits += MissionReward;
            state.experience += MissionXP;
            state.missionReport = title + " complete. +" + MissionReward + " cr / +" + MissionXP + " XP.";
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
    public void Tick(float dt)
    {
        if (dt <= 0 || float.IsInfinity(dt) || float.IsNaN(dt)) return;
        if (!MissionActive && Cooldown <= 0f) return;
        state.cooldown = Mathf.Max(0f, Cooldown - dt);
        if (MissionActive)
        {
            state.seconds = Mathf.Max(0f, state.seconds - dt);
            if (state.seconds <= 0f)
            {
                FinishMission(false);
                Save();
                return;
            }
        }
        unsavedSeconds += dt;
        if (unsavedSeconds >= 3 || (!MissionActive && Cooldown <= 0f)) Save();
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

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string pending = path + ".tmp";
            File.WriteAllText(pending, JsonUtility.ToJson(state));
            if (File.Exists(path)) File.Replace(pending, path, path + ".bak");
            else File.Move(pending, path);
            unsavedSeconds = 0;
            SaveWarning = "";
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException
            || error is PlatformNotSupportedException)
        {
            if (SaveWarning.Length == 0) Debug.LogWarning("Casino save: " + error.Message);
            SaveWarning = "Progress could not be saved.";
            unsavedSeconds = 0;
        }
    }
}
