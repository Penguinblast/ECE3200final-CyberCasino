using System;using System.IO;using System.Linq;using System.Reflection;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using DealerPrototype;using CyberCasino.Poker;
public static class DiceControllerVerification {
 static void Check(bool value,string why){if(!value)throw new Exception(why);}
 public static void Run(){
  DicePresentationVerification.Run();
  var f=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
  EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.unity");var nodes=UnityEngine.Object.FindObjectsOfType<CasinoAnchor>().ToDictionary(n=>n.anchorId);var ledger=new CasinoSession(Path.Combine(Path.GetTempPath(),"dice-controller-"+Guid.NewGuid()+".json"));var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PokerTable/PokerHackView.prefab").GetComponent<PokerTableView>();var t=typeof(CasinoSession).Assembly.GetType("DiceTerminal");var terminal=t.GetConstructors(f)[0].Invoke(new object[]{ledger,(Action)(()=>{}),(Sprite)typeof(PokerTableView).GetProperty("FeltSprite",f).GetValue(prefab),new[]{nodes["npc.guest1"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guest2"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guard1"].GetComponent<SpriteRenderer>().sprite}});
  t.GetMethod("Open",f).Invoke(terminal,null);try{
   var game=(DiceTableGame)t.GetField("game",f).GetValue(terminal);game.equipment=new[]{3,4,2};
   Func<EventType,Vector2,KeyCode,bool> input=(type,point,key)=>(bool)t.GetMethod("HandleTableInput",f).Invoke(terminal,new object[]{type,point,0,key});
   Func<int,int?> point=i=>(int?)t.GetMethod("ControllerPoint",f).Invoke(terminal,new object[]{i});
   game.dice[0]=2;input(EventType.KeyDown,Vector2.zero,KeyCode.UpArrow);Check(game.dice[0]==2&&game.alert==0,"Controls locked during betting");
   while(game.betting)t.GetMethod("Tick",f).Invoke(terminal,new object[]{3f});
   var qte=DealerQteVerification.Challenge(terminal);
   void Adjust(KeyCode key)
   {
     input(EventType.KeyDown,Vector2.zero,key);
     DealerQteVerification.Complete(qte);
   }
   float time=game.seconds,alert=game.alert;
   input(EventType.KeyDown,Vector2.zero,KeyCode.UpArrow);Check(point(0)==2,"No adjustment before QTE success");DealerQteVerification.Complete(qte);Check(point(0)==3&&game.alert==alert+4,"Mechanical point and exposure update");Adjust(KeyCode.DownArrow);Check(point(0)==2&&game.alert==alert+8&&game.seconds==time,"Repeated mechanical adjustments charge each time");
   input(EventType.KeyDown,Vector2.zero,KeyCode.RightArrow);Check((int)t.GetField("slot",f).GetValue(terminal)==1,"Right selects next die");game.dice[1]=2;
   Adjust(KeyCode.UpArrow);Adjust(KeyCode.UpArrow);Check(point(1)==4&&game.alert==alert+20&&game.seconds==time,"Repeated digital adjustments charge each time");
   game.dice[1]=6;float before=game.seconds,prior=game.alert;input(EventType.KeyDown,Vector2.zero,KeyCode.UpArrow);Check(game.seconds==before&&game.alert==prior&&point(1)==6,"Limit does not charge");
   input(EventType.KeyDown,Vector2.zero,KeyCode.RightArrow);int weighted=game.dice[2];input(EventType.KeyDown,Vector2.zero,KeyCode.UpArrow);Check(game.dice[2]==weighted&&game.alert==prior,"Weighted die is read-only");Check(point(2)==weighted,"Uncovered weighted die is directly visible");
   input(EventType.MouseDown,new Vector2(1060,550),KeyCode.None);Check((int)t.GetField("slot",f).GetValue(terminal)==1,"Click selects readout");
   input(EventType.MouseDown,new Vector2(970,550),KeyCode.None);typeof(DiceTableGame).GetField("SkillExposureMultiplier",f).SetValue(game,.5f);prior=game.alert;game.dice[0]=2;Adjust(KeyCode.UpArrow);Check(game.alert==prior+2,"Adjustment respects exposure upgrades");
   typeof(DiceTableGame).GetField("SkillExposureMultiplier",f).SetValue(game,1f);
   game.cupCovered=true;Check(!point(2).HasValue&&point(0).HasValue&&point(1).HasValue,"Test kit never reveals hidden weighted dice; known preset and telemetry remain available");
   game.equipment[2]=0;Check(!point(2).HasValue,"Hidden normal die unknown");game.equipment[2]=1;Check(!point(2).HasValue,"Repeated face range does not reveal exact point");game.equipment[2]=2;
   game.programmed[0]=0;game.mechanicalMin[0]=1;game.mechanicalMax[0]=6;game.dice[0]=6;input(EventType.MouseDown,new Vector2(970,550),KeyCode.None);prior=game.alert;Adjust(KeyCode.UpArrow);Check(!point(0).HasValue&&game.alert==prior+4,"Blind boundary attempts do not reveal the hidden face");string feedback=(string)t.GetField("controlFeedback",f).GetValue(terminal);Check(feedback.Contains("盲调")||feedback.Contains("Blind"),"Feedback never prints a secret mechanical point");
   game.Roll();Check(point(2)==weighted&&((string)t.GetProperty("ControllerStatus",f).GetValue(terminal)).Length>0,"Reveal shows final values");var result=(int[])game.dice.Clone();input(EventType.KeyDown,Vector2.zero,KeyCode.UpArrow);Check(game.dice.SequenceEqual(result),"Revealed result stays fixed");
  }finally{t.GetMethod("Close",f).Invoke(terminal,null);}
  Debug.Log("DICE_CONTROLLER_PASS: points, keyboard/click selection, repeated costs, boundaries, read-only dice, telemetry visibility and reveal lock");
 }
}
