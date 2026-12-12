using System;
using System.Collections.Generic;
using UnityEngine;
using static CasinoLanguage;

public sealed partial class CasinoConsole
{
    readonly System.Random baccaratRandom = new System.Random();
    BaccaratRound baccarat;
    BaccaratSide baccaratBet;
    bool chooseBaccaratBet;
    internal bool BaccaratLocked => baccarat != null && baccarat.Step != BaccaratStep.Bet && baccarat.Step != BaccaratStep.Finished;
    internal void ResetBaccarat() { baccarat = null; baccaratBet = BaccaratSide.Player; chooseBaccaratBet = false; }

    static string Side(BaccaratSide side) => side == BaccaratSide.Player ? (Chinese ? "闲" : "Player") :
        side == BaccaratSide.Banker ? (Chinese ? "庄" : "Banker") : (Chinese ? "和" : "Tie");

    internal string BaccaratHint
    {
        get
        {
            switch (baccarat?.Step ?? BaccaratStep.Bet)
            {
                case BaccaratStep.Bet: return Chinese ? "默认押闲。可直接发牌，或先更换下注方。" : "The guest backs Player by default. Deal now or change the wager.";
                case BaccaratStep.Intervene: return Chinese ? "闲先拿第一张，庄拿第二张。可交换一次，再开牌。" :
                    "Player gets the top card, Banker the next. Swap once or keep the order, then reveal.";
                case BaccaratStep.Draw: return Chinese ? "按补牌规则发第三张。点数只看个位。" : "Deal the required third cards. Only the last digit counts.";
                case BaccaratStep.Settle: return Chinese ? "核对双方点数，结算赌客下注。" : "Check the totals and settle the guest’s wager.";
                default: return Chinese ? "本局已结算，选择强化。" : "Round settled. Choose an upgrade.";
            }
        }
    }

    static string Rank(int card)
    {
        int rank = card % 13 + 1;
        return rank == 1 ? "A" : rank == 11 ? "J" : rank == 12 ? "Q" : rank == 13 ? "K" : rank.ToString();
    }

    void Hand(float y, BaccaratSide side, IReadOnlyList<int> cards, int points)
    {
        Text(new Rect(440, y, 82, 54), Side(side), 21, Paper, true);
        for (int i = 0; i < 3; i++)
        {
            var box = new Rect(525 + i * 60, y, 42, 54);
            if (i < cards.Count)
            {
                int card = cards[i];
                // Baccarat's suit order is the reverse of the shared deck's.
                PixelCasinoSkin.DrawCard(box, Rank(card), 3 - card / 13);
            }
            else if (i < 2) PixelCasinoSkin.DrawCard(box, null);
        }
        Text(new Rect(715, y, 194, 54), (Chinese ? "点数  " : "Total  ") + points, 23, Gold, true);
    }

