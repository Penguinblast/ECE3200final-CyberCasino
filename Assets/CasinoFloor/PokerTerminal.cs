using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using CyberCasino.Poker;
using DealerPrototype;
using UnityEngine;
using UnityEngine.EventSystems;
using static CasinoLanguage;

internal sealed class PokerTerminal
{
    const int PurgeCost = 4;
    static readonly string[] SeatIds = { "cautious-tycoon", "gambling-novice", "house-bot" };
    float delayExposure;
    string operationMessage = "";
    bool peekSelected, peekHoleSelected;
    int selectedTop = -1;
    readonly Transform host;
    readonly CasinoSession session;
    readonly Sprite[] portraits;
    readonly Dictionary<string, GuestTableSession> guestTables = new Dictionary<string, GuestTableSession>();
    readonly List<PokerTableReaction> reactions = new List<PokerTableReaction>();
    readonly PokerTableView view;
    GuestTableSession guests;
    GameObject input;
    CasinoAnchor table;
    DealerGame hand;
    string handId, settlement, wishGuest;
    int serial, dealSounds, targetSeat, eventNumber;
    int raisedAt = -1;
    float nextRender;
    bool needsRender;

    internal int PartnerSeat = -1;
    internal int EscortSeat = -1;
    internal bool IsOpen => view.gameObject.activeSelf;

    internal PokerTerminal(PokerTableView prefab, Transform host, CasinoSession session,
        Dictionary<string, CasinoAnchor> nodes, Action back)
    {
        this.host = host;
        this.session = session;
        portraits = new[] {
            nodes["npc.guest1"].GetComponent<SpriteRenderer>().sprite,
            nodes["npc.guest2"].GetComponent<SpriteRenderer>().sprite,
            nodes["npc.guard1"].GetComponent<SpriteRenderer>().sprite
        };
        // Prepare the canvas and fonts at lobby startup instead of blocking the first connection.
        view = UnityEngine.Object.Instantiate(prefab, host);
        view.SkillRequested += RequestOperation;
        view.LanguageChanged += Render;
        view.SetLobbyAction(back);
        view.SetNextHand(Prepare);
        view.gameObject.SetActive(false);
    }

    internal void Open(CasinoAnchor anchor)
    {
        Close();
        table = anchor;
        if (EventSystem.current == null)
        {
            input = new GameObject("Poker input", typeof(EventSystem), typeof(StandaloneInputModule));
            input.transform.SetParent(host, false);
        }
        view.gameObject.SetActive(true);
        Prepare();
    }

    internal void Close()
    {
        if (!IsOpen) return;
        view.gameObject.SetActive(false);
        if (input)
        {
            input.SetActive(false);
            UnityEngine.Object.Destroy(input);
        }
        if (guests.GetSnapshot().PendingInspection != null)
            ResolveInspection(confirmed: true);
        hand = null;
    }

    void Prepare()
    {
        if (!guestTables.TryGetValue(table.anchorId, out guests) ||
            guests.GetSnapshot().Failure != null)
        {
            guests = new GuestTableSession(table.anchorId);
            guestTables[table.anchorId] = guests;
        }

        hand = null;
        handId = table.anchorId + "-" + ++serial;
        settlement = "";
        wishGuest = session.WishActive && session.WishTable == table.anchorId ? session.VisitorName : "";
        raisedAt = -1;
        dealSounds = 0;
        targetSeat = wishGuest == "Dex" ? 1 : 0;
        delayExposure = 0; peekSelected = peekHoleSelected = false; selectedTop = -1; operationMessage = "Inspect the deck or deal the first card.";
        reactions.Clear();
        BeginHand();
        Render();
    }

