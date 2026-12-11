using System;
using System.Linq;
namespace DealerPrototype {
public sealed class BetActionNotice {
 public int Seat,Paid,RaiseTo;public string Label;public BetKind Kind;public int BoardCount;
}
// Presentation-aware scheduling. At most ONE decision per interval, even with a large dt.
public sealed class PacedRoundDriver {
 readonly DealerGame game;readonly Func<BetContext,BetDecision> decide;
 float wait;Phase previous;int previousBoard=-1,raises;bool started;
 public float DecisionDelay=1.5f,StreetGrace=3f;
 public event Action<BetActionNotice> BetActed;
 public PacedRoundDriver(DealerGame game,Func<BetContext,BetDecision> strategy){this.game=game;decide=strategy;game.AutoCompleteAfterTimeout=false;}
 public void Tick(float dt){Tick(dt,false);}
 internal void Tick(float dt,bool deferStreetAdvance){
  var before=game.GetSnapshot();game.Tick(dt);var snapshot=game.GetSnapshot();
  if(snapshot.Preparing||snapshot.Inspecting||snapshot.Phase==Phase.Finished||snapshot.Phase==Phase.Failed)return;
  // Expiry finishes only this dealing stage; betting remains paced one guest at a time.
  if(snapshot.Phase!=Phase.Betting&&snapshot.Remaining<=0){
   Phase dealingPhase=snapshot.Phase;int limit=dealingPhase==Phase.Hole?6:1;
   for(int i=0;i<limit&&game.Phase==dealingPhase;i++){string reason;if(!game.TryStartAction(new Command{Skill=Skill.Deal},out reason))break;}
   return;
  }
  if(!started||previous!=snapshot.Phase||previousBoard!=snapshot.Board.Length){started=true;previous=snapshot.Phase;previousBoard=snapshot.Board.Length;wait=snapshot.Phase==Phase.Betting?StreetGrace:DecisionDelay;raises=0;return;}
  if(snapshot.Phase==Phase.Betting&&snapshot.WindowOpen&&!game.WholeHandClock){wait=DecisionDelay;return;}
  if(before.ActionRemaining>0||snapshot.ActionRemaining>0){wait=Math.Max(wait,DecisionDelay);return;}
  wait-=dt;if(wait>0)return;wait=DecisionDelay;
  if(snapshot.Phase==Phase.Betting){if(game.Bets.Complete){if(deferStreetAdvance)return;string error;game.TryStartAction(new Command{Skill=Skill.Advance},out error);}else Act();}

 }
 void Act(){var context=game.GetBetContext();var decision=decide==null?new BetDecision(BetKind.CheckCall):decide(context);
  if(decision.Kind==BetKind.RaiseTo&&(!context.CanRaise||raises>=3))decision=new BetDecision(BetKind.CheckCall);
  int seat=context.Seat,oldStack=game.Bets.Stacks[seat],oldStreet=game.Bets.Street[seat];
  try{game.SubmitBet(decision);}catch(ArgumentException){decision=new BetDecision(BetKind.CheckCall);game.SubmitBet(decision);}
  int paid=oldStack-game.Bets.Stacks[seat];string label=decision.Kind==BetKind.Fold?"FOLD":decision.Kind==BetKind.RaiseTo?(context.ToCall==0?"BET ":"RAISE TO ")+game.Bets.Street[seat]:paid==0?"CHECK":"CALL "+paid;
  if(decision.Kind!=BetKind.Fold&&game.Bets.Stacks[seat]==0)label="ALL-IN "+game.Bets.Street[seat];
  if(decision.Kind==BetKind.RaiseTo)raises++;
  var notify=BetActed;if(notify!=null)notify(new BetActionNotice{Seat=seat,Paid=paid,RaiseTo=oldStreet+paid,Kind=decision.Kind,Label=label,BoardCount=context.Board.Length});
 }
}
// Prototype strategy: exact current hand, uncertain opponents, personality-weighted aggression.
public sealed class PersonalityBetStrategy:IBetStrategy {
 readonly Random random;readonly float aggression;
 public PersonalityBetStrategy(int seed,float aggression){random=new Random(seed);this.aggression=Math.Max(0,Math.Min(1,aggression));}
 public BetDecision Decide(BetContext c){float strength;
  if(c.Board.Length<3){int hi=c.Hole.Max(x=>x.Rank),lo=c.Hole.Min(x=>x.Rank);strength=hi==lo?.55f+hi/40f:(hi+lo)/48f+(c.Hole[0].Suit==c.Hole[1].Suit?.08f:0);}
  else strength=new[]{.16f,.36f,.55f,.65f,.78f,.84f,.9f,.96f,1f}[c.CurrentHand.Category];
  float price=c.ToCall/(float)Math.Max(1,c.Pot+c.ToCall);
  if(c.ToCall>0&&strength<price+.15f*(1-aggression)&&random.NextDouble()>.12+aggression*.2)return new BetDecision(BetKind.Fold);
  int total=c.Stack+c.StreetContribution; // Context.Stack excludes this street's committed amount.
  if(c.CanRaise&&strength>.35f&&random.NextDouble()<aggression*strength&&c.MinimumRaiseTo<=total)
   return new BetDecision(BetKind.RaiseTo,c.MinimumRaiseTo);
  return new BetDecision(BetKind.CheckCall);
 }
}
}