    void DrawBaccarat(CasinoSession session)
    {
        if (baccarat == null) baccarat = new BaccaratRound(baccaratRandom);
        var step = baccarat.Step;
        var patron = session.SeatName(BaccaratRound.Table);
        var portrait = new Rect(104, 118, 100, 146);
        CasinoCharacterArt.DrawPortrait(portrait,
            patron == null ? CasinoCharacterArt.Guest(1) : CasinoCharacterArt.SpriteFor(session.SeatLook));
        if (portrait.Contains(Event.current.mousePosition))
            CasinoGuestDisplay.Info(new Vector2(portrait.center.x, portrait.yMax + 34),
                patron == null ? (Chinese ? "本桌赌客" : "Table guest") : CasinoGuestDisplay.DisplayName(patron, session.Tracks(BaccaratRound.Table)),
                session.SeatedPatron >= 0 ? T("Baccarat") + " · " + T(CasinoSession.PatronTrait(session.SeatedPatron)) : T("Baccarat"));
        var side = step == BaccaratStep.Bet ? baccaratBet : baccarat.Bet;
        CasinoChipStack.Draw(new Vector2(35, 362), 20, .8f);
        Text(new Rect(69, 333, 226, 44), (Chinese ? "下注  " : "Wager  ") + Side(side) + "   /   20", 19, Paper);
        Text(new Rect(29, 388, 274, 87), session.Tracks(BaccaratRound.Table) ? T(session.WishAction) :
            (Chinese ? "闲赢赔 20，庄赢赔 19，押和赢赔 160。和局退还庄闲注。" :
            "Net win on 20 chips: Player +20, Banker +19, Tie +160. A tie returns Player and Banker stakes."), 15, Mist, false, TextAnchor.UpperLeft, true);

        Text(new Rect(365, 104, 600, 60), BaccaratHint, 19, Paper, true, TextAnchor.MiddleLeft, true);
        PixelCasinoSkin.DrawTableFelt(new Rect(333, 146, 662, 193));
        Hand(178, BaccaratSide.Player, baccarat.Player, baccarat.PlayerPoints);
        Hand(239, BaccaratSide.Banker, baccarat.Banker, baccarat.BankerPoints);
        if (step == BaccaratStep.Bet)
        {
            if (!chooseBaccaratBet)
            {
                if (Button(new Rect(366, 340, 280, 48), Chinese ? "更换下注方" : "Change wager", Mist)) chooseBaccaratBet = true;
            }
            else for (int i = 0; i < 3; i++)
            {
                var option = (BaccaratSide)i;
                if (Button(new Rect(366 + i * 155, 340, 143, 48), (side == option ? "●  " : "") + Side(option), side == option ? Gold : Mist))
                {
                    baccaratBet = option;
                    chooseBaccaratBet = false;
                }
            }
        }
        else if (step == BaccaratStep.Intervene)
        {
            Text(new Rect(366, 331, 300, 65), (Chinese ? "牌靴  " : "Shoe  ") + Rank(baccarat.Top) + "  /  " + Rank(baccarat.Second), 20, Gold, true);
            if (!baccarat.Swapped && Button(new Rect(687, 339, 276, 48), Chinese ? "交换两张牌" : "Swap the two cards", Jade) &&
                baccarat.Swap()) CasinoSfx.Play(CasinoCue.CardSwap, .68f);
            if (baccarat.Swapped) Text(new Rect(687, 339, 276, 48), Chinese ? "本局已交换" : "Swap used", 17, Mist);
        }
        else if (step == BaccaratStep.Settle || step == BaccaratStep.Finished)
            Text(new Rect(366, 331, 590, 70), Side(baccarat.Winner) + (Chinese ? "  /  赌客净收益  " : "  /  Guest net  ") + Signed(baccarat.GuestNet), 23, Gold, true);

        string primary = step == BaccaratStep.Bet ? (Chinese ? "押" + Side(baccaratBet) + " 20 · 发牌" : "Bet 20 on " + Side(baccaratBet) + " · Deal") :
            step == BaccaratStep.Intervene ? (Chinese ? "开第二张牌" : "Reveal second cards") :
            step == BaccaratStep.Draw ? (Chinese ? "按规则补牌" : "Deal third cards") : (Chinese ? "结算本局" : "Settle wager");
        if (step == BaccaratStep.Finished || !Button(new Rect(366, 422, 597, 58), primary, Jade, true)) return;
        switch (step)
        {
            case BaccaratStep.Bet:
                if (baccarat.LockBet(baccaratBet)) CasinoSfx.DealCard();
                break;
            case BaccaratStep.Intervene:
                if (baccarat.Reveal()) CasinoSfx.Play(CasinoCue.CardFlip, .52f);
                break;
            case BaccaratStep.Draw:
                if (baccarat.DrawThird()) CasinoSfx.DealCard();
                break;
            case BaccaratStep.Settle:
                if (baccarat.Settle(session)) tableResultVisibleUntil = Time.unscaledTime + 1.0f;
                break;
        }
    }
}