    void RequestOperation(string id)
    {
        if (hand == null || !string.IsNullOrEmpty(settlement)) return;
        if (guests.GetSnapshot().PendingInspection != null)
        {
            if (id == "purge" && session.SpendCredits(PurgeCost)) ResolveInspection(false);
            else if (id == "abort") ResolveInspection(true);
            Render(); return;
        }
        if (hand.GetSnapshot().ActionRemaining > 0f) { operationMessage = "Wait for the current action to finish."; Render(); return; }
        if (id != "peek" && !id.StartsWith("top:")) peekSelected=false;
        if (id != "peekHole" && !id.StartsWith("hole:")) peekHoleSelected=false;
        if (!id.StartsWith("top:")) selectedTop=-1;
        if (id == "peek") { peekSelected = true; operationMessage = "Click one of the first three top cards to reveal it."; Render(); return; }
        if (id == "peekHole") { peekHoleSelected = true; operationMessage = "Click a hidden hole card to peek at it."; Render(); return; }
        var command = new Command();
        if (id.StartsWith("top:"))
        {
            int index; if (!int.TryParse(id.Substring(4), out index) || index < 0 || index >= 7) return;
            if (peekSelected) { command.Skill = Skill.PeekOne; command.Index = index; peekSelected = false; }
            else { if (selectedTop < 0) { selectedTop = index; operationMessage = "Select another of the first five positions to swap their order."; Render(); return; }
                command.Skill = Skill.SortTop; command.Order = new[] {0,1,2,3,4};
                if (selectedTop >= 5 || index >= 5) { selectedTop = -1; operationMessage = "Sorting is limited to the first five cards."; Render(); return; }
                command.Order[selectedTop] = index; command.Order[index] = selectedTop; selectedTop = -1; }
        }
        else if (id.StartsWith("hole:")) { var parts=id.Split(':'); command.Skill=peekHoleSelected?Skill.PeekHole:Skill.SwapHole; peekHoleSelected=false; command.Seat=int.Parse(parts[1]); command.Index=int.Parse(parts[2]); }
        else if (id.StartsWith("board:")) { command.Skill=Skill.SwapBoard; command.Index=int.Parse(id.Substring(6)); }
        else if (id == "deal") command.Skill=Skill.Deal;
        else if (id == "second") command.Skill=Skill.SecondDeal;
        else if (id == "bottom") command.Skill=Skill.BottomDeal;
        else if (id == "peek7") command.Skill=Skill.PeekSeven;
        else if (id == "bury") command.Skill=Skill.BuryTop;
        else if (id == "exchange") command.Skill=Skill.ExchangeEnds;
        else if (id == "distract") command.Skill=Skill.Distract;
        else if (id == "peek3") command.Skill=Skill.PeekThree;
        else if (id == "peekBottom") command.Skill=Skill.PeekBottom;
        else if (id == "cut") { command.Skill=Skill.Cut;command.Index=7; }
        else if (id == "continue") { AdvanceHand(); Render(); return; }
        else return;
        string error;
        operationMessage = hand.TryStartAction(command, out error) ? "Executing " + command.Skill : error;
        Render();
    }

    void ResolveInspection(bool confirmed)
    {
        var pending = guests.GetSnapshot().PendingInspection;
        if (pending == null) return;
        var verdict = guests.ResolveInspection(pending.Id, confirmed);
        if (hand != null && hand.Inspecting) hand.ResolveInspection(confirmed);
        if (confirmed) settlement = "FAILED: inspection confirmed tampering.";
        if (verdict.Reaction != null) QueueReaction(verdict.Reaction);
    }

    void BeginHand()
    {
        var people = guests.GetSnapshot().Guests;
        // Reserve players fill vacated or broke seats for the rest of this visit.
        var stacks = new[] { StackFor(people[0]), StackFor(people[1]), 1500 };
        hand = new DealerGame(unchecked(Environment.TickCount + serial), 2, stacks);
        hand.Event += OnDealerEvent;
    }

    void OnDealerEvent(GameEvent change)
    {
        if (change.Kind == "DealCompleted")
            view.PlaySound(PokerTableSound.Deal, handId + "-deal-" + ++dealSounds);
        if ((change.Kind == "CheatCompleted" || change.Kind == "Delay") && hand.Phase != Phase.Finished && hand.Phase != Phase.Failed)
        {
            delayExposure += change.Exposure;
            int risk = (int)delayExposure;
            if (risk > 0) {
                delayExposure -= risk;
                var observation = guests.ObserveAction(handId + "-action-" + ++eventNumber, SeatIds.Take(2).ToArray(), risk);
                foreach (var reaction in observation.Reactions) QueueReaction(reaction);
                if (observation.NewInspection != null) hand.RequestInspection();
            }
        }
        if(change.Kind == "DistractionCompleted") { guests.CalmObservers(8); operationMessage="Distraction complete: alertness -8."; }
        needsRender = true;
    }

    internal void Tick(float dt)
    {
        if (!IsOpen) return;
        if (hand != null && string.IsNullOrEmpty(settlement))
        {
            hand.Tick(dt);
            if (hand.Phase == Phase.Finished) FinishHand();
            else if (hand.Phase == Phase.Failed) settlement = "FAILED: inspection confirmed tampering.";
        }

        nextRender -= dt;
        if (needsRender || nextRender <= 0f) Render();
    }

