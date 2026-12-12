using System;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using DealerPrototype;
using CyberCasino.Poker;
public static class InputFixVerification {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static void Run(){
  IntegrationVerification.Run();
  var g=new DiceTableGame(21);g.BeginBetting();int funds=g.Funds;for(int i=0;i<g.visitors;i++)g.Tick(6);Check(!g.betting&&g.stakes.Take(g.visitors).All(x=>x>0),"Guests must place their own bets");Check(g.Funds==funds,"Betting funds");bool bet=g.big[0];g.Signal();Check(g.big[0]==bet,"Ally cannot rewrite guest bets");g.equipment[0]=3;Check(g.Nudge(0,1),"Mechanical adjustment before reveal");g.Roll();int total=g.Total;Check(!g.Nudge(0,1)&&!g.Shake()&&!g.SetDigital(0,6)&&g.Total==total,"Revealed dice are immutable");
  foreach(float marker in new[]{.5f,.75f,.99f}){var d=new DiceTableGame(2);d.BeginBetting();d.PlaceBet(0,true);int balance=d.Funds;Check(d.ReplaceDie(0,2,marker),"Replacement accepted");Check(!d.ReplaceDie(1,2,.5f),"Only one attempt per round");Check(d.Funds==balance,"Swap conserves funds");if(marker>.9f)Check(d.failed&&d.settled&&d.stakes.All(x=>x==0),"Red immediately exposes and refunds");else Check(d.equipment[0]==2&&d.alert==(marker==.5f?1:14),"Green/orange exposure");}
  EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.unity");
  var f=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
  var nodes=UnityEngine.Object.FindObjectsOfType<CasinoAnchor>().ToDictionary(n=>n.anchorId);
  var ledger=new CasinoSession(Path.Combine(Path.GetTempPath(),"input-fix-"+Guid.NewGuid()+".json"));
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PokerTable/PokerHackView.prefab").GetComponent<PokerTableView>();
  var host=new GameObject("Input verification");var t=typeof(CasinoSession).Assembly.GetType("PokerTerminal");var terminal=t.GetConstructors(f)[0].Invoke(new object[]{prefab,host.transform,ledger,(Action)(()=>{})});t.GetMethod("Open",f).Invoke(terminal,new object[]{nodes["table.poker"]});
  var qte=DealerQteVerification.Challenge(terminal);
  var hand=(DealerGame)t.GetField("hand",f).GetValue(terminal);var view=(PokerTableView)t.GetField("view",f).GetValue(terminal);
  var seatUI = view.GetComponentsInChildren<RectTransform>(true);
  Check(!seatUI.Any(item => item.name == "Latest reaction" || item.name == "Reaction marker"),
      "Suspicion belongs only on the seat bars");
  Check(seatUI.Count(item => item.name == "Alertness track") == 3 &&
      seatUI.Count(item => item.name == "Alertness fill") == 3, "One suspicion bar per seat");
  Check(seatUI.Count(item => item.name == "Available to deal" && item.gameObject.activeInHierarchy) == 4,
      "Only the first two cards of each strip can be dealt");
  Check(!(bool)t.GetMethod("RequestGesture",f).Invoke(terminal,new object[]{"top:2","seat:0",false}) && hand.Preparing,
      "An unavailable card cannot start the hand");
  Check(hand.GetSnapshot().Stash==null,"Every hand starts with an empty sleeve");float before=hand.Remaining;view.ProcessDealerKeys(true,false,false);Check(view.WristVisible&&hand.Remaining==before,"Q is a free independent posture");
  string error;Check(hand.TryStartAction(new Command{Skill=Skill.StashTop},out error),"Stash facedown card");t.GetMethod("Render",f).Invoke(terminal,null);view.ProcessDealerKeys(true,false,false);Check(!hand.GetSnapshot().Stash.CardId.HasValue,"Sleeved unknown card stays hidden");
  var ptr=view.GetComponentsInChildren<DealerCardPointer>(true).First(p=>p.Id=="stash"&&p.Draggable);Check(ptr.Allowed(),"Wrist card remains clickable");ptr.Click("stash",false);
  Check(DealerQteVerification.Active(qte)&&!hand.GetSnapshot().Stash.CardId.HasValue,"Gesture cannot reveal the sleeve before QTE success");
  typeof(PokerTableView).GetMethod("DrawTechnique",f).Invoke(view,null);
  Check(view.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i=>i.name=="Time remaining"&&i.fillMethod==UnityEngine.UI.Image.FillMethod.Radial360)==2,"QTE shows round countdown rings");
  view.ToggleSettings();
  float pausedAt=hand.Remaining;
  t.GetMethod("Tick",f).Invoke(terminal,new object[]{2f});
  Check(hand.Remaining==pausedAt&&DealerQteVerification.Active(qte),"Pause freezes hand and QTE");
  view.ToggleSettings();
  DealerQteVerification.Advance(qte,.32f,2,2);
  Check(!DealerQteVerification.Active(qte)&&!hand.GetSnapshot().Stash.CardId.HasValue,"Wrong key leaves sleeve card hidden");
  ptr.Click("stash",false);
  before=hand.Remaining;
  DealerQteVerification.Complete(qte);
  Check(hand.GetSnapshot().Stash.CardId.HasValue&&hand.Remaining==before,"Successful reveal has no extra fixed time charge");
  view.ProcessDealerKeys(true,true,false);view.ProcessDealerKeys(true,true,true);DealerQteVerification.Complete(qte);Check(view.WristVisible&&hand.GetSnapshot().Top.All(c=>c.CardId.HasValue),"Q plus A-to-D reveals without closing hand");
  view.ProcessDealerKeys(true,false,false);view.ProcessDealerKeys(true,false,true);view.ProcessDealerKeys(true,true,true);DealerQteVerification.Complete(qte);Check(view.WristVisible&&hand.GetSnapshot().Bottom.All(c=>c.CardId.HasValue),"Q plus D-to-A reveals bottom");
  var pointer=view.GetComponentsInChildren<DealerCardPointer>(true).First(p=>p.Id=="top:0");Check(pointer.Allowed(),"Deck click allowed with Q");
  Check((bool)t.GetMethod("RequestGesture",f).Invoke(terminal,new object[]{"stash","seat:"+hand.GetSnapshot().NextSeat,false}),"Deal directly from sleeve with Q");Check(hand.GetSnapshot().Stash!=null,"Sleeve card stays until QTE success");
  DealerQteVerification.Complete(qte);
  Check(hand.GetSnapshot().Stash==null&&hand.HasValidCardInventory(),"Sleeve deal preserves inventory");
  var next="seat:"+hand.GetSnapshot().NextSeat;
  Check((bool)t.GetMethod("RequestGesture",f).Invoke(terminal,new object[]{"top:1",next,false}),"Second deal requests precision input");
  int deckCount=hand.DeckCount;
  DealerQteVerification.Advance(qte,1.6f);
  Check(!DealerQteVerification.Active(qte)&&hand.DeckCount==deckCount,"Timeout must leave the second card undealt");
  Check((bool)t.GetMethod("RequestGesture",f).Invoke(terminal,new object[]{"top:1",next,false}),"Retry precision deal");
  DealerQteVerification.Complete(qte);
  Check(hand.DeckCount==deckCount-1&&hand.HasValidCardInventory(),"Precision deal succeeds exactly once");
  view.ProcessDealerKeys(true,false,false);view.ProcessDealerKeys(true,true,true);Check(view.WristVisible,"Simultaneous A+D preserves Q");
  var guests = (CyberCasino.GuestBehavior.GuestTableSession)t.GetField("guests",f).GetValue(terminal);
  var observers = guests.GetSnapshot().Guests.Select(guest => guest.Id).ToArray();
  var request = t.GetMethod("RequestOperation",f);
  for (int check = 0; check < 2; check++)
  {
   if (check == 1) Check(hand.TryStartAction(new Command{Skill=Skill.StashTop},out error), "Prepare evidence");
   for (int eventId = 0; eventId < 3 && guests.GetSnapshot().PendingInspection == null; eventId++)
    guests.ObserveAction($"sleeve-inspection-{check}-{eventId}", observers, 100);
   Check(guests.GetSnapshot().PendingInspection != null, "High suspicion must request an inspection");
   hand.RequestInspection();
   float timeBeforeInspection = hand.Remaining;
   t.GetMethod("Tick",f).Invoke(terminal,new object[]{1f});
   Check(hand.Inspecting && hand.Remaining == timeBeforeInspection, "Inspection pauses the hand clock");
   request.Invoke(terminal, new object[]{"inspectContinue"});
   Check(!hand.Inspecting && (hand.Phase == Phase.Failed) == (check == 1),
    "A clean sleeve resumes the hand, and a hidden card confirms the violation");
  }
  var vt=typeof(CasinoSession).Assembly.GetType("DiceTableVisual");var visual=vt.GetConstructors(f)[0].Invoke(null);try {
   var cup=(Transform)vt.GetField("cup",f).GetValue(visual);var transforms=(Transform[])vt.GetField("dice",f).GetValue(visual);var hidden=new DiceTableGame(91);hidden.BeginBetting();while(hidden.betting)hidden.Tick(3);
   for(int frame=0;frame<120;frame++){
    vt.GetMethod("Update",f).Invoke(visual,new object[]{hidden,.016f,true,new Vector2(Mathf.Sin(frame)*120,Mathf.Cos(frame)*120)});
    foreach(var die in transforms)foreach(var vertex in die.GetComponentInChildren<MeshFilter>().sharedMesh.vertices){var v=cup.InverseTransformPoint(die.TransformPoint(vertex));float radius=1.66f-.7f*v.y/2.6f;Check(v.y>0&&v.y<2.6f&&new Vector2(v.x,v.z).magnitude<radius,"Shaking geometry must stay inside cup walls");}
   }
   hidden.Roll();vt.GetMethod("Update",f).Invoke(visual,new object[]{hidden,.1f,false,Vector2.zero});var rotation=transforms.Select(x=>x.rotation).ToArray();var positions=transforms.Select(x=>x.position).ToArray();vt.GetMethod("Update",f).Invoke(visual,new object[]{hidden,.2f,true,new Vector2(120,120)});for(int i=0;i<3;i++)Check(Quaternion.Angle(rotation[i],transforms[i].rotation)<.001f&&Vector3.Distance(positions[i],transforms[i].position)<.001f,"Click/drag after reveal must not animate dice");
  }finally{vt.GetMethod("Dispose",f).Invoke(visual,null);}
  UnityEngine.Object.DestroyImmediate(host);Debug.Log("INPUT_FIX_PASS: Q/combo/flip/drag, autonomous bets, locked reveal, swap risk and conservation");
 }
}
