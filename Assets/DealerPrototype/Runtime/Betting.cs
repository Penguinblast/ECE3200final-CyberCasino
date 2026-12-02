using System;
using System.Linq;
using System.Collections.Generic;
namespace DealerPrototype {
public enum BetKind { Fold, CheckCall, RaiseTo }
public struct BetDecision { public BetKind Kind; public int Amount; public BetDecision(BetKind kind,int amount=0){Kind=kind;Amount=amount;} }
public sealed class BetContext {
 public int Seat,Stack,StreetContribution,ToCall,MinimumRaiseTo,Pot; public bool CanRaise;
 public Card[] Hole,Board; public HandValue CurrentHand;
}
public interface IBetStrategy { BetDecision Decide(BetContext context); }
public sealed class CallingStrategy:IBetStrategy {public BetDecision Decide(BetContext c){return new BetDecision(BetKind.CheckCall);} }
public sealed class Betting {
 public readonly int[] Stacks,Committed,Street; public readonly bool[] Folded;
 bool settled; readonly bool[] pending; readonly int[] lastActed; int current,minimum=20; public int Actor{get;private set;} public bool Complete{get;private set;}
 public Betting(int[] stacks){if(stacks.Length!=3||stacks.Any(x=>x<=0))throw new ArgumentException("Three positive stacks required");Stacks=(int[])stacks.Clone();Committed=new int[3];Street=new int[3];Folded=new bool[3];pending=new bool[3];lastActed=new int[3];}
 void Pay(int s,int n){Stacks[s]-=n;Committed[s]+=n;Street[s]+=n;}
 public void StartPreflop(int dealer){Pay((dealer+1)%3,Math.Min(10,Stacks[(dealer+1)%3]));Pay((dealer+2)%3,Math.Min(20,Stacks[(dealer+2)%3]));current=20;minimum=20;Begin((dealer+3)%3);}
 public void StartStreet(int dealer){Array.Clear(Street,0,3);current=0;minimum=20;Begin((dealer+1)%3);}
 void Begin(int first){for(int i=0;i<3;i++){pending[i]=!Folded[i]&&Stacks[i]>0;lastActed[i]=-1;}Complete=false;Choose(first);}
 void Choose(int start){if(Folded.Count(x=>!x)<=1){Complete=true;Actor=-1;return;}var active=Enumerable.Range(0,3).Where(i=>!Folded[i]&&Stacks[i]>0).ToArray();if(active.Length<=1){if(active.Length==0||Street[active[0]]>=current){Complete=true;Actor=-1;return;}}
 for(int n=0;n<3;n++){int i=(start+n)%3;if(pending[i]&&!Folded[i]&&Stacks[i]>0){Actor=i;return;}}Complete=true;Actor=-1;}
 public BetContext Context(Card[] hole,Card[] board){int s=Actor;if(Complete)throw new InvalidOperationException();return new BetContext{Seat=s,Stack=Stacks[s],StreetContribution=Street[s],ToCall=Math.Max(0,current-Street[s]),MinimumRaiseTo=current+minimum,Pot=Committed.Sum(),CanRaise=(lastActed[s]<0||current-lastActed[s]>=minimum)&&Enumerable.Range(0,3).Any(i=>i!=s&&!Folded[i]&&Stacks[i]>0),Hole=(Card[])hole.Clone(),Board=(Card[])board.Clone(),CurrentHand=board.Length>=3?Poker.Evaluate(hole.Concat(board)):null};}
 public void Act(BetDecision d){if(Complete)throw new InvalidOperationException("No actor");int s=Actor;int call=Math.Max(0,current-Street[s]);
 if(d.Kind==BetKind.Fold)Folded[s]=true;
 else if(d.Kind==BetKind.CheckCall)Pay(s,Math.Min(call,Stacks[s]));
 else if(d.Kind==BetKind.RaiseTo){int total=d.Amount;int max=Street[s]+Stacks[s];bool rights=lastActed[s]<0||current-lastActed[s]>=minimum;
 if(!rights||!Enumerable.Range(0,3).Any(i=>i!=s&&!Folded[i]&&Stacks[i]>0)||total<=current||total>max||(total<current+minimum&&total!=max))throw new ArgumentException("Illegal raise");int increment=total-current;Pay(s,total-Street[s]);current=total;if(increment>=minimum)minimum=increment;for(int i=0;i<3;i++)if(i!=s&&!Folded[i]&&Stacks[i]>0&&Street[i]<current)pending[i]=true;
 }else throw new ArgumentException("Unknown action");pending[s]=false;lastActed[s]=current;Choose((s+1)%3);}
 public int[] Settle(Card[][] holes,Card[] board,int dealer){if(!Complete||settled)throw new InvalidOperationException("Betting unfinished or already settled");int[] awards=new int[3];int previous=0;foreach(int level in Committed.Where(x=>x>0).Distinct().OrderBy(x=>x)){var contributors=Enumerable.Range(0,3).Where(i=>Committed[i]>=level).ToArray();int pot=(level-previous)*contributors.Length;previous=level;
 if(contributors.Length==1){awards[contributors[0]]+=pot;continue;}var eligible=contributors.Where(i=>!Folded[i]).ToArray();if(eligible.Length==0)throw new InvalidOperationException("Pot without eligible seat");int[] winners;
 if(eligible.Length==1)winners=eligible;else{var values=eligible.ToDictionary(i=>i,i=>Poker.Evaluate(holes[i].Concat(board)));var best=values.Values.Aggregate((a,b)=>a.CompareTo(b)>=0?a:b);winners=eligible.Where(i=>values[i].CompareTo(best)==0).ToArray();}
 foreach(int i in winners)awards[i]+=pot/winners.Length;int remainder=pot%winners.Length;for(int n=1;n<=3&&remainder>0;n++){int i=(dealer+n)%3;if(winners.Contains(i)){awards[i]++;remainder--;}}
 }for(int i=0;i<3;i++)Stacks[i]+=awards[i];settled=true;return awards;}
}
}

