using System;
using System.Linq;
using System.Collections.Generic;
namespace DealerPrototype {
public enum Phase { Hole, Betting, Flop, Turn, River, Finished, Failed }
public enum Skill { PeekBottomSeven, PeekOne, PeekThree, PeekBottom, Deal, SecondDeal, BottomDeal, SortTop, Cut, SwapHole, SwapBoard, Advance, PeekSeven, PeekHole, BuryTop, ExchangeEnds, Distract, StartHand, Shuffle, PreserveShuffle, StashTop, SwapStashHole, MarkCard, PartnerReport, PartnerCover, PartnerSignal, ControlledDeal, ControlledCommunity, DealStash, PeekStash, PresentStash }
public sealed class Command {public Skill Skill;public int Index,Seat,SourceIndex;public int[] Order;}
public sealed class GameEvent {public string Kind;public int Seat;public float Exposure;public Skill Skill;}
public sealed class Slot {public int Position;public int? CardId;}
public sealed class TrackedCard { public int CardId,DeckPosition; }
public sealed class Snapshot {public float DistractionRemaining;public bool WindowOpen;public string StageName,StageHint;public int StageSequence;public bool Preparing;public float PreparationRemaining,CoverRemaining;public Slot Stash;public TrackedCard[] Tracked;public string PartnerIntent;public int PartnerSeat;public Slot[][] VisibleHoles;public float ActionProgress;public int ActiveIndex,DistractionsLeft,CompletedActions;public Phase Phase;public string LastSkill;public float LastTimeCost;public float Remaining,ActionRemaining;public string Operation;public Slot[] Top,Bottom;public Card[][] Holes;public Card[] Board;public int NextSeat;public bool Inspecting;public int[] Stacks;}
public sealed class DealerGame {
 public const float HoleSeconds=25,CommunitySeconds=15,AdjustmentSeconds=10;
 bool windowOpen=true;int stageSequence;
 void BeginWindow(float seconds){if(!WholeHandClock)Remaining=seconds;expired=WholeHandClock&&Remaining<=0;windowOpen=true;idle=0;stageSequence++;}
 public bool CloseOperationWindow(){if(preparing||Phase!=Phase.Betting||!windowOpen)return false;windowOpen=false;if(!WholeHandClock){expired=true;Remaining=0;}Emit("OperationWindowClosed",-1,0,Skill.Advance);return true;}
 string StageName(){if(Inspecting)return "INSPECTION REQUESTED";if(preparing)return "PREPARATION";if(Phase==Phase.Finished)return "SHOWDOWN";if(Phase==Phase.Failed)return "HAND FAILED";if(Phase==Phase.Hole)return "DEAL HOLE CARDS";if(Phase==Phase.Flop)return "DEAL FLOP";if(Phase==Phase.Turn)return "DEAL TURN";if(Phase==Phase.River)return "DEAL RIVER";if(!windowOpen)return "BETTING";return street==0?"PRE-FLOP ADJUSTMENT":street==1?"FLOP ADJUSTMENT":street==2?"TURN ADJUSTMENT":"RIVER ADJUSTMENT";}
 string StageHint(){if(Inspecting)return "Inspection pauses the clock";if(preparing)return "Timeout starts hole-card dealing";if(Phase==Phase.Finished||Phase==Phase.Failed)return "Choose next hand or leave";if(Phase==Phase.Betting)return windowOpen?"Ready or timeout starts betting":"Betting: dealer clock paused";return Phase==Phase.Hole?"Timeout completes hole cards only":"Timeout deals this street only";}

