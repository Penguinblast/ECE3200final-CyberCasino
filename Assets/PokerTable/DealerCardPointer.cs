using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace CyberCasino.Poker {
// Visual proxies never own cards. Accepted skills commit immediately and deduct their time budget.
public sealed class DealerCardPointer:MonoBehaviour,IPointerClickHandler,IBeginDragHandler,IDragHandler,IEndDragHandler {
 public string Id; public bool Draggable,CanBeDropTarget=true; public Func<bool> Allowed;public Func<string> Context;string dragContext;
 public Action<string,bool> Click;public Func<string,string,bool,bool> Drop;
 static readonly List<DealerCardPointer> targets=new List<DealerCardPointer>();
 RectTransform ghost;Canvas canvas;Vector2 last;int direction,reversals;float distance,legDistance;bool dragging,shakeAttempted;
 public void RegisterDropTarget(){targets.RemoveAll(item=>item==null);if(!targets.Contains(this))targets.Add(this);}
 void OnEnable(){RegisterDropTarget();}
 void OnDisable(){targets.Remove(this);Cancel();}
 public void OnPointerClick(PointerEventData e){if(!dragging&&e.eligibleForClick&&(Allowed==null||Allowed()))Click?.Invoke(Id,e.button==PointerEventData.InputButton.Right);}
 public void OnBeginDrag(PointerEventData e){if(e.button!=PointerEventData.InputButton.Left||!Draggable||(Allowed!=null&&!Allowed()))return;
  canvas=GetComponentInParent<Canvas>();if(canvas==null)return;dragging=true;dragContext=Context==null?null:Context();last=e.position;direction=reversals=0;distance=legDistance=0;shakeAttempted=false;
  var obj=new GameObject("Held card",typeof(RectTransform),typeof(Image),typeof(CanvasGroup));obj.transform.SetParent(canvas.transform,false);ghost=(RectTransform)obj.transform;ghost.sizeDelta=new Vector2(52,72);obj.GetComponent<Image>().color=new Color(.95f,.82f,.53f,.85f);obj.GetComponent<Image>().raycastTarget=false;obj.GetComponent<CanvasGroup>().blocksRaycasts=false;Move(e.position);
 }
 void Move(Vector2 point){Vector2 local;RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform,point,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out local);ghost.anchoredPosition=local;}
 public void OnDrag(PointerEventData e){if(!dragging||ghost==null)return;
  if((Allowed!=null&&!Allowed())||(Context!=null&&Context()!=dragContext)){Finish(false,e);return;}
  Move(e.position);float dx=(e.position.x-last.x)/Mathf.Max(.01f,canvas.scaleFactor);distance+=Mathf.Abs(dx);
  if(Mathf.Abs(dx)>3){int sign=dx>0?1:-1;if(direction!=0&&direction!=sign){if(legDistance>=12)reversals++;legDistance=0;}direction=sign;legDistance+=Mathf.Abs(dx);}
  last=e.position;ghost.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(-dx,-14,14));
  if(!shakeAttempted&&reversals>=2&&distance>=70&&(Id.StartsWith("top:")||Id.StartsWith("hole:"))){shakeAttempted=true;if(Drop!=null&&Drop(Id,"stash",true)){Finish(true,e);return;}}
 }
 void Finish(bool accepted,PointerEventData e){if(ghost!=null){var flight=ghost.gameObject.AddComponent<DealerCardFlight>();flight.Begin(accepted);ghost=null;}dragging=false;e.eligibleForClick=false;}
 public void OnEndDrag(PointerEventData e){if(!dragging)return;bool accepted=false;
  if((Allowed==null||Allowed())&&(Context==null||Context()==dragContext))for(int i=targets.Count-1;i>=0;i--){var target=targets[i];if(target==null||target==this||!target.CanBeDropTarget||!target.isActiveAndEnabled||(target.Allowed!=null&&!target.Allowed()))continue;
   if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)target.transform,e.position,e.pressEventCamera)){accepted=Drop!=null&&Drop(Id,target.Id,reversals>=2&&distance>=45);break;}}
  Finish(accepted,e);
 }
 void Cancel(){if(ghost!=null)Destroy(ghost.gameObject);ghost=null;dragging=false;}
}
public sealed class DealerCardReveal:MonoBehaviour {
 float elapsed=1,slideTime=1;Vector3 slideStart,slideEnd;
 public void Flip(){elapsed=0;transform.localScale=new Vector3(.05f,1,1);}
 public void SlideFrom(Vector3 start){if(slideTime<.22f)transform.position=slideEnd;slideEnd=transform.position;slideStart=start;slideTime=0;transform.position=start;}
 void Update(){if(elapsed<.22f){elapsed+=Time.unscaledDeltaTime;transform.localScale=new Vector3(Mathf.Lerp(.05f,1,Mathf.Clamp01(elapsed/.22f)),1,1);}if(slideTime<.22f){slideTime+=Time.unscaledDeltaTime;transform.position=Vector3.Lerp(slideStart,slideEnd,Mathf.SmoothStep(0,1,slideTime/.22f));}}
 void OnDisable(){elapsed=1;transform.localScale=Vector3.one;if(slideTime<.22f)transform.position=slideEnd;slideTime=1;}

}
public sealed class DealerCardFlight:MonoBehaviour {
 float elapsed;bool accepted;Vector3 start;
 public void Begin(bool success){accepted=success;start=transform.localScale;}
 void Update(){elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/.24f);transform.localScale=start*(accepted?1f-.8f*t:1f+.15f*Mathf.Sin(t*Mathf.PI));var group=GetComponent<CanvasGroup>();if(group!=null)group.alpha=1-t;if(t>=1)Destroy(gameObject);}
}
}
