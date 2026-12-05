#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using CyberCasino.Poker;
using DealerPrototype;
public static class InstantInputVerification {
 static int checks;static void Require(bool value,string message){checks++;if(!value)throw new Exception(message);}
 static PokerCard Visible(Slot slot){if(slot==null||!slot.CardId.HasValue)return PokerCard.FaceDown;var card=new Card(slot.CardId.Value);return new PokerCard(card.Rank.ToString(),(PokerSuit)card.Suit);}
 static PokerTableState State(DealerGame game){var s=game.GetSnapshot();return new PokerTableState{HandId="instant-verification",CanOperate=s.Remaining>0&&!s.Inspecting,ActiveOperation="Idle",LastSkill=s.LastSkill,LastTimeCost=s.LastTimeCost,CompletedActions=s.CompletedActions,TopDeck=s.Top.Select(Visible).ToArray(),BottomDeck=s.Bottom.Select(Visible).ToArray(),Seats=new[]{new PokerSeatState(),new PokerSeatState(),new PokerSeatState()},StashPresent=s.Stash!=null,StashCard=Visible(s.Stash)};}
 public static void Run(){
  var game=new DealerGame(1,0,null,Enumerable.Range(0,52));game.AutoCompleteAfterTimeout=false;string error;Require(game.TryStartAction(new Command{Skill=Skill.StashTop},out error),"Seed sleeve");
  var root=new GameObject("Instant input verification");var view=root.AddComponent<PokerTableView>();var events=new GameObject("Events",typeof(EventSystem));view.Render(State(game));Canvas.ForceUpdateCanvases();
  int qCalls=0,peekCalls=0,shakeCalls=0;
  view.ShortcutRequested=id=>{if(id=="wrist")qCalls++;else peekCalls++;string reason;bool ok=game.TryStartAction(new Command{Skill=id=="wrist"?Skill.PresentStash:Skill.PeekSeven},out reason);view.Render(State(game));return ok;};
  view.ProcessDealerKeys(false,false,false);float before=game.Remaining;view.ProcessDealerKeys(true,false,false);for(int i=0;i<20;i++)view.ProcessDealerKeys(true,false,false);
  Require(qCalls==1&&Math.Abs(before-game.Remaining-.4f)<.001,"Holding Q charged repeatedly");
  var arm=root.GetComponentsInChildren<CanvasGroup>(true).First(x=>x.gameObject.name=="Left wrist");Require(arm.alpha==1,"Q did not extend wrist");
  view.ProcessDealerKeys(false,false,false);before=game.Remaining;view.ProcessDealerKeys(false,true,false);Require(game.Remaining==before,"A alone invoked skill");view.ProcessDealerKeys(false,true,true);for(int i=0;i<20;i++)view.ProcessDealerKeys(false,true,true);
  Require(peekCalls==1&&Math.Abs(before-game.Remaining-4)<.001,"A+D did not charge exactly once");Require(game.GetSnapshot().Top.All(x=>x.CardId.HasValue),"A+D did not immediately reveal seven");
  var fan=root.GetComponentsInChildren<RectTransform>(true).First(x=>x.name=="Seven card glance");Require(fan.gameObject.activeSelf,"A+D fan did not open");view.ProcessDealerKeys(false,false,false);Require(!fan.gameObject.activeSelf,"Glance did not close on release");
  view.GestureRequested=(source,target,shaken)=>{if(source!="top:0"||target!="stash"||!shaken)return false;shakeCalls++;string reason;bool ok=game.TryStartAction(new Command{Skill=Skill.StashTop},out reason);view.Render(State(game));return ok;};
  var pointer=root.GetComponentsInChildren<DealerCardPointer>().Single(x=>x.Id=="top:0"&&x.CanBeDropTarget);
  var canvas=pointer.GetComponentInParent<Canvas>();var center=RectTransformUtility.WorldToScreenPoint(null,pointer.transform.TransformPoint(((RectTransform)pointer.transform).rect.center));
  var data=new PointerEventData(events.GetComponent<EventSystem>()){button=PointerEventData.InputButton.Left,eligibleForClick=true,position=center};pointer.OnBeginDrag(data);before=game.Remaining;
  foreach(float x in new[]{30f,-30f,30f}){data.position=center+new Vector2(x*Mathf.Max(.01f,canvas.scaleFactor),0);pointer.OnDrag(data);}pointer.OnEndDrag(data);
  Require(shakeCalls==1&&Math.Abs(before-game.Remaining-2)<.001,"Shake did not sleeve once");Require(game.GetSnapshot().Stash.CardId==1&&game.HasValidCardInventory(),"Shake moved wrong card or cloned it");Require(!data.eligibleForClick,"Shake leaked extra click");
  Require(!root.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Sleeve slot"),"Permanent sleeve slot still exists");
  view.ProcessDealerKeys(true,false,false);Require(view.WristVisible,"Wrist not enabled while held");
  var sleeve=root.GetComponentsInChildren<DealerCardPointer>(true).First(x=>x.Id=="stash"&&x.Draggable);Require(sleeve.Allowed(),"Visible sleeve cannot exchange");
  view.ProcessDealerKeys(false,false,false);Require(!view.WristVisible&&!sleeve.gameObject.activeSelf&&!sleeve.Allowed(),"Released sleeve remains usable");
  Require(sleeve.GetComponentsInChildren<UnityEngine.UI.Image>(true).Any(x=>x.raycastTarget),"Sleeve card has no mouse hit surface");
  float scale=Time.timeScale;view.ToggleSettings();Require(view.IsPaused&&Time.timeScale==0&&!pointer.Allowed(),"Settings must pause and block table input");
  view.ToggleSettings();Require(!view.IsPaused&&Time.timeScale==scale,"Resume did not restore time scale");
  Require(!root.GetComponentsInChildren<Transform>().Any(t=>t.name=="Dealer console"||t.name=="Title rule"),"Old console or header border remains");
  Require(game.TryStartAction(new Command{Skill=Skill.DealStash},out error),"Empty sleeve fixture");view.Render(State(game));
  view.ShortcutRequested=id=>id=="wrist";before=game.Remaining;view.ProcessDealerKeys(true,false,false);
  Require(view.WristVisible&&arm.alpha==1&&game.Remaining==before,"Empty hand should extend without a card or time charge");
  view.ProcessDealerKeys(false,false,false);
  game.RequestInspection();view.Render(State(game));before=game.Remaining;view.ProcessDealerKeys(true,true,true);Require(game.Remaining==before,"Inspection did not block shortcuts");
  const string languageKey="casino.ui.language";
  var languageType=typeof(CasinoSession).Assembly.GetType("CasinoLanguage");
  var methods=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
  Func<string,string> translate=key=>(string)languageType.GetMethod("T",methods).Invoke(null,new object[]{key});
  Func<string,string> dynamicText=key=>(string)languageType.GetMethod("Dynamic",methods).Invoke(null,new object[]{key});
  var font=Resources.Load<Font>("CasinoUI");
  int language=PlayerPrefs.GetInt(languageKey,0);
  try{PlayerPrefs.SetInt(languageKey,0);
   Require(translate("DEAL HOLE CARDS")=="发手牌","Chinese stage missing");
   Require(!dynamicText("Mara: RAISE TO 50").Contains("RAISE"),"Chinese betting label missing");
   Require(font.HasCharacter('袖')&&font.HasCharacter('晃')&&font.HasCharacter('筹'),"Chinese font glyphs missing");
   PlayerPrefs.SetInt(languageKey,1);Require(dynamicText("谨慎富翁 / 谨慎、讲究分寸")=="Cautious tycoon / Cautious, measured","English traits missing");
  }finally{PlayerPrefs.SetInt(languageKey,language);}
  UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(events);
  var asset=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/CasinoFloor/CasinoLobby.unity");Require(asset!=null,"Unity scene was not imported");
  var scene=EditorSceneManager.OpenScene("Assets/CasinoFloor/CasinoLobby.unity",OpenSceneMode.Single);Require(scene.IsValid(),"Lobby scene cannot open");
  Require(UnityEngine.Object.FindObjectOfType<CasinoNetwork>()!=null,"CasinoNetwork missing from lobby");int missing=scene.GetRootGameObjects().Sum(obj=>obj.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));Require(missing==0,"Missing scripts in migrated scene");
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);TerminalSmoke.Run();
  Debug.Log("INSTANT_INPUT_VERIFICATION_PASS: "+checks+" checks; scene and terminal verified");
 }
}
#endif
