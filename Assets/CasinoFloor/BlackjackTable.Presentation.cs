using System;
using System.Collections.Generic;
using System.Linq;
using CyberCasino.GuestBehavior;
using DealerPrototype;
using UnityEngine;
using static CasinoFeedOverlay;
using static CasinoLanguage;

internal sealed partial class BlackjackTable
{
    static readonly Color Ink = new Color32(11, 20, 29, 255);
    static readonly Color Felt = new Color32(22, 54, 49, 255);
    static readonly Color Slate = new Color32(20, 33, 44, 255);
    static readonly Color Rule = new Color32(61, 82, 92, 255);
    static readonly Color Paper = new Color32(236, 238, 220, 255);
    static readonly Color Jade = new Color32(92, 228, 194, 255);
    static readonly Color Gold = new Color32(250, 195, 109, 255);
    static readonly Color Rose = new Color32(245, 145, 145, 255);
    static readonly Color RedSuit = new Color32(153, 47, 65, 255);
    static readonly string[] Suits = { "♣", "♦", "♥", "♠" };

    GUIStyle title, body, accent, centered, cardFace, smallCardFace, button;

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        GUI.BeginGroup(area);
        try
        {
            Fill(new Rect(0, 0, area.width, area.height), Ink);
            Fill(new Rect(0, 0, area.width, 2), Gold);
            GUI.Label(new Rect(24, 16, 332, 38), T("Blackjack"), title);
            if (Button(new Rect(789, 19, 187, 34), "Return to lobby", CanLeave && (session == null || !session.Run.HasOffer)))
            {
                leave();
                return;
            }

            if (game == null)
            {
                GUI.Label(new Rect(24, 74, 740, 28), T("Guest catalog unavailable. Check the Console."), body);
                return;
            }

            string status = actionGuest == null ? T(actionKey) : actionHandIndex.HasValue
                ? F(actionKey, T(actionGuest), actionHandIndex.Value + 1) : F(actionKey, T(actionGuest));
            GUI.Label(new Rect(24, 61, 425, 29), status, accent);
            GUI.Label(new Rect(462, 61, 406, 29), T("Natural pays 3:2"), body);
            GUI.Label(new Rect(879, 61, 97, 29), F("Round {0}", roundNumber), accent);

            DrawDealer(new Rect(24, 102, 546, 165));
            DrawShoeControls(new Rect(582, 102, 394, 165));
            foreach (GuestState guest in snapshot.Guests)
                DrawGuest(guest, new Rect(24 + (guest.Seat - 1) * 322, 284, 308, 211));
            DrawControls(area.height);
        }
        finally { GUI.EndGroup(); }
    }

    void DrawDealer(Rect area)
    {
        Fill(area, Felt);
        GUI.Label(new Rect(area.x, area.y + 8, area.width, 26), T("Dealer"), centered);
        DrawHand(new Rect(area.x + 26, area.y + 41, area.width - 52, 69), game.VisibleDealerCards,
            game.DealerCardCount, VisibleDealerCount);
        float controlsY = area.y + 116;
        if (Button(new Rect(area.x + 253, controlsY, 88, 33), "Deal", CanDealNext)) TryDealNext();
        else if (Button(new Rect(area.x + 349, controlsY, 88, 33), "Hit", CanRequestDealerHit)) TryRequestDealerHit();
        else if (Button(new Rect(area.x + 445, controlsY, 88, 33), "Stand", CanStandDealer)) TryStandDealer();
        if (VisibleDealerCount == 0) return;

        string value = dealerRevealed ? HandLabel(new BlackjackHandValue(game.VisibleDealerCards)) :
            F("Upcard {0}", RankLabel(game.VisibleDealerCards[0]));
        if (!dealerRevealed && game.KnownDealerHoleCard is Card known)
            value += " · " + F("Known hole card {0}", RankLabel(known) + Suits[known.Suit]);
        GUI.Label(new Rect(area.x + 12, area.y + 121, 233, 26), value, centered);
    }

    void DrawGuest(GuestState guest, Rect area)
    {
        int seatIndex = guest.Seat - 1;
        bool active = (game.ActiveGuest?.Seat ?? highlightedSeat) == seatIndex;
        bool isWishGuest = guest.Id == wishGuestId;
        Fill(area, active ? Color.Lerp(Slate, Felt, .65f) : Slate);
        Fill(new Rect(area.x, area.y, area.width, 2), active ? Jade : isWishGuest ? Gold : Rule);
        var seat = game.Seats.FirstOrDefault(entry => entry.Seat == seatIndex);
        var seatResult = game.SeatSettlements.FirstOrDefault(entry => entry.Seat == seatIndex);
        float x = area.x + 12, w = area.width - 24;
        string name = T(guest.Name);
        if (isWishGuest) name += " · " + T("Wish guest");
        GUI.Label(new Rect(x, area.y + 9, w, 24), name, accent);
        GUI.Label(new Rect(x, area.y + 33, w, 22), GuestTraits(guest.Personality), body);
        GUI.Label(new Rect(x, area.y + 54, w, 23), F("Chip balance: {0}", guest.Chips), body);
        GUI.Label(new Rect(x + 164, area.y + 54, 124, 23), F("Alert {0}/100", guest.Alertness.ToString("0.#")), body);
        string wager = seat != null ? F("Wagers: {0} chips", seat.CommittedWager) : T(guest.HasLeft ? "Left the table" : "No wager");
        if (recorded && seatResult != null) wager = F("{0} · Net {1}", wager, Signed(seatResult.ChipDelta));
        GUI.Label(new Rect(x, area.y + 77, w, 22), wager, body);
        if (seat == null || seat.Cards.Count == 0) return;

        bool split = seat.Hands.Count == 2;
        float handWidth = split ? (w - 8) * .5f : w;
        for (int index = 0; index < seat.Hands.Count; index++)
        {
            float handX = x + index * (handWidth + 8);
            var hand = seat.Hands[index];
            bool activeHand = game.ActiveGuest?.Seat == seatIndex && game.ActiveHandIndex == index;
            if (split || activeHand || hand.IsDoubled)
            {
                if (activeHand)
                    Fill(new Rect(handX, area.y + 101, handWidth, 2), Jade);
                string label = split || activeHand ? F("Hand {0} · Bet {1}", index + 1, hand.Wager) : T("Doubled wager");
                GUI.Label(new Rect(handX, area.y + 101, handWidth, 20), label, centered);
            }

            var cardArea = split || activeHand || hand.IsDoubled ? new Rect(handX, area.y + 122, handWidth, 42) :
                new Rect(handX, area.y + 102, handWidth, 58);
            DrawHand(cardArea, hand.Cards, hand.Cards.Count, hand.Cards.Count, split);
            string value = hand.Cards.Count == 1 ? T("Waiting for card") : HandLabel(hand.Value);
            GUI.Label(new Rect(handX, area.y + 163, handWidth, 22), value, centered);
            if (activeHand)
                GUI.Label(new Rect(handX, area.y + 185, handWidth, 24), T(GuestActionLabel(game.PendingDeal)), centered);
            var result = game.Settlements.FirstOrDefault(entry => entry.Seat == seatIndex && entry.HandIndex == index);
            if (recorded && result != null)
            {
                Color previous = centered.normal.textColor;
                centered.normal.textColor = result.ChipDelta > 0 ? Jade : result.ChipDelta < 0 ? Rose : Paper;
                string caption = split ? OutcomeLabel(result.Outcome) + " · " + Signed(result.ChipDelta) :
                    F("{0} · Net {1}", OutcomeLabel(result.Outcome), Signed(result.ChipDelta));
                GUI.Label(new Rect(handX, area.y + 185, handWidth, 24), caption, centered);
                centered.normal.textColor = previous;
            }
        }
    }

    static string GuestActionLabel(BlackjackDealRequest request)
    {
        switch (request)
        {
            case BlackjackDealRequest.GuestHit: return "Waiting to deal";
            case BlackjackDealRequest.Double: return "Double · Waiting to deal";
            case BlackjackDealRequest.Split: return "Split · Waiting to deal";
            default: return "Choosing an action";
        }
    }

    void DrawHand(Rect area, IReadOnlyList<Card> cards, int count, int visible, bool compact = false)
    {
        if (count == 0) return;
        float width = compact ? 31f : 43f;
        GUIStyle faceStyle = compact ? smallCardFace : cardFace;
        float step = count == 1 ? 0 : Mathf.Min(width + 8f, (area.width - width) / (count - 1));
        float x = area.center.x - (width + step * (count - 1)) * .5f;
        for (int i = 0; i < count; i++)
        {
            var card = new Rect(x + step * i, area.y, width, area.height);
            Fill(card, Paper);
            if (i >= visible)
            {
                Fill(new Rect(card.x + 2, card.y + 2, card.width - 4, card.height - 4), Rule);
                Fill(new Rect(card.x + 6, card.y + 6, card.width - 12, card.height - 12), Slate);
                Fill(new Rect(card.center.x - 3, card.center.y - 7, 6, 14), Gold);
                continue;
            }

            Card face = cards[i];
            faceStyle.normal.textColor = face.Suit == 1 || face.Suit == 2 ? RedSuit : Ink;
            GUI.Label(new Rect(card.x + 3, card.y + 2, width - 3, 22), RankLabel(face) + Suits[face.Suit], faceStyle);
            GUI.Label(new Rect(card.x + 3, card.y + card.height * .43f, width - 3, 22), Suits[face.Suit], faceStyle);
        }
    }

    void DrawControls(float height)
    {
        var action = new Rect(732, height - 57, 244, 38);
        if (HasInspection)
        {
            string initiator = snapshot.Guests.First(guest => guest.Id == snapshot.PendingInspection.InitiatorGuestId).Name;
            bool canPurge = session.Credits >= PurgeCost;
            string notice = F("{0} requests an inspection", T(initiator));
            if (!canPurge) notice += " · " + T("Not enough credits to purge");
            GUI.Label(new Rect(24, height - 53, 558, 31), notice, accent);
            if (Button(new Rect(588, action.y, 184, action.height), F("Purge trace ({0} cr)", PurgeCost), canPurge)) TryPurgeInspection();
            else if (Button(new Rect(784, action.y, 192, action.height), "Confirm tampering")) TryConfirmInspection();
        }
        else if (game.Phase == BlackjackPhase.Betting && Button(action, "Lock wagers", game.Seats.Count > 0)) LockBets();
        else if (IsShowingResult && Button(action, "Choose an upgrade")) ShowUpgrades();

        if (recorded)
            GUI.Label(new Rect(24, height - 53, 688, 31), Receipt(session.LastResult), accent);
    }

    void DrawShoeControls(Rect area)
    {
        Fill(area, Slate);
        float x = area.x + 12;
        string top = game.CardsRemaining > 0 ? ShoeCardLabel(0) : "—";
        string second = game.CardsRemaining > 1 ? ShoeCardLabel(1) : "—";
        GUI.Label(new Rect(x, area.y + 5, 361, 23), F("Shoe top · {0} / {1}", top, second), accent);
        DrawSkillButton(x, area.y + 32, BlackjackSkill.PeekShoe, "Peek at shoe ({0})", game.PeeksLeft);
        DrawSkillButton(x, area.y + 63, BlackjackSkill.DivertHit, "Divert hit ({0})", game.InterventionsLeft);
        DrawSkillButton(x, area.y + 94, BlackjackSkill.BuryTop, "Bury top card ({0})", game.InterventionsLeft);

        if (pendingSkill.HasValue)
        {
            GUI.Label(new Rect(x, area.y + 129, 226, 27), F("Skill in progress · {0:0.0} s", skillSecondsRemaining), accent);
            if (Button(new Rect(x + 238, area.y + 128, 130, 29), "Cancel action")) CancelSkill();
        }
        else
        {
            string notice = skillNotice == null ? T("Divert and bury share one use") : T(skillNotice);
            GUI.Label(new Rect(x, area.y + 129, 368, 26), notice, body);
        }
    }

    void DrawSkillButton(float x, float y, BlackjackSkill skill, string label, int charges)
    {
        BlackjackSkillBlock block = GetSkillBlock(skill);
        if (Button(new Rect(x, y, 164, 27), F(label, charges), block == BlackjackSkillBlock.None)) TryStartSkill(skill);
        GUI.Label(new Rect(x + 173, y + 1, 196, 26), block == BlackjackSkillBlock.None
            ? T("Available now")
            : T(SkillBlockLabel(block)), body);
    }

    static string SkillBlockLabel(BlackjackSkillBlock block)
    {
        switch (block)
        {
            case BlackjackSkillBlock.Busy: return "Action in progress";
            case BlackjackSkillBlock.Inspection: return "Inspection pending";
            case BlackjackSkillBlock.NoCharges: return "No uses left";
            case BlackjackSkillBlock.NeedGuestHit: return "Wait for a guest hit";
            case BlackjackSkillBlock.NeedDealerDraw: return "Wait for a dealer draw";
            case BlackjackSkillBlock.ShortShoe: return "Too few cards in shoe";
            default: return "Available during play";
        }
    }

    string ShoeCardLabel(int offset)
    {
        Card? card = game.KnownShoeCard(offset);
        return card.HasValue ? RankLabel(card.Value) + Suits[card.Value.Suit] : "?";
    }

    bool Button(Rect area, string key, bool enabled = true)
    {
        bool previous = GUI.enabled;
        GUI.enabled = previous && enabled;
        bool pressed = GUI.Button(area, T(key), button);
        GUI.enabled = previous;
        return pressed;
    }

    static string HandLabel(BlackjackHandValue hand)
    {
        if (hand.IsNatural) return T("Natural blackjack");
        if (hand.IsBust) return F("Bust {0}", hand.Total);
        return F(hand.IsSoft ? "Soft {0}" : "{0} points", hand.Total);
    }

    static string OutcomeLabel(BlackjackOutcome outcome)
    {
        switch (outcome)
        {
            case BlackjackOutcome.NaturalWin: return T("Natural win");
            case BlackjackOutcome.Win: return T("Guest win");
            case BlackjackOutcome.Loss: return T("House win");
            default: return T("Push");
        }
    }

    static string RankLabel(Card card) => card.Rank == 10 ? "10" : "23456789TJQKA"[card.Rank - 2].ToString();
    static string Signed(long value) => value.ToString("+0;-0;0");

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle(GUI.skin.label) { font = UiFont, fontSize = 15 };
        body.normal.textColor = Paper;
        title = new GUIStyle(body) { fontSize = 27, fontStyle = FontStyle.Bold };
        accent = new GUIStyle(body) { fontStyle = FontStyle.Bold };
        accent.normal.textColor = Jade;
        centered = new GUIStyle(accent) { alignment = TextAnchor.MiddleCenter };
        cardFace = new GUIStyle(body) { fontStyle = FontStyle.Bold, padding = new RectOffset() };
        smallCardFace = new GUIStyle(cardFace) { fontSize = 12 };
        button = new GUIStyle(GUI.skin.button) { font = UiFont, fontSize = 15 };
    }
}
