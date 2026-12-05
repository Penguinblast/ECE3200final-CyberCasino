using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
 sealed class Transfer {public RectTransform Root;public Vector2 From,To;public float Delay;}
 readonly List<Transfer> transfers=new List<Transfer>();string transferHand;float transferProgress;
 Text handHistory,payoutTitle;
 void RenderResults(PokerTableState state){
  foreach(var seat in seats)seat.Celebrating=state.Resolving&&state.PayoutProgress<1;
  if(handHistory==null){handHistory=Label(layout,"Betting history","",65,702,1150,17,12,Muted,TextAnchor.MiddleLeft);payoutTitle=Label(layout,"Payout heading","",405,403,510,22,17,Gold,TextAnchor.MiddleCenter,true);}
  handHistory.gameObject.SetActive(false);payoutTitle.text=state.Resolving?CasinoLanguage.Dynamic(state.ResultTitle):"";
  if(transferHand!=state.HandId){foreach(var t in transfers)if(t.Root)Destroy(t.Root.gameObject);transfers.Clear();transferHand=state.HandId;}
  if(state.Resolving&&transfers.Count==0&&state.PayoutProgress<1&&state.PayoutAwards!=null){
   for(int seat=0;seat<3;seat++)if(state.PayoutAwards[seat]>0){int count=Mathf.Clamp(Mathf.CeilToInt(state.PayoutAwards[seat]/50f),3,10);
    for(int i=0;i<count;i++){var chip=BuildChips(layout,625,451,.45f);var rect=(RectTransform)chip.transform;var target=(Vector2)layout.InverseTransformPoint(seats[seat].MoneyRect.position)-new Vector2(layout.rect.xMin,layout.rect.yMax);transfers.Add(new Transfer{Root=rect,From=rect.anchoredPosition,To=target,Delay=i*.035f});}
   }
  }
  transferProgress=state.PayoutProgress;AnimateTransfers();
 }
 void AnimateTransfers(){foreach(var item in transfers){if(!item.Root)continue;float t=Mathf.Clamp01((transferProgress-item.Delay)/Mathf.Max(.01f,1-item.Delay));item.Root.anchoredPosition=Vector2.Lerp(item.From,item.To,t)+new Vector2(0,Mathf.Sin(t*Mathf.PI)*35);item.Root.gameObject.SetActive(t<1);}}
}
}
