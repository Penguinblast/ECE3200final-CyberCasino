using UnityEngine;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    private static void AnimateSeat(SeatDisplay seat) {
        seat.Portrait.rectTransform.anchoredPosition=new Vector2(68,CasinoGuestFeedback.PortraitY(seat.Winner,seat.Loser,seat.Celebrating));
        seat.Emotion.text=CasinoGuestFeedback.Emotion(seat.Winner,seat.Loser,seat.Celebrating);
        if (seat.Recipient.gameObject.activeSelf)
            seat.Recipient.color = new Color(1f, 1f, 1f, .91f + .09f * Mathf.Sin(Time.time * 5f));
        seat.Portrait.color=CasinoGuestFeedback.Tint(seat.Folded,seat.Loser);
        var cardTint = seat.Folded ? new Color(.4f, .45f, .43f, 1) : Color.white;
        foreach (var card in seat.HoleCards)
        {
            card.Face.color = card.FaceTint * cardTint;
            card.BackGraphic.color = cardTint;
        }
        float blend=CasinoGuestFeedback.Blend(Time.unscaledDeltaTime);
        seat.DisplayedStack=Mathf.Lerp(seat.DisplayedStack,seat.TargetStack,blend);
        if(Mathf.Abs(seat.DisplayedStack-seat.TargetStack)<.5f)seat.DisplayedStack=seat.TargetStack;
        seat.DisplayedAlert=Mathf.Lerp(seat.DisplayedAlert,seat.TargetAlert,blend);
        seat.AlertFill.sizeDelta=CasinoTableLayout.AlertFill(CasinoTableLayout.Alertness, seat.DisplayedAlert).size;
        int visible = CasinoChipStack.VisibleWalletChips(seat.DisplayedStack);
        for(int i=0;i<seat.ChipPieces.Length;i++)seat.ChipPieces[i].SetActive(i<visible);
        bool nearGuest=RectTransformUtility.RectangleContainsScreenPoint(seat.Portrait.rectTransform,Input.mousePosition,null);
        Vector2 localPointer;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(seat.Root,Input.mousePosition,null,out localPointer);
        // Stable hit area includes the lifted pile so its lower edge cannot flicker.
        bool nearMoney=localPointer.x >= MoneyX - 6 && localPointer.x <= MoneyX + 88 &&
            localPointer.y <= -MoneyY + 12 && localPointer.y >= -MoneyY - 57;
        seat.Info.SetActive(nearGuest&&!nearMoney);
        seat.MoneyInfo.SetActive(nearMoney);
        seat.MoneyRect.anchoredPosition=Vector2.Lerp(seat.MoneyRect.anchoredPosition,
            new Vector2(MoneyX, -MoneyY + (nearMoney ? 6 : 0)),blend);
        seat.Stack.text=Mathf.RoundToInt(seat.DisplayedStack).ToString("N0");
        bool changing=Time.unscaledTime<seat.ChangeUntil&&seat.LastDelta!=0;
        seat.Delta.text=changing?seat.LastDelta.ToString("+0;-0;0"):CasinoLanguage.T("CHIPS");
        seat.Delta.color=changing?(seat.LastDelta>0?Gold:Alert):Muted;
    }
}
}