    void AdvanceHand()
    {
        if (hand.GetSnapshot().ActionRemaining > 0f || hand.Inspecting) return;
        if (hand.Phase != Phase.Betting)
        {
            hand.TryStartAction(new Command { Skill = Skill.Deal }, out _);
            return;
        }
        if (hand.Bets.Complete)
        {
            hand.TryStartAction(new Command { Skill = Skill.Advance }, out _);
            return;
        }

        var context = hand.GetBetContext();
        int minimumBet = 20;
        if (hand.GetSnapshot().Board.Length == 0 && context.Seat < 2 && raisedAt < 0)
        {
            var recommendation = guests.GetBetDecisions(minimumBet)[context.Seat];
            int raise = Math.Min(recommendation.Amount, context.Stack + hand.Bets.Street[context.Seat]);
            if (recommendation.ShouldBet && context.CanRaise && raise >= context.MinimumRaiseTo)
            {
                raisedAt = context.Seat;
                hand.SubmitBet(new DealerPrototype.BetDecision(BetKind.RaiseTo, raise));
                needsRender = true;
                return;
            }
        }
        hand.SubmitBet(new DealerPrototype.BetDecision(BetKind.CheckCall));
        needsRender = true;
    }

    void FinishHand()
    {
        var snapshot = hand.GetSnapshot();
        var rounds = new List<RoundSettlement>(2);
        var previousGuests = guests.GetSnapshot().Guests;
        for (int i = 0; i < 2; i++)
        {
            if (UsesReserve(previousGuests[i])) continue;
            int delta = hand.Awards[i] - hand.Bets.Committed[i];
            var outcome = delta > 0 ? GuestRoundOutcome.Win : delta < 0 ? GuestRoundOutcome.Loss : GuestRoundOutcome.Push;
            rounds.Add(new RoundSettlement(SeatIds[i], outcome, delta));
        }
        foreach (var reaction in guests.SettleRound(handId, rounds)) QueueReaction(reaction);
        bool houseWon = hand.Winners.Length == 1 && hand.Winners[0] == 2;
        int winner = hand.Winners.Length == 1 ? hand.Winners[0] : -1;
        int mode = 0;
        if (winner >= 0 && !houseWon)
        {
            var evaluated = DealerPrototype.Poker.Evaluate(snapshot.Holes[winner].Concat(snapshot.Board));
            mode = evaluated.Category == 8 && evaluated.Kickers[0] == 14 ? 2 : 1;
        }

        if (winner >= 0 && session.PlayTable(table.anchorId, mode))
            settlement = session.LastResult;
        else
            settlement = winner < 0 ? "Split pot. No credits entered the ledger." : "This hand could not reach the ledger.";

        settlement = (winner < 0 ? "SPLIT POT" : "WINNER: " + (winner == 0 ? "Mara" : winner == 1 ? "Dex" : "House")) + "\n" + settlement;
        var updatedGuests = guests.GetSnapshot().Guests;
        if (Enumerable.Range(0, 2).Any(i => !previousGuests[i].HasLeft && updatedGuests[i].HasLeft))
            settlement += "\nA guest walked away after consecutive losses.";
        needsRender = true;
    }

    void QueueReaction(GuestReaction reaction)
    {
        string label = reaction.Guest.Role == GuestRole.CautiousTycoon ? "Mara" : "Dex";
        string message;
        switch (reaction.Type)
        {
            case GuestReactionType.InspectionRequested: message = "requests an inspection"; break;
            case GuestReactionType.InspectionCleared: message = "accepted the clean trace"; break;
            case GuestReactionType.InspectionConfirmed: message = "found evidence of tampering"; break;
            case GuestReactionType.LeftTable: message = "left after three losses"; break;
            case GuestReactionType.Suspicious: message = "noticed the altered feed"; break;
            default: return;
        }
        reactions.Add(new PokerTableReaction(handId + "-reaction-" + ++eventNumber, reaction.Guest.Id,
            label + " " + message, "Alertness " + reaction.Guest.Alertness + "/100",
            null));
    }

