using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
 sealed class Transfer {public RectTransform Root;public Vector2 From,To;public float Delay;}
 readonly List<Transfer> transfers=new List<Transfer>();string transferHand;float transferProgress;
 Text handHistory,payoutTitle;
 RectTransform receipt;
 readonly Text[,] receiptCells = new Text[3,4];

 void BuildReceipt(RectTransform parent)
 {
  receipt = Place(parent, "Seat ledger", 325, 12, 480, 132);
  string[] headings = { "Seat", "Payout", "Net", "Balance" };
  int[] starts = { 8, 186, 280, 374, 480 };
  for (int column = 0; column < headings.Length; column++)
  {
   int left = starts[column], width = starts[column+1] - left - 8;
   var align = column == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
   Label(receipt, "Heading", headings[column], left, 0, width, 23, 15, Muted, align);
   for (int row = 0; row < 3; row++)
    receiptCells[row,column] = Label(receipt, headings[column], "", left, 28 + 34*row, width, 30, 17, Ink, align);
  }
  for (int i=0; i<3; i++) Block(receipt, "Row rule", 0, 25 + 34*i, 480, 1, Edge);
 }

 void RenderReceipt(PokerTableState state)
 {
  bool paid = state.Resolving && state.PayoutProgress >= 1 && state.PayoutAwards?.Length == 3 && state.Seats?.Length == 3;
  receipt.gameObject.SetActive(paid);
  if (!paid) return;
  for (int row=0; row<3; row++)
  {
   var seat = state.Seats[row];
   receiptCells[row,0].text = CasinoLanguage.Dynamic(seat.Name);
   receiptCells[row,0].color = seat.IsWinner ? Gold : Ink;
   receiptCells[row,1].text = state.PayoutAwards[row].ToString("N0");
   receiptCells[row,2].text = seat.NetGain.ToString("+0;-0;0");
   receiptCells[row,2].color = seat.NetGain < 0 ? Alert : seat.NetGain > 0 ? (Color)PixelCasinoSkin.Mint : Muted;
   receiptCells[row,3].text = seat.Stack.ToString("N0");
  }
 }

 void RenderResults(PokerTableState state){
  foreach(var seat in seats)seat.Celebrating=state.Resolving&&state.PayoutProgress<1;
  if(handHistory==null){handHistory=Label(layout,"Betting history","",65,702,1150,17,12,Muted,TextAnchor.MiddleLeft);payoutTitle=Label(layout,"Payout heading","",405,403,510,22,17,Gold,TextAnchor.MiddleCenter,true);}
  handHistory.gameObject.SetActive(false);payoutTitle.text=state.Resolving&&state.PayoutProgress<1?CasinoLanguage.Dynamic(state.ResultTitle):"";
  if(transferHand!=state.HandId){foreach(var t in transfers)if(t.Root)Destroy(t.Root.gameObject);transfers.Clear();transferHand=state.HandId;}
  if(state.Resolving&&transfers.Count==0&&state.PayoutProgress<1&&state.PayoutAwards!=null){
   for(int seat=0;seat<3;seat++)if(state.PayoutAwards[seat]>0){int count=Mathf.Clamp(Mathf.CeilToInt(state.PayoutAwards[seat]/50f),3,10);
    for(int i=0;i<count;i++){var chip=BuildChips(layout,625,451,.45f);var rect=(RectTransform)chip.transform;var target=(Vector2)layout.InverseTransformPoint(seats[seat].MoneyRect.position)-new Vector2(layout.rect.xMin,layout.rect.yMax);transfers.Add(new Transfer{Root=rect,From=rect.anchoredPosition,To=target,Delay=i*.035f});}
   }
  }
  transferProgress=state.PayoutProgress;AnimateTransfers();
 }
 void AnimateTransfers(){foreach(var item in transfers){if(!item.Root)continue;float t=Mathf.Clamp01((transferProgress-item.Delay)/Mathf.Max(.01f,1-item.Delay));item.Root.anchoredPosition=CasinoGuestFeedback.Flight(item.From,item.To,t);item.Root.gameObject.SetActive(t<1);}}
}
}
