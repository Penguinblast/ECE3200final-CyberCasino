using UnityEngine;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    private static void AnimateSeat(SeatDisplay seat) {
        seat.Portrait.rectTransform.anchoredPosition=new Vector2(68,CasinoGuestFeedback.PortraitY(seat.Winner,seat.Loser,seat.Celebrating));
        seat.Emotion.text=CasinoGuestFeedback.Emotion(seat.Winner,seat.Loser,seat.Celebrating);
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
        seat.AlertFill.sizeDelta=new Vector2(8,64*seat.DisplayedAlert/100f);
        // 50 chips per visible token, capped at three stacks of ten; exact amount is on hover.
        int visible=seat.DisplayedStack<=0?0:Mathf.Clamp(Mathf.CeilToInt(seat.DisplayedStack/50f),1,30);
        for(int i=0;i<seat.ChipPieces.Length;i++)seat.ChipPieces[i].SetActive(i<visible);
        bool nearGuest=RectTransformUtility.RectangleContainsScreenPoint(seat.Root,Input.mousePosition,null);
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