    void Render()
    {
        var tableGuests = guests.GetSnapshot();
        var snapshot = hand?.GetSnapshot();
        bool finished = !string.IsNullOrEmpty(settlement);
        bool active = hand != null && !finished;
        bool inspection = tableGuests.PendingInspection != null;
        var seats = new PokerSeatState[3];
        for (int i = 0; i < seats.Length; i++)
        {
            bool vacant = i < 2 && UsesReserve(tableGuests.Guests[i]);
            string name = i == 0 ? "Mara" : i == 1 ? "Dex" : "House";
            if (vacant) name = "Reserve";
            if (wishGuest.Length != 0 && i == targetSeat) name = wishGuest;
            seats[i] = new PokerSeatState
            {
                Id = SeatIds[i],
                Name = name,
                Traits = i < 2 && !vacant
                    ? (tableGuests.Guests[i].Role == GuestRole.CautiousTycoon ? "Cautious tycoon / Measured" : "Gambling novice / Impulsive")
                    : i == 2 ? "House dealer" : "Reserve player",
                Alertness = i < 2 && !vacant ? tableGuests.Guests[i].Alertness : 0,
                IsPartner = !vacant && i == PartnerSeat,
                IsEscortTarget = !vacant && i == EscortSeat,
                Portrait = portraits[i],
                Stack = snapshot?.Stacks[i] ?? (i == 2 ? 1500 : StackFor(tableGuests.Guests[i])),
                Bet = hand?.Bets.Street[i] ?? 0,
                HoleCards = snapshot == null ? Array.Empty<PokerCard>() : snapshot.VisibleHoles[i]
                    .Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray()
            };
        }

        string wish = session.WishActive ? T(session.VisitorName) + " / " + T(session.WishTableName) + " / " + T(session.WishAction) : T("No wish in progress");
        string mission = session.MissionActive ? session.MissionProgress + "/" + session.MissionGoal
            + " / " + F("{0}s", Mathf.CeilToInt(session.MissionSeconds)) : T("No active contract");
        view.SetLinkStatus(T(table.displayName).ToUpperInvariant(),
            F("CREDITS {0}", session.Credits) + "     /     " + wish + "     /     " + mission);
        view.Render(new PokerTableState
        {
            HandId = handId,
            Street = inspection ? "INSPECTION REQUESTED" : Street(snapshot),
            TopDeck = snapshot.Top.Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray(),
            BottomDeck = snapshot.Bottom.Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray(),
            CanOperate = active && !inspection && snapshot.ActionRemaining <= 0 && snapshot.Remaining > 0,
            ActiveOperation = snapshot.Operation,
            ActionProgress = snapshot.ActionProgress,
            ActiveIndex = snapshot.ActiveIndex,
            DistractionsLeft = snapshot.DistractionsLeft,
            Operation = Operation(operationMessage) + " | " + T(snapshot.Operation) + " " + F("{0}s", snapshot.ActionRemaining.ToString("F1")),
            Seats = seats,
            CommunityCards = snapshot?.Board.Select(ToCard).ToArray() ?? Array.Empty<PokerCard>(),
            Pot = hand?.Bets.Committed.Sum() ?? 0,
            ActingSeatId = active && hand.Phase == Phase.Betting && !hand.Bets.Complete ? SeatIds[hand.Bets.Actor] : null,
            TimerTarget = active ? PokerTimerTarget.Dealer : PokerTimerTarget.None,
            RemainingSeconds = Mathf.CeilToInt(snapshot?.Remaining ?? 0f),
            Skills = finished ? Array.Empty<PokerSkillState>() : inspection ?
                new[] { Option("purge", F("Purge trace ({0} cr)", PurgeCost), session.Credits >= PurgeCost), Option("abort", "Abort hand", true) } :
                new[] { Option("deal", "Deal next", snapshot.ActionRemaining <= 0), Option("continue", "Bet / next stage", snapshot.ActionRemaining <= 0 && hand.Phase == Phase.Betting), Option("peek", "Reveal one", snapshot.ActionRemaining <= 0) },
            Settlement = Settlement(settlement)
        });
        foreach (var reaction in reactions) view.PlayReaction(reaction);
        reactions.Clear();
        nextRender = 0.12f;
        needsRender = false;
    }

    static string Street(Snapshot snapshot)
    {
        if (snapshot.Board.Length == 0) return "PRE-FLOP";
        if (snapshot.Board.Length == 3) return "FLOP";
        if (snapshot.Board.Length == 4) return "TURN";
        return "RIVER";
    }

    static PokerSkillState Option(string id, string label, bool available, string reason = "")
    {
        return new PokerSkillState { Id = id, Label = label, Available = available, DisabledReason = reason };
    }

    static bool UsesReserve(GuestState guest) => guest.HasLeft || guest.Chips < 20;
    static int StackFor(GuestState guest) => UsesReserve(guest) ? 400 : guest.Chips;

    static PokerCard ToCard(Card card)
    {
        string rank = card.Rank <= 10 ? card.Rank.ToString() : "JQKA"[card.Rank - 11].ToString();
        return new PokerCard(rank, (PokerSuit)card.Suit);
    }
}
