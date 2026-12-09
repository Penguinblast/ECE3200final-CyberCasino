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
    int PurgeCost => session.Run.Value(UpgradeId.EmergencyPurge);
    static readonly BetOption[] GuestBetOptions = { new BetOption("poker", BetRisk.Standard) };
    readonly string[] seatIds = new string[3];
    float delayExposure;
    string operationMessage = "";
    bool peekSelected, peekHoleSelected;
    int selectedTop = -1;
    readonly Transform host;
    readonly CasinoSession session;
    readonly Dictionary<string, GuestTableSession> guestTables = new Dictionary<string, GuestTableSession>();
    readonly List<PokerTableReaction> reactions = new List<PokerTableReaction>();
    readonly PokerTableView view;
    GuestTableSession guests;
    GameObject input;
    CasinoAnchor table;
    DealerGame hand;
    readonly string visitId=Guid.NewGuid().ToString("N");
    string handId, settlement;
    int serial, dealSounds, targetSeat, eventNumber,dealerSeat;
    PacedRoundDriver roundDriver;
    readonly Dictionary<string,bool[]> reserveFlags=new Dictionary<string,bool[]>();
    readonly Dictionary<string,int[]> bankrolls=new Dictionary<string,int[]>();
    readonly string[] lastActions=new string[3];readonly List<string> actionHistory=new List<string>();
    bool[] reserveInHand=new bool[3];int[] startingStacks;bool payoutStarted;float payoutElapsed;
    const float PayoutDuration=3.5f;string resultText="";
    bool blindsPosted;
    float nextRender;
    bool needsRender;

    internal event Action RulesRequested;
    internal int PartnerSeat = -1;
    internal int EscortSeat = -1;
    int EffectivePartnerSeat => PartnerSeat>=0 && PartnerSeat<3 && (PartnerSeat==2 || !UsesReserve(guests.GetSnapshot().Guests[PartnerSeat])) ? PartnerSeat : -1;
    internal bool IsOpen => view.gameObject.activeSelf;
    internal bool HasLiveHand => IsOpen && hand != null && !hand.Preparing && hand.Phase != Phase.Finished && hand.Phase != Phase.Failed;
    internal bool IsShowingPayout => IsOpen && payoutStarted && payoutElapsed < PayoutDuration;
    internal bool HasInspection => IsOpen && hand != null && hand.Inspecting;

    internal void SetPausedByMenu(bool paused) => view.SetPausedByMenu(paused);

    internal void CoverWithReward(bool covered) => view.SetCoveredByReward(covered);

    internal PokerTerminal(PokerTableView prefab, Transform host, CasinoSession session, Action back)
    {
        this.host = host;
        this.session = session;
        // Prepare the canvas and fonts at lobby startup instead of blocking the first connection.
        view = UnityEngine.Object.Instantiate(prefab, host);
        view.SkillRequested += RequestOperation;
        view.RulesRequested += () => RulesRequested?.Invoke();
        view.LanguageChanged += Render;
        view.GestureRequested = RequestGesture;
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

    internal void Prepare()
    {
        if (session.Run.HasOffer) return;
        if (!guestTables.TryGetValue(table.anchorId, out guests) ||
            guests.GetSnapshot().Failure != null)
        {
            guests = new GuestTableSession(table.anchorId, RouletteTable.Catalog, 2, GuestBetOptions);
            guestTables[table.anchorId] = guests;
            bankrolls.Remove(table.anchorId);reserveFlags.Remove(table.anchorId);
        }

        var seatedGuests = guests.GetSnapshot().Guests;
        seatIds[0] = seatedGuests[0].Id;
        seatIds[1] = seatedGuests[1].Id;
        seatIds[2] = "house-bot";

        hand = null;
        handId = table.anchorId + "-" + visitId + "-" + ++serial;
        settlement = "";resultText="";payoutStarted=false;payoutElapsed=0;actionHistory.Clear();Array.Clear(lastActions,0,3);
        blindsPosted=false;
        dealSounds = 0;
        targetSeat = UsesReserve(seatedGuests[0]) && !UsesReserve(seatedGuests[1]) ? 1 : 0;
        delayExposure = 0; peekSelected = peekHoleSelected = false; selectedTop = -1; operationMessage = "Inspect the deck or deal the first card.";
        reactions.Clear();
        BeginHand();
        Render();
    }

    void RequestOperation(string id)
    {
        if (hand == null || session.Run.HasOffer || !string.IsNullOrEmpty(settlement)) return;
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
        if(id.StartsWith("peekAt:")){StartCommand(new Command{Skill=Skill.PeekOne,Index=int.Parse(id.Substring(7))});return;}
        if(id.StartsWith("markAt:")){StartCommand(new Command{Skill=Skill.MarkCard,Index=int.Parse(id.Substring(7))});return;}
        if(id.StartsWith("peekHoleAt:")){var parts=id.Split(':');StartCommand(new Command{Skill=Skill.PeekHole,Seat=int.Parse(parts[1]),Index=int.Parse(parts[2])});return;}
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
        else if (id == "peekStash") command.Skill=Skill.PeekStash;
        else if (id == "start") command.Skill=Skill.StartHand;
        else if (id == "shuffle") command.Skill=Skill.Shuffle;
        else if (id == "preserve") command.Skill=Skill.PreserveShuffle;
        else if (id == "report") command.Skill=Skill.PartnerReport;
        else if (id == "cover") command.Skill=Skill.PartnerCover;
        else if (id.StartsWith("signal:")) {command.Skill=Skill.PartnerSignal;command.Index=int.Parse(id.Substring(7));}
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
        StartCommand(command);
    }

    bool StartCommand(Command command){string error=null;bool ok=hand!=null&&!session.Run.HasOffer&&string.IsNullOrEmpty(settlement)&&hand.TryStartAction(command,out error);operationMessage=ok?"Executing "+command.Skill:(error??"Action unavailable in this phase");Render();return ok;}
    bool RequestGesture(string source,string target,bool shaken){
        if(hand==null||session.Run.HasOffer||!string.IsNullOrEmpty(settlement)||hand.Inspecting)return false;
        var snapshot=hand.GetSnapshot();
        if(target.StartsWith("hole:")&&snapshot.Phase==Phase.Hole){var parts=target.Split(':');int seat=int.Parse(parts[1]),slot=int.Parse(parts[2]);if(snapshot.Holes[seat].Length==slot)target="seat:"+seat;}
        var from=source.Split(':');var to=target.Split(':');var command=new Command();
        if(from[0]=="top"&&to[0]=="top"){
            int a=int.Parse(from[1]),b=int.Parse(to[1]);if(a>=5||b>=5||a==b)return false;command.Skill=Skill.SortTop;command.Order=new[]{0,1,2,3,4};command.Order[a]=b;command.Order[b]=a;
        }
        else if(from[0]=="top"&&to[0]=="stash"){command.Skill=Skill.StashTop;command.Index=int.Parse(from[1]);}
        else if(from[0]=="stash"&&to[0]=="top"){command.Skill=Skill.StashTop;command.Index=int.Parse(to[1]);}
        else if((from[0]=="stash"&&to[0]=="hole")||(from[0]=="hole"&&to[0]=="stash")){var h=from[0]=="hole"?from:to;command.Skill=Skill.SwapStashHole;command.Seat=int.Parse(h[1]);command.Index=int.Parse(h[2]);}
        else if((from[0]=="top"&&to[0]=="hole")||(from[0]=="hole"&&to[0]=="top")){var h=from[0]=="hole"?from:to;var d=from[0]=="top"?from:to;command.Skill=Skill.SwapHole;command.Seat=int.Parse(h[1]);command.Index=int.Parse(h[2]);command.SourceIndex=int.Parse(d[1]);}
        else if(from[0]=="stash"&&to[0]=="board"&&(snapshot.Phase==Phase.Flop||snapshot.Phase==Phase.Turn||snapshot.Phase==Phase.River)){if(int.Parse(to[1])!=snapshot.Board.Length)return false;command.Skill=Skill.DealStash;}
        else if(from[0]=="top"&&to[0]=="board"){command.Skill=Skill.SwapBoard;command.Index=int.Parse(to[1]);command.SourceIndex=int.Parse(from[1]);if(snapshot.Phase==Phase.Flop||snapshot.Phase==Phase.Turn||snapshot.Phase==Phase.River){if(command.Index!=snapshot.Board.Length)return false;command.Index=command.SourceIndex;command.Skill=command.SourceIndex==1?Skill.Deal:Skill.ControlledCommunity;}}
        else if((from[0]=="top"||from[0]=="bottom"||from[0]=="stash")&&to[0]=="seat"){
            int seat=int.Parse(to[1]);if(snapshot.Phase!=Phase.Hole||seat!=snapshot.NextSeat){operationMessage="Deal to highlighted next seat.";Render();return false;}
            if(from[0]=="stash"){command.Skill=Skill.DealStash;return StartCommand(command);}
            command.Index=int.Parse(from[1]);command.Skill=from[0]=="bottom"?Skill.BottomDeal:command.Index==0?Skill.Deal:Skill.ControlledDeal;if(from[0]=="bottom"&&command.Index!=0)return false;
        }
        else return false;
        bool result=StartCommand(command);if(result&&shaken)operationMessage="Sleight confirmed: "+command.Skill;return result;
    }

    void ResolveInspection(bool confirmed)
    {
        var pending = guests.GetSnapshot().PendingInspection;
        if (pending == null) return;
        var verdict = guests.ResolveInspection(pending.Id, confirmed);
        if (hand != null && hand.Inspecting) hand.ResolveInspection(confirmed);
        if (confirmed)
        {
            settlement = "FAILED: inspection confirmed tampering.";
            session.RecordRunStrike();
        }
        if (verdict.Reaction != null) QueueReaction(verdict.Reaction);
    }

    void BeginHand()
    {
        var people = guests.GetSnapshot().Guests;
        // Reserve players fill vacated or broke seats for the rest of this visit.
        int[] saved;var stacks=bankrolls.TryGetValue(table.anchorId,out saved)?(int[])saved.Clone():new[]{StackFor(people[0]),StackFor(people[1]),1500};
        bool[] priorReserve;reserveFlags.TryGetValue(table.anchorId,out priorReserve);
        for(int i=0;i<2;i++){reserveInHand[i]=UsesReserve(people[i]);if(stacks[i]<20||(reserveInHand[i]&&(priorReserve==null||!priorReserve[i]))){stacks[i]=400;actionHistory.Add("Reserve "+(i+1)+" buys in: 400");}}
        if(stacks[2]<20){stacks[2]=1500;actionHistory.Add("House rebuys: 1500");} // Explicit house rebuy between hands, not a reset each hand.
        startingStacks=(int[])stacks.Clone();
        dealerSeat=(serial+1)%3;
        hand = new DealerGame(unchecked(Environment.TickCount + serial), dealerSeat, stacks, null, true);
        hand.SetPartner(EffectivePartnerSeat);
        if (session.Run.active)
            hand.ConfigureHackerTools(session.Run.WorkMultiplier, session.Run.Value(UpgradeId.CooldownCircuit));
        hand.Event += OnDealerEvent;
        var strategies=new[]{new PersonalityBetStrategy(serial*17,.25f),new PersonalityBetStrategy(serial*19,.75f),new PersonalityBetStrategy(serial*23,.45f)};
        roundDriver=new PacedRoundDriver(hand,context=>{
            var partner=hand.GetSnapshot();
            if(context.Seat==EffectivePartnerSeat&&partner.PartnerIntent!="None"){
                var kind=(partner.PartnerIntent=="Fold"||(partner.PartnerIntent=="Hold"&&context.ToCall>0))?BetKind.Fold:partner.PartnerIntent=="Raise"&&context.CanRaise&&context.Stack+hand.Bets.Street[context.Seat]>=context.MinimumRaiseTo?BetKind.RaiseTo:BetKind.CheckCall;
                return new DealerPrototype.BetDecision(kind,kind==BetKind.RaiseTo?context.MinimumRaiseTo:0);
            }
            return strategies[context.Seat].Decide(context);
        });
        roundDriver.BetActed+=notice=>{lastActions[notice.Seat]=notice.Label;actionHistory.Add(SeatName(notice.Seat)+": "+notice.Label);if(actionHistory.Count>5)actionHistory.RemoveAt(0);needsRender=true;};
    }

    void OnDealerEvent(GameEvent change)
    {
        if (change.Kind == "DealCompleted"){
            view.PlaySound(PokerTableSound.Deal, handId + "-deal-" + ++dealSounds);
            if(hand.GetSnapshot().Board.Length>0){for(int i=0;i<3;i++)lastActions[i]=hand.Bets.Folded[i]?"FOLD":hand.Bets.Stacks[i]==0?"ALL-IN":"";actionHistory.Add(hand.GetSnapshot().Board.Length==3?"FLOP":hand.GetSnapshot().Board.Length==4?"TURN":"RIVER");if(actionHistory.Count>5)actionHistory.RemoveAt(0);}
            if(hand.GetSnapshot().Holes.All(h=>h.Length==2)&&hand.GetSnapshot().Board.Length==0&&!blindsPosted){blindsPosted=true;
                int sb=(dealerSeat+1)%3,bb=(dealerSeat+2)%3;lastActions[sb]="SMALL BLIND "+hand.Bets.Street[sb];lastActions[bb]="BIG BLIND "+hand.Bets.Street[bb];actionHistory.Add(SeatName(sb)+": "+lastActions[sb]);actionHistory.Add(SeatName(bb)+": "+lastActions[bb]);
            }
        }
        if ((change.Kind == "CheatCompleted" || change.Kind == "Delay") && hand.Phase != Phase.Finished && hand.Phase != Phase.Failed)
        {
            delayExposure += change.Exposure * (table.anchorId == "table.vip" ? 1.35f : 1f) * session.Run.ExposureMultiplier(change.Kind == "CheatCompleted");
            int risk = (int)delayExposure;
            if (risk > 0) {
                delayExposure -= risk;
                var observation = guests.ObserveAction(handId + "-action-" + ++eventNumber, Enumerable.Range(0, 2).Where(i => !reserveInHand[i]).Select(i => seatIds[i]).ToArray(), risk);
                foreach (var reaction in observation.Reactions) QueueReaction(reaction);
                if (observation.NewInspection != null) { session.NoteInspection(); hand.RequestInspection(); }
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
            hand.SetPartner(EffectivePartnerSeat);
            if(!payoutStarted)roundDriver.Tick(dt);
            if (hand.Phase == Phase.Finished && !payoutStarted) FinishHand();
            if(payoutStarted){payoutElapsed=Math.Min(PayoutDuration,payoutElapsed+dt);if(payoutElapsed>=PayoutDuration)settlement=resultText;needsRender=true;}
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

        operationMessage="Betting proceeds automatically, one guest at a time.";
        needsRender=true;
    }

    void FinishHand()
    {
        payoutStarted=true;
        var snapshot = hand.GetSnapshot();
        bankrolls[table.anchorId]=(int[])hand.Bets.Stacks.Clone();
        reserveFlags[table.anchorId]=(bool[])reserveInHand.Clone();
        var rounds = new List<RoundSettlement>(2);
        var previousGuests = guests.GetSnapshot().Guests;
        for (int i = 0; i < 2; i++)
        {
            if (reserveInHand[i]) continue;
            int delta = hand.Awards[i] - hand.Bets.Committed[i];
            var outcome = delta > 0 ? GuestRoundOutcome.Win : delta < 0 ? GuestRoundOutcome.Loss : GuestRoundOutcome.Push;
            rounds.Add(new RoundSettlement(seatIds[i], outcome, delta));
        }
        foreach (var reaction in guests.SettleRound(handId, rounds)) QueueReaction(reaction);
        bool houseWon = hand.Winners.Length == 1 && hand.Winners[0] == 2;
        int winner = hand.Winners.Length == 1 ? hand.Winners[0] : -1;
        int mode = 0;
        if (winner >= 0 && !houseWon)
        {
            mode=1;
            if(snapshot.Board.Length>=3){var evaluated=DealerPrototype.Poker.Evaluate(snapshot.Holes[winner].Concat(snapshot.Board));if(evaluated.Category==8&&evaluated.Kickers[0]==14)mode=2;}
        }

        if (session.RecordPokerHand(handId,table.anchorId,hand.Bets.Stacks[2]-startingStacks[2],winner>=0&&winner<2,winner==targetSeat,mode==2))
            resultText = session.LastResult;
        else
            resultText = winner < 0 ? "Split pot. No credits entered the ledger." : "This hand could not reach the ledger.";

        resultText = (winner < 0 ? "SPLIT POT" : "WINNER: " + SeatName(winner)) + "\n" + resultText;
        resultText += "\n" + string.Join("\n",Enumerable.Range(0,3).Select(i=>SeatName(i)+": received "+hand.Awards[i]+", net "+(hand.Bets.Stacks[i]-startingStacks[i]).ToString("+0;-0;0")+", balance "+hand.Bets.Stacks[i]).ToArray());
        var updatedGuests = guests.GetSnapshot().Guests;
        if (Enumerable.Range(0, 2).Any(i => !previousGuests[i].HasLeft && updatedGuests[i].HasLeft))
            resultText += "\nA guest left the table.";
        needsRender = true;
    }

    void QueueReaction(GuestReaction reaction)
    {
        int seat = Array.IndexOf(seatIds, reaction.Guest.Id);
        string label = seat >= 0 ? SeatName(seat) : reaction.Guest.Name;
        string message;
        switch (reaction.Type)
        {
            case GuestReactionType.InspectionRequested: message = "requests an inspection"; break;
            case GuestReactionType.InspectionCleared: message = "accepted the clean trace"; break;
            case GuestReactionType.InspectionConfirmed: message = "found evidence of tampering"; break;
            case GuestReactionType.LeftTable: message = "left the table"; break;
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
        var visibleAwards=payoutStarted?hand.Awards.Select(amount=>Mathf.FloorToInt(amount*PayoutProgress)).ToArray():new int[3];
        var seats = new PokerSeatState[3];
        for (int i = 0; i < seats.Length; i++)
        {
            bool vacant = i < 2 && reserveInHand[i];
            string name = SeatName(i);
            seats[i] = new PokerSeatState
            {
                Id = seatIds[i],
                Name = i == targetSeat && session.Tracks(table.anchorId) ? session.TrackedLabel : name, PositionLabel=i==dealerSeat?"D":i==(dealerSeat+1)%3?"SB":"BB",
                Folded=hand.Bets.Folded[i], LastAction=BetAction(lastActions[i]),
                IsWinner=payoutStarted&&(hand.Winners.Contains(i)||hand.Bets.Stacks[i]>startingStacks[i]),
                SplitWinner=payoutStarted&&hand.Winners.Length>1&&hand.Winners.Contains(i),
                HasLost=payoutStarted&&hand.Bets.Stacks[i]<startingStacks[i],
                NetGain=payoutStarted?hand.Bets.Stacks[i]-startingStacks[i]:0,
                Traits = i < 2 && !vacant
                    ? GuestTraits(tableGuests.Guests[i].Personality)
                    : i == 2 ? "House dealer" : "Reserve player",
                Alertness = i < 2 && !vacant ? (float)tableGuests.Guests[i].Alertness : 0,
                IsPartner = !vacant && i == PartnerSeat,
                IsEscortTarget = !vacant && i == EscortSeat,
                Portrait = i == 2 ? CasinoCharacterArt.SpriteFor(CasinoCharacterArt.Look.CasinoDealer) :
                    i == targetSeat && session.SeatName(table.anchorId) != null ? CasinoCharacterArt.SpriteFor(session.SeatLook) :
                    vacant ? CasinoCharacterArt.SpriteFor(i == 0 ? CasinoCharacterArt.Look.RedJacket : CasinoCharacterArt.Look.TechHoodie) :
                    CasinoCharacterArt.Guest(tableGuests.Guests[i].IdentityId),
                Stack = snapshot.Stacks[i] - (payoutStarted?hand.Awards[i]-visibleAwards[i]:0),
                Bet = payoutStarted?0:hand.Bets.Street[i],
                HoleCards = snapshot == null ? Array.Empty<PokerCard>() : snapshot.VisibleHoles[i]
                    .Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray()
            };
        }

        string wish = session.WishActive ? T(session.VisitorName) + " / " + T(session.WishTableName) + " / " + T(session.WishAction) : T("No wish in progress");
        string mission = session.MissionActive ? session.MissionProgress + "/" + session.MissionGoal
            + " / " + F("{0}s", Mathf.CeilToInt(session.MissionSeconds)) : T("No active contract");
        view.SetLinkStatus(T(table.displayName).ToUpperInvariant(),
            F("CREDITS {0}", session.Credits) + "     /     " + wish + "     /     " + mission +
            (session.Run.active ? "     /     " + CasinoConsole.RunStatus(session.Run) : ""));
        view.Render(new PokerTableState
        {
            HandId = handId,
            Guided = !session.HasSettledTable(table.anchorId),
            TableTip = PokerTip(snapshot),
            Resolving=payoutStarted,PayoutProgress=PayoutProgress,PayoutAwards=payoutStarted?(int[])hand.Awards.Clone():new int[3],
            ActionLog=string.Join("\n",actionHistory.Select(BetAction).ToArray()),
            ResultTitle=payoutStarted?string.Join(" / ",Enumerable.Range(0,3).Where(i=>hand.Awards[i]>0).Select(i=>T(SeatName(i))+" +"+hand.Awards[i]).ToArray()):"",
            Preparing=snapshot.Preparing, StashPresent=snapshot.Stash!=null, StashCard=snapshot.Stash!=null&&snapshot.Stash.CardId.HasValue?ToCard(new Card(snapshot.Stash.CardId.Value)):PokerCard.FaceDown,
            Tracking=string.Join(" / ",snapshot.Tracked.Select(t=>new Card(t.CardId).ToString()+" "+(t.DeckPosition<0?"out of deck":"#"+(t.DeckPosition+1))).ToArray()),
            CoverSeconds=snapshot.CoverRemaining, PartnerAvailable=snapshot.PartnerSeat>=0, PartnerIntent=snapshot.PartnerIntent, NextDealSeat=snapshot.NextSeat,
            Street = inspection ? "INSPECTION REQUESTED" : Street(snapshot),
            TopDeck = snapshot.Top.Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray(),
            BottomDeck = snapshot.Bottom.Select(slot => slot.CardId.HasValue ? ToCard(new Card(slot.CardId.Value)) : PokerCard.FaceDown).ToArray(),
            CanOperate = active && !payoutStarted && !inspection && snapshot.ActionRemaining <= 0 && snapshot.Remaining > 0,
            CompletedActions = snapshot.CompletedActions,
            ActiveOperation = snapshot.Operation,
            ActionProgress = snapshot.ActionProgress,
            ActiveIndex = snapshot.ActiveIndex,
            DistractionsLeft = snapshot.DistractionsLeft,
            DistractionRemaining = snapshot.DistractionRemaining,
            Operation = Operation(operationMessage) + " | " + T(snapshot.Operation) + " " + F("{0}s", snapshot.ActionRemaining.ToString("F1")),
            Seats = seats,
            CommunityCards = snapshot?.Board.Select(ToCard).ToArray() ?? Array.Empty<PokerCard>(),
            Pot = hand.Bets.Committed.Sum() - visibleAwards.Sum(),
            ActingSeatId = active && !payoutStarted && hand.Phase == Phase.Betting && !hand.Bets.Complete ? seatIds[hand.Bets.Actor] : null,
            TimerTarget = active && !payoutStarted ? PokerTimerTarget.Dealer : PokerTimerTarget.None,
            RemainingSeconds = Mathf.CeilToInt(snapshot.Preparing ? snapshot.PreparationRemaining : snapshot.Remaining),
            Skills = finished || payoutStarted ? Array.Empty<PokerSkillState>() : inspection ?
                new[] { Option("purge", F("Purge trace ({0} cr)", PurgeCost), session.Credits >= PurgeCost), Option("abort", "Abort hand", true) } :
                MainActions(snapshot),
            Settlement = Settlement(settlement)
        });
        foreach (var reaction in reactions) view.PlayReaction(reaction);
        reactions.Clear();
        nextRender = 0.12f;
        needsRender = false;
    }

    PokerSkillState[] MainActions(Snapshot s)
    {
        bool ready = s.ActionRemaining <= 0;
        string wait = Chinese ? "操作中" : "In progress";
        if (s.Preparing)
            return new[] {
                Option("shuffle", "Shuffle", ready, wait),
                Option("preserve", "Keep top 5", ready, wait),
                Option("start", "Start dealing", ready && hand.ShuffleDone, hand.ShuffleDone ? wait : T("Shuffle")) };
        if (s.Phase == Phase.Betting)
            return new[] { Option("continue", "Next stage", ready && hand.Bets.Complete,
                hand.Bets.Complete ? wait : (Chinese ? "等待下注" : "Waiting for bets")), Option("peek", "Reveal one", ready, wait) };
        return new[] { Option("deal", "Deal next", ready, wait), Option("peek", "Reveal one", ready, wait) };
    }

    string PokerTip(Snapshot s)
    {
        if (s.Preparing)
        {
            string tip = hand.ShuffleDone ? (Chinese ? "点击开始发牌。" : "Start dealing.") :
                (Chinese ? "先洗牌，再开始发牌。" : "Shuffle, then start dealing.");
            if (table.anchorId == "table.vip") tip += Chinese ? " VIP 暴露 ×1.35，工资 +2。" : " VIP exposure ×1.35, payout +2 cr.";
            return tip;
        }
        if (s.Phase == Phase.Hole && s.NextSeat >= 0)
            return (Chinese ? "下一张发给 " : "Deal next to ") + T(SeatName(s.NextSeat));
        if (s.Phase == Phase.Betting)
            return hand.Bets.Complete ? (Chinese ? "下注已完成，进入下一阶段。" : "Bets are in. Advance the stage.") :
                (Chinese ? "赌客正在下注，请等回应。" : "Guests are betting. Wait for their decisions.");
        if (s.Phase == Phase.Flop || s.Phase == Phase.Turn || s.Phase == Phase.River)
            return Chinese ? "发下一张公共牌。" : "Deal the next community card.";
        return "";
    }

    float PayoutProgress => !payoutStarted?0:Mathf.Clamp01(payoutElapsed/PayoutDuration);
    string SeatName(int seat)
    {
        if (seat == 2) return "House";
        if (seat == targetSeat && session.SeatName(table.anchorId) != null) return session.SeatName(table.anchorId);
        if (reserveInHand[seat]) return "Reserve " + (seat + 1);
        return guests.GetSnapshot().Guests[seat].Name;
    }
    static string Street(Snapshot snapshot)
    {
        if(snapshot.Preparing)return "PREPARATION";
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
