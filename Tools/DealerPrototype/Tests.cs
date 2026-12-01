using System;
using System.Linq;
using DealerPrototype;
public static class Tests {
 static int checks;static void Assert(bool b,string m){checks++;if(!b)throw new Exception(m);}
 static Card C(int rank,int suit){return new Card(suit*13+rank-2);}
 static void Action(DealerGame g,Skill skill,int index=0,int seat=0){string e;Assert(g.TryStartAction(new Command{Skill=skill,Index=index,Seat=seat},out e),e);g.Tick(5);}
 public static void Main(string[] args){
 var wheel=Poker.Evaluate(new[]{C(14,0),C(2,1),C(3,2),C(4,3),C(5,0),C(9,1),C(10,2)});Assert(wheel.Category==4&&wheel.Kickers[0]==5,"Wheel");
 var full=Poker.Evaluate(new[]{C(14,0),C(14,1),C(14,2),C(13,0),C(13,1),C(13,2),C(2,0)});Assert(full.Category==6&&full.Kickers.SequenceEqual(new[]{14,13}),"Double trips");
 var g=new DealerGame(1);var snap=g.GetSnapshot();Assert(snap.Top.All(x=>x.CardId==null),"Initially hidden");Action(g,Skill.PeekOne);Assert(g.GetSnapshot().Top[0].CardId.HasValue,"Reveal");Action(g,Skill.SecondDeal);Assert(g.GetSnapshot().Top[0].CardId==snap.Top[0].CardId||g.GetSnapshot().Top[0].CardId.HasValue,"Known top retained");
 for(int i=0;i<5;i++)Action(g,Skill.Deal);Assert(g.Phase==Phase.Betting,"Six holes");Action(g,Skill.SwapHole);var strategy=new CallingStrategy();int guard=0;while(g.Phase!=Phase.Finished&&guard++<100){if(g.Phase==Phase.Betting){if(g.Bets.Complete)Action(g,Skill.Advance);else g.SubmitBet(strategy.Decide(g.GetBetContext()));}else Action(g,Skill.Deal);}Assert(g.Phase==Phase.Finished&&g.Bets.Stacks.Sum()==1500,"Full round and conservation");
 var timeout=new DealerGame(2);string error;timeout.Tick(74);Assert(timeout.TryStartAction(new Command{Skill=Skill.PeekThree},out error),"Start near timeout");timeout.Tick(1);Assert(timeout.GetSnapshot().Top.All(x=>x.CardId==null),"Unfinished reveal cancelled");for(int i=0;i<50&&timeout.Phase!=Phase.Finished;i++)timeout.Tick(0.1f);Assert(timeout.Phase==Phase.Finished,"Automatic timeout completion");
 var inspect=new DealerGame(3);inspect.RequestInspection();inspect.Tick(20);Assert(inspect.Remaining==75,"Inspection freezes");inspect.ResolveInspection(false);
 var bet=new Betting(new[]{100,200,300});bet.StartPreflop(0);bet.Act(new BetDecision(BetKind.RaiseTo,100));bet.Act(new BetDecision(BetKind.RaiseTo,200));bet.Act(new BetDecision(BetKind.CheckCall));Assert(bet.Complete,"All-in betting");
 var holes=new[]{new[]{C(14,0),C(14,1)},new[]{C(13,0),C(13,1)},new[]{C(12,0),C(12,1)}};var board=new[]{C(2,0),C(4,1),C(6,2),C(8,3),C(10,0)};var awards=bet.Settle(holes,board,0);Assert(awards.SequenceEqual(new[]{300,200,0})&&bet.Stacks.Sum()==600,"Side pots");
 // Short all-in must not reopen a previous caller's raise rights.
 var shortBet=new Betting(new[]{500,50,500});shortBet.StartPreflop(0);shortBet.Act(new BetDecision(BetKind.RaiseTo,40));shortBet.Act(new BetDecision(BetKind.RaiseTo,50));shortBet.Act(new BetDecision(BetKind.CheckCall));Assert(!shortBet.Context(holes[0],new Card[0]).CanRaise,"Short raise not reopened");
 if(args.Contains("--exhaustive")){long[] count=new long[9];for(int a=0;a<48;a++)for(int b=a+1;b<49;b++)for(int c=b+1;c<50;c++)for(int d=c+1;d<51;d++)for(int e=d+1;e<52;e++)count[Poker.Evaluate(new[]{new Card(a),new Card(b),new Card(c),new Card(d),new Card(e)}).Category]++;Assert(count.SequenceEqual(new long[]{1302540,1098240,123552,54912,10200,5108,3744,624,40}),"Exhaustive five-card histogram");}
  var fixture=new DealerGame(0,0,null,Enumerable.Range(0,52));for(int n=0;n<100&&fixture.Phase!=Phase.Finished;n++){if(fixture.Phase==Phase.Betting){if(fixture.Bets.Complete)Action(fixture,Skill.Advance);else fixture.SubmitBet(new BetDecision(BetKind.CheckCall));}else Action(fixture,Skill.Deal);}Assert(fixture.Winners.SequenceEqual(new[]{0}),"Fixed fixture is winnable"); var task=new TableSession(1);int terminalEvents=0;task.TaskCompleted+=x=>terminalEvents++;
 for(int hand=0;hand<2;hand++){var cards=Enumerable.Range(0,52).ToArray();int pos=(0-hand-1+3)%3;int tmp=cards[pos];cards[pos]=cards[2];cards[2]=tmp;tmp=cards[pos+3];cards[pos+3]=cards[5];cards[5]=tmp;task.StartNext(cards);for(int n=0;n<50&&!task.Complete&&task.Current.Phase!=Phase.Finished;n++)task.Tick(100);task.Record();}
 Assert(task.Passed&&task.Wins==2&&terminalEvents==1,"Task success once");Assert(task.ClaimReward()==100&&task.ClaimReward()==0,"Reward only once");Assert(task.History.All(x=>x.TimedOut),"Timeout is not automatic loss");
 var caughtTask=new TableSession(1);caughtTask.StartNext();caughtTask.Current.RequestInspection();caughtTask.Current.ResolveInspection(true);caughtTask.Tick(0);Assert(caughtTask.Failed&&caughtTask.Outcome==TaskOutcome.Caught&&caughtTask.History[0].Outcome==RoundOutcome.Caught,"Caught ends task");Assert(caughtTask.ClaimReward()==0,"No failed reward");
 var lostTask=new TableSession(1,2);for(int h=0;h<2;h++){lostTask.StartNext(Enumerable.Range(0,52));for(int n=0;n<50&&lostTask.Current.Phase!=Phase.Finished;n++)lostTask.Tick(100);lostTask.Record();}Assert(lostTask.Outcome==TaskOutcome.NotEnoughWins,"Impossible target fails early");
 var abandoned=new TableSession(1);abandoned.StartNext();abandoned.Abandon();float left=abandoned.Current.Remaining;abandoned.Tick(10);Assert(abandoned.Outcome==TaskOutcome.Abandoned&&abandoned.Current.Remaining==left,"Abandon freezes task"); var tiedTask=new TableSession(1);var tiedDeck=Enumerable.Range(0,52).ToArray();int[] boardSlots={7,8,9,11,13};for(int i=0;i<5;i++){int found=Array.IndexOf(tiedDeck,8+i);int old=tiedDeck[boardSlots[i]];tiedDeck[boardSlots[i]]=8+i;tiedDeck[found]=old;}tiedTask.StartNext(tiedDeck);for(int n=0;n<50&&tiedTask.Current.Phase!=Phase.Finished;n++)tiedTask.Tick(100);Assert(tiedTask.History[0].Outcome==RoundOutcome.TargetTied&&tiedTask.Wins==0,"Board royal flush ties all seats");Console.WriteLine("PASS: "+checks+" assertions");
 }
}