 readonly List<Card> deck;readonly HashSet<int> known=new HashSet<int>();readonly List<Card>[] holes={new List<Card>(),new List<Card>(),new List<Card>()};readonly List<Card> board=new List<Card>(),burn=new List<Card>();
 readonly HashSet<int> marked=new HashSet<int>();Card? stash;bool preparing;float prepRemaining=20,coverRemaining;int partnerSeat=-1;string partnerIntent="None";int coversLeft=2;
 public void SetPartner(int seat){if(seat < -1 || seat > 2)throw new ArgumentException("seat");partnerSeat=seat;}
 readonly int dealer;int dealt,street;bool expired;float idle,lastCost;string lastSkill="";int activeIndex,distractionsLeft=2,completedActions;Skill actionSkill;
 public int DeckCount{get{return deck.Count;}}
 public void SetWholeHandTime(float seconds){Remaining=seconds;}
 public bool WholeHandClock;public int DealReach=2;
 float workMultiplier=1,distractionCooldown,distractionRemaining;
 public void ConfigureHackerTools(float multiplier,float cooldown){workMultiplier=multiplier;distractionCooldown=cooldown;}
 public bool UseAdjustmentWindow=true;
 public bool AutoCompleteAfterTimeout=true;
 public bool Preparing { get { return preparing; } }
 public bool ShuffleDone { get; private set; }
 public Phase Phase{get;private set;} public float Remaining{get;private set;} public bool Inspecting{get;private set;} public Betting Bets{get;private set;} public int[] Awards{get;private set;} public int[] Winners{get;private set;}
 public event Action<GameEvent> Event;
 public DealerGame(int seed,int dealerSeat=0,int[] stacks=null,IEnumerable<int> fixedDeck=null,bool preparation=false){preparing=preparation;if(dealerSeat<0||dealerSeat>2)throw new ArgumentException("dealerSeat");dealer=dealerSeat;deck=(fixedDeck??Enumerable.Range(0,52)).Select(i=>new Card(i)).ToList();if(deck.Count!=52||deck.Select(c=>c.Id).Distinct().Count()!=52)throw new ArgumentException("Deck must be permutation 0..51");if(fixedDeck==null){var r=new Random(seed);for(int i=51;i>0;i--){int j=r.Next(i+1);Card c=deck[i];deck[i]=deck[j];deck[j]=c;}}Bets=new Betting(stacks??new[]{500,500,500});Remaining=HoleSeconds;Phase=Phase.Hole;}
 void Emit(string kind,int seat,float exposure,Skill skill){var e=Event;if(e!=null)e(new GameEvent{Kind=kind,Seat=seat,Exposure=exposure,Skill=skill});}
 Card Take(int i){Card c=deck[i];deck.RemoveAt(i);return c;}
 int NextSeat{get{return (dealer+1+dealt)%3;}}
 bool Dealing{get{return Phase==Phase.Hole||Phase==Phase.Flop||Phase==Phase.Turn||Phase==Phase.River;}}
 public bool HasValidCardInventory(){var all=deck.Concat(holes.SelectMany(h=>h)).Concat(board).Concat(burn).Concat(stash.HasValue?new[]{stash.Value}:new Card[0]).ToArray();return all.Length==52&&all.Select(card=>card.Id).Distinct().Count()==52;}
 public Snapshot GetSnapshot(){return new Snapshot{WindowOpen=preparing||windowOpen||(WholeHandClock&&Remaining>0),StageName=StageName(),StageHint=StageHint(),StageSequence=stageSequence,DistractionRemaining=distractionRemaining,CompletedActions=completedActions,Preparing=preparing,PreparationRemaining=prepRemaining,CoverRemaining=coverRemaining,PartnerSeat=partnerSeat,PartnerIntent=partnerIntent,Stash=stash.HasValue?new Slot{Position=0,CardId=known.Contains(stash.Value.Id)?(int?)stash.Value.Id:null}:null,Tracked=marked.Select(id=>new TrackedCard{CardId=id,DeckPosition=deck.FindIndex(c=>c.Id==id)}).ToArray(),VisibleHoles=holes.Select((h,seat)=>h.Select((c,i)=>new Slot{Position=i,CardId=known.Contains(c.Id)||(Phase==Phase.Finished&&board.Count==5&&!Bets.Folded[seat])?(int?)c.Id:null}).ToArray()).ToArray(),LastSkill=lastSkill,LastTimeCost=lastCost,ActionProgress=0,ActiveIndex=activeIndex,DistractionsLeft=distractionsLeft,Phase=Phase,Remaining=Remaining,ActionRemaining=0,Operation="Idle",Top=Enumerable.Range(0,Math.Min(7,deck.Count)).Select(i=>new Slot{Position=i,CardId=known.Contains(deck[i].Id)?(int?)deck[i].Id:null}).ToArray(),Bottom=Enumerable.Range(0,Math.Min(7,deck.Count)).Select(i=>{Card c=deck[deck.Count-1-i];return new Slot{Position=i,CardId=known.Contains(c.Id)?(int?)c.Id:null};}).ToArray(),Holes=holes.Select(h=>h.ToArray()).ToArray(),Board=board.ToArray(),NextSeat=Phase==Phase.Hole?NextSeat:-1,Inspecting=Inspecting,Stacks=(int[])Bets.Stacks.Clone()};}
 public bool TryStartAction(Command c,out string error){return TryAction(c,false,false,out error);}
 internal bool CanPerformSleight(Command c,out string error){return TryAction(c,true,true,out error);}
 internal bool CompleteSleight(Command c,out string error){return TryAction(c,true,false,out error);}
 internal void ReportFailedSleight(Skill skill,float exposure){
  if(!Inspecting&&Phase!=Phase.Finished&&Phase!=Phase.Failed)
   Emit("CheatCompleted",-1,exposure*(coverRemaining>0?.3f:1),skill);
 }
 bool TryAction(Command c,bool realTime,bool validateOnly,out string error){error=null;if(c==null){error="Missing command";return false;}if(Inspecting||Phase==Phase.Finished||Phase==Phase.Failed){error="Busy or stopped";return false;}bool normal=c.Skill==Skill.Deal||c.Skill==Skill.Advance;if(preparing&&(c.Skill==Skill.Deal||c.Skill==Skill.SecondDeal||c.Skill==Skill.BottomDeal||c.Skill==Skill.Advance)){error="Finish preparation first";return false;}if(expired&&!normal){error="Time expired";return false;}Action effect=null;float duration=0,exposure=0;int affected=c.Seat;
 switch(c.Skill){
 case Skill.PeekBottomSeven:if(deck.Count<7||deck.Skip(deck.Count-7).All(x=>known.Contains(x.Id)))break;var bottomSeven=deck.Skip(deck.Count-7).Select(x=>x.Id).ToArray();duration=4;exposure=4;effect=()=>{foreach(int x in bottomSeven)known.Add(x);};break;
 case Skill.PeekOne:if(c.Index<0||c.Index>=Math.Min(7,deck.Count))break;int id=deck[c.Index].Id;if(known.Contains(id))break;duration=1.2f;exposure=1;effect=()=>known.Add(id);break;
 case Skill.PeekThree:if(deck.Count<3||deck.Take(3).All(x=>known.Contains(x.Id)))break;var ids=deck.Take(3).Select(x=>x.Id).ToArray();duration=2;exposure=2;effect=()=>{foreach(int x in ids)known.Add(x);};break;
 case Skill.PeekBottom:if(deck.Count==0||known.Contains(deck.Last().Id))break;int bottom=deck.Last().Id;duration=1.2f;exposure=1;effect=()=>known.Add(bottom);break;
 case Skill.Deal:case Skill.SecondDeal:case Skill.BottomDeal:
 if(!Dealing)break;if(c.Skill!=Skill.Deal&&Phase==Phase.Flop)break;duration=c.Skill==Skill.Deal?(Phase==Phase.Hole?0.6f:Phase==Phase.Flop?1.6f:1f):c.Skill==Skill.SecondDeal?1.4f:1.8f;exposure=c.Skill==Skill.SecondDeal?2:c.Skill==Skill.BottomDeal?3:0;affected=Phase==Phase.Hole?NextSeat:-1;Skill ds=c.Skill;effect=()=>Deal(ds);break;
 case Skill.SortTop:if(c.Order==null||deck.Count<c.Order.Length||(c.Order.Length!=5&&c.Order.Length!=7)||!c.Order.OrderBy(x=>x).SequenceEqual(Enumerable.Range(0,c.Order.Length)))break;var order=(int[])c.Order.Clone();duration=2;exposure=3;effect=()=>{var cards=deck.Take(order.Length).ToArray();for(int i=0;i<order.Length;i++)deck[i]=cards[order[i]];};break;
 case Skill.Cut:if(c.Index<=0||c.Index>=deck.Count)break;int cut=c.Index;duration=1.5f;exposure=1;effect=()=>{var cards=deck.Take(cut).ToArray();deck.RemoveRange(0,cut);deck.AddRange(cards);};break;
 case Skill.SwapHole:if(c.SourceIndex<0||c.SourceIndex>=Math.Min(7,deck.Count))break;int sourceHole=c.SourceIndex;if((Phase!=Phase.Betting&&Phase!=Phase.Hole)||street!=0||c.Seat<0||c.Seat>2||c.Index<0||c.Index>=holes[c.Seat].Count)break;int s=c.Seat,h=c.Index;duration=2.5f;exposure=5;effect=()=>{Card old=holes[s][h];holes[s][h]=deck[sourceHole];deck[sourceHole]=old;};break;
 case Skill.SwapBoard:if(c.SourceIndex<0||c.SourceIndex>=Math.Min(7,deck.Count))break;int sourceBoard=c.SourceIndex;if(Phase!=Phase.Betting||street==0||c.Index<0||c.Index>=board.Count||(!WholeHandClock&&betActed))break;int b=c.Index;duration=3;exposure=8;affected=-1;effect=()=>{Card old=board[b];board[b]=deck[sourceBoard];known.Add(board[b].Id);known.Add(old.Id);deck[sourceBoard]=old;};break;
 case Skill.PeekSeven:if(deck.Count<7||deck.Take(7).All(x=>known.Contains(x.Id)))break;var seven=deck.Take(7).Select(x=>x.Id).ToArray();duration=4;exposure=4;effect=()=>{foreach(int x in seven)known.Add(x);};break;
 case Skill.PeekHole:if(c.Seat<0||c.Seat>2||c.Index<0||c.Index>=holes[c.Seat].Count)break;int holeId=holes[c.Seat][c.Index].Id;if(known.Contains(holeId))break;duration=1.8f;exposure=3;effect=()=>known.Add(holeId);break;
 case Skill.BuryTop:if(deck.Count<2)break;duration=1;exposure=1;effect=()=>{Card top=Take(0);deck.Add(top);};break;
 case Skill.ExchangeEnds:if(deck.Count<2)break;duration=1.5f;exposure=3;effect=()=>{Card top=deck[0];deck[0]=deck[deck.Count-1];deck[deck.Count-1]=top;};break;
 case Skill.Distract:if(distractionsLeft<=0||distractionRemaining>0)break;duration=2.5f;effect=()=>{distractionsLeft--;distractionRemaining=distractionCooldown;Emit("DistractionCompleted",-1,0,Skill.Distract);};break;
 case Skill.PresentStash:if(!stash.HasValue)break;duration=.4f;exposure=1;effect=()=>{};break;
 case Skill.PeekStash:if(!stash.HasValue||known.Contains(stash.Value.Id))break;int heldId=stash.Value.Id;duration=1.2f;exposure=1;effect=()=>known.Add(heldId);break;
 case Skill.DealStash:if(preparing||!Dealing||!stash.HasValue)break;duration=1.5f;exposure=3;effect=()=>Deal(Skill.Deal,-2);break;
 case Skill.ControlledCommunity:if(preparing||(Phase!=Phase.Flop&&Phase!=Phase.Turn&&Phase!=Phase.River)||c.Index<0||c.Index>=deck.Count)break;int communitySource=c.Index;duration=2;exposure=3;effect=()=>Deal(Skill.Deal,communitySource);break;
 case Skill.ControlledDeal:if(preparing||Phase!=Phase.Hole||c.Index<0||c.Index>=deck.Count)break;int selected=c.Index;duration=1.8f;exposure=3;effect=()=>Deal(Skill.Deal,selected);break;
 case Skill.StartHand:if(!preparing)break;duration=.1f;effect=()=>{preparing=false;BeginWindow(HoleSeconds);};break;
 case Skill.Shuffle:case Skill.PreserveShuffle:if(!preparing)break;bool preserve=c.Skill==Skill.PreserveShuffle;duration=preserve?4:3;exposure=preserve?3:0;effect=()=>{ShuffleDone=true;var random=new Random(deck.Select(x=>x.Id).Aggregate(17,(hash,next)=>unchecked(hash*31+next)));int first=preserve?Math.Min(5,deck.Count):0;for(int i=deck.Count-1;i>first;i--){int j=random.Next(first,i+1);Card card=deck[i];deck[i]=deck[j];deck[j]=card;}if(!preserve){known.RemoveWhere(unknownId=>!marked.Contains(unknownId)&&(!stash.HasValue||stash.Value.Id!=unknownId));}};break;
 case Skill.StashTop:if(c.Index<0||c.Index>=Math.Min(7,deck.Count))break;int stashIndex=c.Index;duration=2;exposure=4;effect=()=>{Card card=deck[stashIndex];if(stash.HasValue)deck[stashIndex]=stash.Value;else deck.RemoveAt(stashIndex);stash=card;};break;
 case Skill.SwapStashHole:if(!stash.HasValue||(Phase!=Phase.Betting&&Phase!=Phase.Hole)||(!WholeHandClock&&betActed)||street!=0||c.Seat<0||c.Seat>2||c.Index<0||c.Index>=holes[c.Seat].Count)break;int ss=c.Seat,sh=c.Index;duration=2;exposure=5;effect=()=>{Card old=holes[ss][sh];holes[ss][sh]=stash.Value;stash=old;};break;
 case Skill.MarkCard:if(marked.Count>=3||c.Index<0||c.Index>=Math.Min(7,deck.Count)||!known.Contains(deck[c.Index].Id)||marked.Contains(deck[c.Index].Id))break;int mark=deck[c.Index].Id;duration=1.5f;exposure=2;effect=()=>marked.Add(mark);break;
 case Skill.PartnerReport:if(partnerSeat<0||holes[partnerSeat].Count==0)break;int reporter=partnerSeat;duration=1;exposure=1;effect=()=>{foreach(Card card in holes[reporter])known.Add(card.Id);};break;
 case Skill.PartnerCover:if(partnerSeat<0||coversLeft<=0)break;duration=1;exposure=2;effect=()=>{coversLeft--;coverRemaining=8;Emit("CoverStarted",partnerSeat,0,Skill.PartnerCover);};break;
 case Skill.PartnerSignal:if(partnerSeat<0||c.Index<0||c.Index>3)break;string intent=new[]{"Hold","Call","Raise","Fold"}[c.Index];duration=.6f;exposure=1;effect=()=>partnerIntent=intent;break;
 case Skill.Advance:if(Phase!=Phase.Betting||!Bets.Complete)break;duration=0.01f;effect=Advance;break;
 }
 if(effect==null){error="Invalid target, phase, or already known";return false;}
 // Hole replacement is permitted only before anyone acts in preflop: handled via explicit gate.
 if(c.Skill==Skill.SwapHole&&betActed&&!WholeHandClock){error="Betting already started";return false;}
 
 bool wasPreparing=preparing;
 float cost=realTime||(expired&&normal)?0:duration*(IsPrecisionAction(c.Skill)?workMultiplier:1);
 float budget=wasPreparing?prepRemaining:Remaining;
 if(cost>budget+.00001f||(realTime&&budget<=0)){error="Not enough time";return false;}
 if(validateOnly)return true;
 if(wasPreparing){prepRemaining=Math.Max(0,prepRemaining-cost);if(WholeHandClock)Remaining=Math.Max(0,Remaining-cost);}else Remaining=Math.Max(0,Remaining-cost);
 lastCost=cost;lastSkill=c.Skill.ToString();activeIndex=c.Index;actionSkill=c.Skill;
 effect();completedActions++;
 if(exposure>0)Emit("CheatCompleted",affected,exposure*(coverRemaining>0&&c.Skill!=Skill.PartnerCover?.3f:1),c.Skill);
 if(wasPreparing&&prepRemaining<=0&&preparing){preparing=false;BeginWindow(HoleSeconds);Emit("PreparationEnded",-1,0,Skill.StartHand);}
 if(!wasPreparing&&Remaining<=0&&!expired){expired=true;windowOpen=false;Emit("TimeExpired",-1,0,Skill.Advance);}
 return true;}

