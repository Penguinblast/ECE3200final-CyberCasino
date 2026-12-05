using UnityEngine;
using UnityEngine.EventSystems;
namespace CyberCasino.Poker {
public sealed class AllyGesture:MonoBehaviour,IPointerClickHandler {
 public System.Action Trigger;
 public void OnPointerClick(PointerEventData e){if(e.button==PointerEventData.InputButton.Left&&e.clickCount==2)Trigger?.Invoke();}
}
}
