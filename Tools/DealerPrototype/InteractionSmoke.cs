#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using CyberCasino.Poker;
// Copy into Assets/Editor to run with -executeMethod InteractionSmoke.Run.
public static class InteractionSmoke {
 public static void Run(){
  var root=new GameObject("Interaction smoke");var events=new GameObject("Events",typeof(EventSystem));
  var view=root.AddComponent<PokerTableView>();var state=new PokerTableState{HandId="smoke",CanOperate=true,ActiveOperation="Idle",Seats=new[]{new PokerSeatState(),new PokerSeatState(),new PokerSeatState()},TopDeck=Enumerable.Repeat(PokerCard.FaceDown,7).ToArray(),BottomDeck=Enumerable.Repeat(PokerCard.FaceDown,7).ToArray()};
  view.Render(state);Canvas.ForceUpdateCanvases();
  string clicked=null,dropped=null;int drops=0;view.SkillRequested+=id=>clicked=id;view.GestureRequested=(a,b,shake)=>{dropped=a+">"+b;drops++;return true;};
  var pointers=root.GetComponentsInChildren<DealerCardPointer>();var a=pointers.Single(x=>x.Id=="top:0");var b=pointers.Single(x=>x.Id=="top:1");
  var data=new PointerEventData(events.GetComponent<EventSystem>()){button=PointerEventData.InputButton.Left,eligibleForClick=true};
  a.OnPointerClick(data);if(clicked!="peekAt:0")throw new Exception("Click did not request peek");
  data.button=PointerEventData.InputButton.Right;a.OnPointerClick(data);if(clicked!="markAt:0")throw new Exception("Right click did not mark");
  data.button=PointerEventData.InputButton.Left;data.position=RectTransformUtility.WorldToScreenPoint(null,a.transform.TransformPoint(((RectTransform)a.transform).rect.center));a.OnBeginDrag(data);data.position=RectTransformUtility.WorldToScreenPoint(null,b.transform.TransformPoint(((RectTransform)b.transform).rect.center));a.OnDrag(data);a.OnEndDrag(data);
  if(dropped!="top:0>top:1"||drops!=1||data.eligibleForClick)throw new Exception("Drag dispatch/consumption failed: "+dropped+" / "+drops+" / "+data.eligibleForClick);
  data.position=RectTransformUtility.WorldToScreenPoint(null,a.transform.TransformPoint(((RectTransform)a.transform).rect.center));a.OnBeginDrag(data);data.position=new Vector2(-1000,-1000);a.OnEndDrag(data);if(drops!=1)throw new Exception("Invalid drop was accepted");
  state.CanOperate=false;view.Render(state);a.OnBeginDrag(data);a.OnEndDrag(data);if(drops!=1)throw new Exception("Busy input was accepted");
  foreach(var item in root.GetComponentsInChildren<DealerCardFlight>())UnityEngine.Object.DestroyImmediate(item.gameObject);
  UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(events);Debug.Log("INTERACTION_SMOKE_PASS");
 }
}
#endif
