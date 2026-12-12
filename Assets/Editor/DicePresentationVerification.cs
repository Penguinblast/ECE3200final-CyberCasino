using System;using System.IO;using System.Linq;using System.Reflection;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using DealerPrototype;using CyberCasino.Poker;
public static class DicePresentationVerification {
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 public static void Run(){
  InputFixVerification.Run();
  var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.unity");var nodes=UnityEngine.Object.FindObjectsOfType<CasinoAnchor>().ToDictionary(n=>n.anchorId);
  var ledger=new CasinoSession(Path.Combine(Path.GetTempPath(),"dice-presentation-"+Guid.NewGuid()+".json"));typeof(CasinoSession).GetMethod("BuyDice",flags).Invoke(ledger,new object[]{1});
  var type=typeof(CasinoSession).Assembly.GetType("DiceTerminal");var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PokerTable/PokerHackView.prefab").GetComponent<PokerTableView>();
  var terminal=type.GetConstructors(flags)[0].Invoke(new object[]{ledger,(Action)(()=>{}),(Sprite)typeof(PokerTableView).GetProperty("FeltSprite",flags).GetValue(prefab),new[]{nodes["npc.guest1"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guest2"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guard1"].GetComponent<SpriteRenderer>().sprite}});
  type.GetMethod("Open",flags).Invoke(terminal,null);try {
   Func<string> guide=()=>type.GetProperty("CurrentGuideStep",flags).GetValue(terminal).ToString();
   Func<string> hint=()=>(string)type.GetProperty("CurrentActionHint",flags).GetValue(terminal);
   var game=(DiceTableGame)type.GetField("game",flags).GetValue(terminal);Check(guide()=="Betting"&&!string.IsNullOrEmpty(hint()),"Entry explains automatic guest bets");Check(!game.cupCovered,"Three dice must be visible before shaking");game.sleeve[0]=1;
   Func<EventType,Vector2,int,KeyCode,bool> input=(ev,pointer,button,key)=>(bool)type.GetMethod("HandleTableInput",flags).Invoke(terminal,new object[]{ev,pointer,button,key});
   input(EventType.KeyDown,Vector2.zero,0,KeyCode.Q);Check(!(bool)type.GetField("replacing",flags).GetValue(terminal),"Swap waits for guests to bet");
   while(game.betting)type.GetMethod("Tick",flags).Invoke(terminal,new object[]{3f});
   Check(guide()=="Ready"&&hint().Contains("Q"),"Ready hint shows shake and optional Q");
   Check(game.visitors==3 && game.stakes.All(stake=>stake>0),"All three guests wager before the cup unlocks");
   type.GetField("dragging",flags).SetValue(terminal,true);Check(guide()=="Shake","Holding cup explains sideways gesture");type.GetField("shakeTriggered",flags).SetValue(terminal,true);Check(guide()=="Release","Completed shake prompts release");type.GetMethod("CancelDrag",flags).Invoke(terminal,null);
   type.GetMethod("ToggleMenu",flags).Invoke(terminal,null);Check(guide()=="Hidden","Settings hide action hint");type.GetMethod("ToggleMenu",flags).Invoke(terminal,null);
   input(EventType.KeyDown,Vector2.zero,0,KeyCode.Q);Check(guide()=="ChooseReserve","Open sleeve prompts reserve selection");Check((bool)type.GetField("replacing",flags).GetValue(terminal),"Q opens visible sleeve");
   input(EventType.MouseDown,new Vector2(150,600),0,KeyCode.None);Check((int)type.GetField("selectedReserve",flags).GetValue(terminal)==0,"Click selects reserve die");Check(guide()=="ChooseTarget","Selection prompts target");
   var visual=type.GetField("visual",flags).GetValue(terminal);var area=(Rect)type.GetField("MiniatureArea",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);var target=(Rect)visual.GetType().GetMethod("DieRect",flags).Invoke(visual,new object[]{1,area});
   var qte=DealerQteVerification.Challenge(terminal);
   int first=game.dice[0],third=game.dice[2],balance=game.Funds;
   input(EventType.MouseUp,target.center,0,KeyCode.None);
   Check(DealerQteVerification.Active(qte)&&game.equipment[1]==0,"Drag starts QTE and locks the actual target");
   Check(guide()=="Technique","Guide explains QTE");
   DealerQteVerification.Advance(qte,.40f,1,1);
   Check(game.equipment[1]==0&&game.sleeve[0]==1,"One key cannot apply the swap");
   DealerQteVerification.Advance(qte,.25f,2,2);
   DealerQteVerification.Advance(qte,.25f,4,4);
   Check(game.equipment[1]==1&&game.sleeve[0]==0&&game.dice[0]==first&&game.dice[2]==third&&game.Funds==balance,
     "Success swaps only the chosen dice without affecting funds");
   Check(guide()=="Ready"&&!hint().Contains("Q"),"Used swap is not advertised again");
   game.Shake();game.Roll();
   // Keep this presentation fixture below the reception goal regardless of the randomized wagers.
   game.dice[0] = 2; game.dice[1] = 3; game.dice[2] = 4;
   for (int i = 0; i < game.visitors; i++) game.big[i] = false;
   Check(guide()=="Reveal","Reveal explains automatic payout");type.GetMethod("Tick",flags).Invoke(terminal,new object[]{1.1f});Check(game.settled,"Reveal automatically settles");Check(guide()=="Payout","Payout prompts waiting");Check((bool)type.GetProperty("IsShowingResult",flags).GetValue(terminal),"Payout remains on table");Check(((System.Collections.ICollection)type.GetField("flights",flags).GetValue(terminal)).Count>0,"Betting and payout have chip flights");int round=game.round;input(EventType.KeyDown,Vector2.zero,0,KeyCode.DownArrow);Check(game.round==round,"Next round waits for payout");
   type.GetField("payoutUntil",flags).SetValue(terminal,Time.unscaledTime-1);Check(guide()=="NextRound","After payout explains next roll gesture");input(EventType.KeyDown,Vector2.zero,0,KeyCode.DownArrow);Check(game.round==round+1&&!game.cupCovered,"Next round resets dice presentation");
   while(game.betting)type.GetMethod("Tick",flags).Invoke(terminal,new object[]{3f});
   input(EventType.KeyDown,Vector2.zero,0,KeyCode.Q);
   input(EventType.MouseDown,new Vector2(150,600),0,KeyCode.None);
   input(EventType.MouseUp,target.center,0,KeyCode.None);
   Check(DealerQteVerification.Active(qte)&&game.equipment[1]==1,"Next round allows a new attempt");
   var previousAlert=game.alert;
   DealerQteVerification.Advance(qte,1.5f);
   Check(!DealerQteVerification.Active(qte)&&game.equipment[1]==1&&game.alert>previousAlert&&game.replacementUsed,
     "Timeout raises suspicion and does not exchange dice");
   Check(game.Funds==11400,"Presentation preserves money");
  } finally { type.GetMethod("Close",flags).Invoke(terminal,null); }
  var legacy = new DiceTableGame(42);
  legacy.BeginBetting();
  legacy.visitors = 2;
  Check(legacy.PlaceBet(0, false) && legacy.PlaceBet(1, false) &&
    !legacy.betting && legacy.stakes[2] == 0, "An active two-seat save retains its two original wagers");
  Check(legacy.Roll(), "The saved round can reveal");
  legacy.dice = new[] { 2, 3, 4 };
  Check(legacy.Settle() && legacy.BeginBetting() && legacy.visitors == 3,
    "The third guest joins at the next round boundary");
  Debug.Log("DICE_PRESENTATION_PASS: visible dice, reserve click/drag, true exchange, autonomous bets, automatic payout, chip flights and next round");
 }
}
