using System;using System.Linq;using System.IO;using System.Reflection;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using CyberCasino.Poker;
[InitializeOnLoad] public static class RouletteTricksVerification {
 const string RunKey="Casino.RouletteTricksVerification";
 static RouletteTricksVerification(){EditorApplication.playModeStateChanged+=change=>{if(change==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(RunKey,false))EditorApplication.delayCall+=RunLive;};}
 static readonly BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 static readonly Type M=typeof(CasinoSession).Assembly.GetType("RouletteWheelMotion");
 static void C(bool ok,string reason){if(!ok)throw new Exception(reason);}
 static object NewMotion()=>M.GetConstructors(F)[0].Invoke(null);
 static T Get<T>(object o,string name)=>(T)o.GetType().GetProperty(name,F).GetValue(o);
 static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,F).Invoke(o,args);
 static int Spin(object motion,int seed,int kind,bool tilt,int sector,int shift=0,int? fixedTarget=null){
  M.GetField("<WheelAngle>k__BackingField",F).SetValue(motion,0f);UnityEngine.Random.InitState(seed);C((bool)Call(motion,"ConfigureBias",kind,sector,tilt),"Configure before spin");Call(motion,"ParkBall");Call(motion,"Launch");C(!(bool)Call(motion,"ConfigureBias",0,0,false),"Cannot reconfigure during a spin");bool used=false,steered=false;
  for(int i=0;i<1000;i++){
   if(fixedTarget.HasValue&&!steered&&Get<bool>(motion,"CanSteer")){C((bool)Call(motion,"SteerTo",fixedTarget.Value),"Legacy deterministic fixture");steered=true;}
   if(shift!=0&&!used&&Get<bool>(motion,"CanShift")){C((bool)Call(motion,"ShiftOnePocket",shift),"Late shift allowed");C(!(bool)Call(motion,"ShiftOnePocket",-shift),"One shift per spin");used=true;}
   var result=(int?)Call(motion,"Update",.02f);if(result.HasValue){C(result>=0&&result<33,"Valid physical pocket");C(!(bool)Call(motion,"ShiftOnePocket",1),"Cannot shift settled ball");if(shift!=0)C(used,"Landing window reached");return result.Value;}
  }throw new Exception("Physical roulette did not settle");
 }
 public static void Run(){
  EconomyReceptionVerification.Run();
  SessionState.SetBool(RunKey,true);
  EditorApplication.delayCall+=()=>{EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/CasinoFloor/CasinoLobby.unity");EditorApplication.EnterPlaymode();};
 }
 static void RunLive(){try{
  var activeNetwork=UnityEngine.Object.FindObjectOfType<CasinoNetwork>();if(activeNetwork)typeof(CasinoNetwork).GetProperty("Session",F).SetValue(activeNetwork,new CasinoSession(Path.Combine(Path.GetTempPath(),"wheel-live-"+Guid.NewGuid()+".json")));

  object motion=NewMotion();try{
   int baseline=Spin(motion,15,0,false,0);C(Spin(motion,15,0,false,0,1)==(baseline+1)%33,"Right shift is exactly one adjacent pocket");C(Spin(motion,15,0,false,0,-1)==(baseline+32)%33,"Left shift is exactly one adjacent pocket");C(Spin(motion,16,0,false,0,1,32)==0,"Wrap 32 to zero");C(Spin(motion,17,0,false,0,-1,0)==32,"Wrap zero to 32");
   foreach (string color in new[]{RouletteGame.Red,RouletteGame.Black,RouletteGame.Gray}){
    int natural=0, guided=0, enhanced=0;
    const int trials=120;
    for(int i=0;i<trials;i++){
     int sector=i%4;
     Call(motion,"SelectColor",null,false);
     if(RouletteGame.PocketColor(Spin(motion,20200+i,0,false,sector))==color)natural++;
     C((bool)Call(motion,"SelectColor",color,false),"Choose a color before launch");
     if(RouletteGame.PocketColor(Spin(motion,20200+i,0,false,sector))==color)guided++;
     if(RouletteGame.PocketColor(Spin(motion,20200+i,1,true,sector))==color)enhanced++;
    }
    Debug.Log($"ROULETTE_COLOR {color}: natural={natural}, guided={guided}, both={enhanced} / {trials}");
    C(natural<guided && guided<enhanced && enhanced<trials,"Color guidance must help without guaranteeing a win");
   }
   Call(motion,"SelectColor",null,false);
   int normal=0,ball=0,tilted=0,both=0,misses=0;const int count=80;
   for(int seed=0;seed<count;seed++){
    int p=Spin(motion,1000+seed,0,false,2);if(p>=16&&p<=23)normal++;
    p=Spin(motion,1000+seed,1,false,2);if(p>=16&&p<=23)ball++;
    p=Spin(motion,1000+seed,0,true,2);if(p>=16&&p<=23)tilted++;
    p=Spin(motion,1000+seed,1,true,2);if(p>=16&&p<=23)both++;else misses++;
   }
   Debug.Log("ROULETTE_BIAS_SAMPLE: normal="+normal+", ball="+ball+", tilt="+tilted+", both="+both+" / "+count);
   C(ball>normal&&tilted>normal&&both>normal,"Ball and tilt must measurably influence sector distribution");C(misses>0,"Bias is not guaranteed");
  }finally{Call(motion,"Dispose");}
  var nodes=UnityEngine.Object.FindObjectsOfType<CasinoAnchor>().ToDictionary(n=>n.anchorId);var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PokerTable/PokerHackView.prefab").GetComponent<PokerTableView>();var t=typeof(CasinoSession).Assembly.GetType("RouletteTable");object table=t.GetConstructors(F)[0].Invoke(null);var ledger=new CasinoSession(Path.Combine(Path.GetTempPath(),"roulette-tricks-"+Guid.NewGuid()+".json"));
  Call(table,"SetSceneAssets",(Sprite)typeof(PokerTableView).GetProperty("FeltSprite",F).GetValue(prefab),new[]{nodes["npc.guest1"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guest2"].GetComponent<SpriteRenderer>().sprite},null,null);Call(table,"Open",ledger);
  try{
   var game=(RouletteGame)t.GetField("game",F).GetValue(table);for(int i=0;i<8&&!game.CanSpin;i++)Call(table,"Tick",2f);C(game.CanSpin&&game.ConfirmedBets.Count>0,"Guests bet automatically");
   var wheel=new Rect(25,45,460,460);Call(table,"HandleTableGesture",EventType.KeyDown,Vector2.zero,0,KeyCode.D,wheel);C((int)t.GetField("sector",F).GetValue(table)==1,"Select favored region");
   Call(table,"HandleTableGesture",EventType.MouseDown,new Vector2(690,300),0,KeyCode.None,wheel);
   C((string)t.GetField("favoredColor",F).GetValue(table)==RouletteGame.Gray,"Gray click selects a color");
   Call(table,"HandleTableGesture",EventType.KeyDown,Vector2.zero,0,KeyCode.Q,wheel);Call(table,"HandleTableGesture",EventType.MouseDown,new Vector2(740,380),0,KeyCode.None,wheel);C((int)t.GetField("ballKind",F).GetValue(table)==1,"Q sleeve changes ball");
   Call(table,"HandleTableGesture",EventType.KeyDown,Vector2.zero,0,KeyCode.T,wheel);C((bool)t.GetField("tilted",F).GetValue(table)&&game.Snapshot.Guests.Any(g=>g.Alertness>0),"Tilt applies risk");
   C((bool)Call(table,"HandleSpinPointer",EventType.MouseDown,true),"Hub press");C((bool)Call(table,"HandleSpinPointer",EventType.MouseUp,true)&&game.WheelMoving,"Hub release launches");Call(table,"ToggleMenu");C(Get<bool>(table,"IsPaused"),"Gear pauses");Call(table,"Tick",1f);C(game.WheelMoving,"Pause does not settle");Call(table,"ToggleMenu");
   for(int i=0;i<800&&game.WheelMoving;i++)Call(table,"Tick",.02f);C(game.BetweenSpins&&game.LastNumber.HasValue,"Settlement completes");C(Get<bool>(table,"IsShowingResult"),"Payout visible before rewards");C(t.GetField("tableFelt",F).GetValue(table)!=null&&((Sprite[])t.GetField("portraits",F).GetValue(table)).All(p=>p!=null),"Poker scene art is available on table");C(((System.Collections.ICollection)t.GetField("chipFlights",F).GetValue(table)).Count>0,"Chips animate");
  }finally{Call(table,"Dispose");}
  object inspected=t.GetConstructors(F)[0].Invoke(null);var inspectLedger=new CasinoSession(Path.Combine(Path.GetTempPath(),"roulette-inspection-"+Guid.NewGuid()+".json"));Call(inspected,"Open",inspectLedger);try{
   var game=(RouletteGame)t.GetField("game",F).GetValue(inspected);for(int i=0;i<8&&!game.CanSpin;i++)Call(inspected,"Tick",2f);var balances=game.Snapshot.Guests.Select(g=>g.Chips).ToArray();game.ObserveAction(true,false,200);C(Get<bool>(inspected,"HasInspection"),"Risk triggers inspection");Call(inspected,"ResolveInspection");C(game.Snapshot.Failure!=null&&game.Snapshot.Guests.Select(g=>g.Chips).SequenceEqual(balances),"Caught before settlement does not lose reserved funds");C(((int[])t.GetField("betAmounts",F).GetValue(inspected)).All(n=>n==0),"Inspection returns all displayed bets");
  }finally{Call(inspected,"Dispose");}
  Debug.Log("ROULETTE_TRICKS_PASS: scene assets, autonomous bets, ball/tilt bias, late adjacent shifts, costs, pause, settlement and payout");
  Finish(0);
 }catch(Exception error){Debug.LogException(error);Finish(1);}}
 static void Finish(int exit){SessionState.SetBool(RunKey,false);EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Startup/CasinoStartup.unity");EditorApplication.Exit(exit);}
}
