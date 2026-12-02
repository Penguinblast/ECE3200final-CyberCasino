using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using CyberCasino.Poker;
using DealerPrototype;
using UnityEngine;
using UnityEngine.EventSystems;

internal sealed class PokerTerminal
{
    const int PurgeCost = 4;
    static readonly string[] SeatIds = { "cautious-tycoon", "gambling-novice", "house-bot" };
    static readonly string[] Titles = { "Favor the house", "Route a guest win", "Inject royal flush" };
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
    int serial, dealSounds, plannedMode, targetSeat, eventNumber;
    int raisedAt = -1;
    float nextRender;
    bool needsRender;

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
        plannedMode = -1;
        reactions.Clear();
        Render();
    }

    void RequestOperation(string id)
    {
        if (hand != null || !string.IsNullOrEmpty(settlement)) return;
        var pending = guests.GetSnapshot().PendingInspection;
        if (pending != null)
        {
            if (id == "purge" && session.SpendCredits(PurgeCost))
            {
                ResolveInspection(confirmed: false);
                BeginHand();
            }
            else if (id == "abort")
            {
                ResolveInspection(confirmed: true);
                settlement = "The guests confirmed the intrusion. The hand was cancelled.";
            }
            Render();
            return;
        }

        if (session.Cooldown > 0 || !int.TryParse(id, out int mode) || mode < 0 || mode >= Titles.Length)
            return;

        var people = guests.GetSnapshot().Guests;
        targetSeat = wishGuest == "Dex" ? 1 : 0;
        if (UsesReserve(people[targetSeat]) && !UsesReserve(people[1 - targetSeat])) targetSeat = 1 - targetSeat;
        plannedMode = mode;
        if (mode > 0)
        {
            var observation = guests.ObserveAction(handId, SeatIds.Take(2).ToArray(), mode == 2 ? 22 : 10);
            foreach (var reaction in observation.Reactions) QueueReaction(reaction);
            if (observation.NewInspection != null)
            {
                Render();
                return;
            }
        }
        BeginHand();
        Render();
    }

    void ResolveInspection(bool confirmed)
    {
        var pending = guests.GetSnapshot().PendingInspection;
        if (pending == null) return;
        var verdict = guests.ResolveInspection(pending.Id, confirmed);
        if (verdict.Reaction != null) QueueReaction(verdict.Reaction);
    }

    void BeginHand()
    {
        var people = guests.GetSnapshot().Guests;
        // Reserve players fill vacated or broke seats for the rest of this visit.
        var stacks = new[] { StackFor(people[0]), StackFor(people[1]), 1500 };
        hand = new DealerGame(serial, 2, stacks, BuildDeck(plannedMode, targetSeat));
        hand.Event += OnDealerEvent;
        AdvanceHand();
    }

    static IEnumerable<int> BuildDeck(int mode, int target)
    {
        string[] first = mode == 2
            ? "8C 7D 6H 4C 3D 5H 9D TS JS QS TC 2D 3C 8H".Split(' ')
            : "AC KH 9S 2D 7C 9D 3D 9H QS QC TC 4H 3C 8D".Split(' ');
        if (mode == 2)
        {
            first[target] = "AS";
            first[target + 3] = "KS";
        }
        else if (mode == 1)
        {
            (first[target], first[2]) = (first[2], first[target]);
            (first[target + 3], first[5]) = (first[5], first[target + 3]);
        }
        int[] front = first.Select(code => 13 * "CDHS".IndexOf(code[1]) + "23456789TJQKA".IndexOf(code[0])).ToArray();
        return front.Concat(Enumerable.Range(0, 52).Except(front));
    }

    void OnDealerEvent(GameEvent change)
    {
        if (change.Kind == "DealCompleted")
            view.PlaySound(PokerTableSound.Deal, handId + "-deal-" + ++dealSounds);
        needsRender = true;
    }

    internal void Tick(float dt)
    {
        if (!IsOpen) return;
        if (hand != null && string.IsNullOrEmpty(settlement))
        {
            hand.Tick(dt);
            if (hand.Phase == Phase.Finished) FinishHand();
            else AdvanceHand();
        }

        nextRender -= dt;
        if (needsRender || nextRender <= 0f) Render();
    }

    void AdvanceHand()
    {
        if (hand.GetSnapshot().ActionRemaining > 0f) return;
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
            reaction.Type == GuestReactionType.Suspicious ? (int?)(plannedMode == 2 ? 22 : 10) : null));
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
            if (wishGuest.Length != 0 && plannedMode > 0 && i == targetSeat) name = wishGuest;
            seats[i] = new PokerSeatState
            {
                Id = SeatIds[i],
                Name = name,
                Portrait = portraits[i],
                Stack = snapshot?.Stacks[i] ?? (i == 2 ? 1500 : StackFor(tableGuests.Guests[i])),
                Bet = hand?.Bets.Street[i] ?? 0,
                HoleCards = snapshot == null ? Array.Empty<PokerCard>() : snapshot.Holes[i]
                    .Select(card => finished ? ToCard(card) : PokerCard.FaceDown).ToArray()
            };
        }

        string wish = session.WishActive ? session.VisitorName + " / " + session.WishTableName + " / " + session.WishAction : "No mirror wish";
        string mission = session.MissionActive ? session.MissionProgress + "/" + session.MissionGoal
            + " / " + Mathf.CeilToInt(session.MissionSeconds) + "s" : "No active contract";
        view.SetLinkStatus(table.displayName.ToUpperInvariant(),
            "CREDITS " + session.Credits + "     /     " + wish + "     /     " + mission);
        view.Render(new PokerTableState
        {
            HandId = handId,
            Street = inspection ? "INSPECTION REQUESTED" : snapshot == null ? "SELECT A REMOTE OPERATION" : Street(snapshot),
            Seats = seats,
            CommunityCards = snapshot?.Board.Select(ToCard).ToArray() ?? Array.Empty<PokerCard>(),
            Pot = hand?.Bets.Committed.Sum() ?? 0,
            ActingSeatId = active && hand.Phase == Phase.Betting && !hand.Bets.Complete ? SeatIds[hand.Bets.Actor] : null,
            TimerTarget = active ? PokerTimerTarget.Dealer : PokerTimerTarget.None,
            RemainingSeconds = Mathf.CeilToInt(snapshot?.Remaining ?? 0f),
            Skills = finished || active ? Array.Empty<PokerSkillState>() : inspection ?
                new[] { Option("purge", "Purge trace (4 cr)", session.Credits >= PurgeCost, "Insufficient credits"),
                    Option("abort", "Abort hand", true) } :
                Titles.Select((title, mode) => Option(mode.ToString(), title, session.Cooldown <= 0f,
                    "Link cooling down")).ToArray(),
            Settlement = settlement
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
