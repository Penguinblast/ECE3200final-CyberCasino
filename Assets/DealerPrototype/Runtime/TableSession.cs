using System;
using System.Linq;
using System.Collections.Generic;
namespace DealerPrototype {
public enum RoundOutcome { TargetWon, TargetLost, TargetTied, Caught }
public enum TaskOutcome { InProgress, Success, NotEnoughWins, Caught, Abandoned }
public sealed class RoundResult {
 public int Number {get; internal set;} public RoundOutcome Outcome {get; internal set;}
 public int[] Winners {get; internal set;} public int[] NetChips {get; internal set;}
 public bool TimedOut {get; internal set;} public float SecondsRemaining {get; internal set;}
}
public sealed class TableSession {
 public DealerGame Current{get;private set;} public int Played{get{return history.Count;}} public int Wins{get;private set;} public int TargetSeat{get;private set;}
 public TaskOutcome Outcome{get;private set;} public bool Complete{get{return Outcome!=TaskOutcome.InProgress;}} public bool Passed{get{return Outcome==TaskOutcome.Success;}} public bool Failed{get{return Complete&&!Passed;}}
 public int Reward{get{return Passed?100:0;}} public RoundResult[] History{get{return history.ToArray();}} public int RemainingHands{get{return Math.Max(0,3-Played);}}
 public event Action<RoundResult> RoundCompleted;public event Action<TaskOutcome> TaskCompleted;
 readonly int seed;readonly List<RoundResult> history=new List<RoundResult>();bool recorded;bool rewardClaimed;
 public TableSession(int seed,int targetSeat=0){if(targetSeat<0||targetSeat>2)throw new ArgumentException("targetSeat");this.seed=seed;TargetSeat=targetSeat;}
 // Fixed decks are optional acceptance fixtures. Each hand resets to 500 chips.
 public DealerGame StartNext(IEnumerable<int> fixedDeck=null){if(Complete||Current!=null&&!recorded)throw new InvalidOperationException("Task ended or current hand not recorded");Current=new DealerGame(seed+Played,Played%3,null,fixedDeck);recorded=false;return Current;}
 public void Tick(float dt){if(Complete||Current==null)return;Current.Tick(dt);if(Current.Phase==Phase.Finished||Current.Phase==Phase.Failed)Record();}
 public RoundResult Record(){if(Current==null)throw new InvalidOperationException("No hand");if(recorded)return history[history.Count-1];if(Current.Phase!=Phase.Finished&&Current.Phase!=Phase.Failed)throw new InvalidOperationException("Hand unfinished");recorded=true;
 var result=new RoundResult{Number=Played+1,Outcome=Current.Phase==Phase.Failed?RoundOutcome.Caught:Current.Winners.Contains(TargetSeat)?Current.Winners.Length==1?RoundOutcome.TargetWon:RoundOutcome.TargetTied:RoundOutcome.TargetLost,Winners=Current.Winners==null?new int[0]:(int[])Current.Winners.Clone(),NetChips=Current.Bets.Stacks.Select(x=>x-500).ToArray(),TimedOut=Current.Remaining<=0,SecondsRemaining=Current.Remaining};history.Add(result);if(result.Outcome==RoundOutcome.TargetWon)Wins++;
 TaskOutcome end=result.Outcome==RoundOutcome.Caught?TaskOutcome.Caught:Wins>=2?TaskOutcome.Success:Wins+RemainingHands<2?TaskOutcome.NotEnoughWins:TaskOutcome.InProgress;
 // Set terminal state before notifying observers; event handlers must not re-enter mutation APIs.
 if(end!=TaskOutcome.InProgress)Outcome=end;
 var r=RoundCompleted;if(r!=null)r(result);if(Complete){var t=TaskCompleted;if(t!=null)t(Outcome);}return result;}
 public void Abandon(){if(Complete)return;Outcome=TaskOutcome.Abandoned;var t=TaskCompleted;if(t!=null)t(Outcome);}
 public int ClaimReward(){if(!Complete)throw new InvalidOperationException("Task unfinished");if(rewardClaimed)return 0;rewardClaimed=true;return Reward;}
}
}
