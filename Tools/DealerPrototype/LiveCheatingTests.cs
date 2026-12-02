using System;
using System.Linq;
using DealerPrototype;
static class LiveCheatingTests {
 static int checks;
 static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
 static void Run(DealerGame game,Command command,float seconds){string error;Check(game.TryStartAction(command,out error),error);game.Tick(seconds);}
 static DealerGame Fixture(){return new DealerGame(1,0,null,Enumerable.Range(0,52));}
 static void Complete(DealerGame game){for(int n=0;n<100&&game.Phase!=Phase.Finished;n++){
  if(game.Phase==Phase.Betting){if(game.Bets.Complete)Run(game,new Command{Skill=Skill.Advance},.02f);else game.SubmitBet(new BetDecision(BetKind.CheckCall));}
  else Run(game,new Command{Skill=Skill.Deal},2);
 }Check(game.Phase==Phase.Finished,"Round must finish");}
 public static void Main(){
 var game=Fixture();Check(game.GetSnapshot().Holes.All(h=>h.Length==0),"No automatic initial deal");game.Tick(1);Check(game.GetSnapshot().Holes.All(h=>h.Length==0),"Thinking must not deal");Check(game.Remaining==74,"Thinking consumes real time");
 Run(game,new Command{Skill=Skill.PeekOne,Index=0},1.2f);Check(game.GetSnapshot().Top[0].CardId==0,"Peek reveals selected top card");
 Run(game,new Command{Skill=Skill.SecondDeal},1.4f);Check(game.GetSnapshot().Holes[1][0].Id==1,"Second dealing changes delivered card");Check(game.GetSnapshot().Top[0].CardId==0,"Known first card stays in deck");
 Run(game,new Command{Skill=Skill.PeekBottom},1.2f);Check(game.GetSnapshot().Bottom[0].CardId==51,"Bottom reveals actual bottom");
 Run(game,new Command{Skill=Skill.BottomDeal},1.8f);Check(game.GetSnapshot().Holes[2][0].Id==51,"Bottom deal moves actual card");
 Run(game,new Command{Skill=Skill.SortTop,Order=new[]{1,0,2,3,4}},3);Check(game.GetSnapshot().Top[1].CardId==0,"Knowledge follows sorted card");
 string error;Check(game.TryStartAction(new Command{Skill=Skill.PeekThree},out error),"Begin peek");Check(!game.TryStartAction(new Command{Skill=Skill.Deal},out error),"Concurrent dealing blocked");game.Tick(3);Complete(game);
 var normal=Fixture();Complete(normal);Check(normal.Winners.SequenceEqual(new[]{0}),"Baseline winner");
 var altered=Fixture();for(int i=0;i<6;i++)Run(altered,new Command{Skill=Skill.Deal},.6f);
 Run(altered,new Command{Skill=Skill.SwapHole,Seat=1,Index=1},3.5f);Check(!altered.GetSnapshot().VisibleHoles[1][1].CardId.HasValue,"Blind replacement remains hidden");Complete(altered);Check(altered.Winners.SequenceEqual(new[]{1}),"Real card replacement must change final winner");
 var timed=Fixture();timed.Tick(74);Check(timed.TryStartAction(new Command{Skill=Skill.PeekThree},out error),"Near deadline action starts");timed.Tick(1);Check(timed.GetSnapshot().Top.All(x=>!x.CardId.HasValue),"Incomplete peek cancelled on timeout");for(int i=0;i<40&&timed.Phase!=Phase.Finished;i++)timed.Tick(.1f);Check(timed.Phase==Phase.Finished,"Timeout completes normal play");
 var inspected=Fixture();inspected.RequestInspection();inspected.Tick(10);Check(inspected.Remaining==75,"Inspection pauses clock");Check(!inspected.TryStartAction(new Command{Skill=Skill.Deal},out error),"Inspection blocks operations");inspected.ResolveInspection(true);Check(inspected.Phase==Phase.Failed,"Confirmed inspection fails hand");
 var hidden=Fixture();Run(hidden,new Command{Skill=Skill.Deal},.6f);Check(!hidden.GetSnapshot().VisibleHoles[1][0].CardId.HasValue,"Unseen dealt card stays hidden");Run(hidden,new Command{Skill=Skill.PeekHole,Seat=1,Index=0},1.8f);Check(hidden.GetSnapshot().VisibleHoles[1][0].CardId==0,"Explicit hole peek reveals only chosen card");
 var tracked=Fixture();Run(tracked,new Command{Skill=Skill.PeekOne},1.2f);Run(tracked,new Command{Skill=Skill.Deal},.6f);Check(tracked.GetSnapshot().VisibleHoles[1][0].CardId==0,"Known card remains known after dealing");
 var control=Fixture();Run(control,new Command{Skill=Skill.PeekOne},1.2f);Run(control,new Command{Skill=Skill.BuryTop},1);Check(control.GetSnapshot().Bottom[0].CardId==0,"Bury moves known card to bottom");Run(control,new Command{Skill=Skill.ExchangeEnds},1.5f);Check(control.GetSnapshot().Top[0].CardId==0,"End exchange retrieves buried card");
 var progress=Fixture();Check(progress.TryStartAction(new Command{Skill=Skill.PeekSeven},out error),"Peek seven starts");progress.Tick(2);Check(Math.Abs(progress.GetSnapshot().ActionProgress-.5f)<.01f&&progress.GetSnapshot().Top.All(x=>!x.CardId.HasValue),"Halfway progress cannot reveal faces early");progress.Tick(2);Check(progress.GetSnapshot().Top.All(x=>x.CardId.HasValue),"Seven revealed on completion");
 Run(progress,new Command{Skill=Skill.Distract},2.5f);Run(progress,new Command{Skill=Skill.Distract},2.5f);Check(progress.GetSnapshot().DistractionsLeft==0&&!progress.TryStartAction(new Command{Skill=Skill.Distract},out error),"Distraction limited to twice per hand");
 var relaxed=Fixture();float accumulated=0;relaxed.Event+=e=>{if(e.Kind=="Delay")accumulated+=e.Exposure;};relaxed.Tick(12);Check(accumulated==0,"Twelve-second thought grace");relaxed.Tick(3);Check(Math.Abs(accumulated-.6f)<.01f,"Gentler delay alertness");
 Console.WriteLine("PASS: "+checks+" live-cheating checks");
 }
}