 static bool IsPrecisionAction(Skill skill)
 {
  switch(skill)
  {
   case Skill.PeekOne: case Skill.PeekThree: case Skill.PeekBottom: case Skill.PeekSeven:
   case Skill.PeekHole: case Skill.PeekStash: case Skill.SortTop: case Skill.ExchangeEnds:
   case Skill.SwapHole: case Skill.SwapBoard: case Skill.StashTop: case Skill.SwapStashHole:
    return true;
   default:
    return false;
  }
 }
 bool betActed;
 void Deal(Skill skill,int source=-1){if(Phase!=Phase.Hole){Card? chosen=source==-2?stash:source>=0?(Card?)Take(source):null;if(source==-2)stash=null;burn.Add(Take(0));int count=Phase==Phase.Flop?3:1;for(int n=0;n<count;n++){Card revealed=n==0&&chosen.HasValue?chosen.Value:Take(skill==Skill.SecondDeal?1:skill==Skill.BottomDeal?deck.Count-1:0);board.Add(revealed);known.Add(revealed.Id);}street++;Bets.StartStreet(dealer);}
 else{holes[NextSeat].Add(source==-2?stash.Value:Take(source>=0?source:skill==Skill.SecondDeal?1:skill==Skill.BottomDeal?deck.Count-1:0));if(source==-2)stash=null;dealt++;if(dealt==6)Bets.StartPreflop(dealer);}
 idle=0;Emit("DealCompleted",-1,0,skill);if(dealt==6){Phase=Phase.Betting;betActed=false;BeginWindow(AdjustmentSeconds);if(!UseAdjustmentWindow)CloseOperationWindow();}}
 void Advance(){if(Bets.Folded.Count(x=>!x)==1||street==3){Finish();return;}Phase=street==0?Phase.Flop:street==1?Phase.Turn:Phase.River;BeginWindow(CommunitySeconds);}
 void Finish(){Awards=Bets.Settle(holes.Select(h=>h.ToArray()).ToArray(),board.ToArray(),dealer);var live=Enumerable.Range(0,3).Where(i=>!Bets.Folded[i]).ToArray();if(live.Length==1)Winners=live;else{var values=live.ToDictionary(i=>i,i=>Poker.Evaluate(holes[i].Concat(board)));var best=values.Values.Aggregate((a,b)=>a.CompareTo(b)>=0?a:b);Winners=live.Where(i=>values[i].CompareTo(best)==0).ToArray();}Phase=Phase.Finished;windowOpen=false;Remaining=0;Emit("RoundFinished",-1,0,Skill.Advance);}
 public void SubmitBet(BetDecision decision){if(Phase!=Phase.Betting||Inspecting)throw new InvalidOperationException("Cannot bet now");if(windowOpen)CloseOperationWindow();Bets.Act(decision);betActed=true;if(Bets.Folded.Count(x=>!x)==1)Finish();}
 public BetContext GetBetContext(){return Bets.Context(holes[Bets.Actor].ToArray(),board.ToArray());}
 public void RequestInspection(){if(Phase!=Phase.Finished&&Phase!=Phase.Failed)Inspecting=true;}
 public void ResolveInspection(bool caught){if(!Inspecting)throw new InvalidOperationException();Inspecting=false;if(caught){Phase=Phase.Failed;windowOpen=false;Remaining=0;} }
 public void Tick(float dt){if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<0)throw new ArgumentException("dt");if(Inspecting||Phase==Phase.Finished||Phase==Phase.Failed)return;
 distractionRemaining=Math.Max(0,distractionRemaining-dt);
 coverRemaining=Math.Max(0,coverRemaining-dt);
 if(preparing&&WholeHandClock){Remaining=Math.Max(0,Remaining-dt);prepRemaining=Math.Min(prepRemaining,Remaining);}
 if(preparing){prepRemaining=Math.Max(0,prepRemaining-dt);if(prepRemaining<=0){preparing=false;BeginWindow(HoleSeconds);Emit("PreparationEnded",-1,0,Skill.StartHand);}return;}
 if(!WholeHandClock&&!windowOpen&&Phase==Phase.Betting&&!AutoCompleteAfterTimeout)return;
 float elapsed=Math.Min(dt,Remaining);float before=idle;idle+=elapsed;float exposure=IdleIntegral(idle)-IdleIntegral(before);Remaining=Math.Max(0,Remaining-elapsed);
 if(Remaining<=0&&!expired){expired=true;windowOpen=false;Emit("TimeExpired",-1,0,Skill.Advance);}
 if(exposure>0&&!expired)Emit("Delay",-1,exposure*(coverRemaining>0?.3f:1),Skill.Advance);
 if(AutoCompleteAfterTimeout&&expired&&!Inspecting&&Phase!=Phase.Finished&&Phase!=Phase.Failed){if(Phase==Phase.Betting){if(Bets.Complete)Advance();else SubmitBet(new BetDecision(BetKind.CheckCall));}else Deal(Skill.Deal);}
 }

 static float IdleIntegral(float t){return Math.Max(0,Math.Min(t,25)-12)*0.2f+Math.Max(0,t-25)*0.4f;}
}
public sealed class SuspicionAdapter {
 public readonly float[] Values=new float[3];public readonly float[] Sensitivity={1,1,1};readonly DealerGame game;
 public SuspicionAdapter(DealerGame game){this.game=game;game.Event+=OnEvent;}
 void OnEvent(GameEvent e){if(e.Kind!="Delay"&&e.Kind!="CheatCompleted")return;for(int i=0;i<3;i++){Values[i]=Math.Min(100,Values[i]+e.Exposure*Sensitivity[i]);}if(Values.Any(x=>x>=85)&&!game.Inspecting)game.RequestInspection();}
 public void Resolve(bool caught){if(!caught)for(int i=0;i<3;i++)Values[i]=Math.Min(Values[i],50);game.ResolveInspection(caught);}
}
}
