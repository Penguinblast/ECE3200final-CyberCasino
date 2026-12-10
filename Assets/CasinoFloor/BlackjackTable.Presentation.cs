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

    readonly DealerQte technique = new DealerQte();
    GUIStyle title, body, accent, centered, cardFace, smallCardFace, button;

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        GUI.BeginGroup(area);
        bool inputEnabled = GUI.enabled;
        GUI.enabled = inputEnabled && !technique.Active;
        try
        {
            Fill(new Rect(0, 0, area.width, area.height), Ink);
            Fill(new Rect(0, 0, area.width, 2), Gold);
            float right = area.width - 24;
            GUI.Label(new Rect(24, 12, 332, 38), T("Blackjack"), title);
            if (Button(new Rect(right - 187, 14, 187, 34), "Return to lobby", CanLeave && (session == null || !session.Run.HasOffer)))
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
            if (CanDealNext)
            {
                var recipient = NextRecipient();
                string name = recipient == null ? T("Dealer") : T(snapshot.Guests[recipient.Seat].Name);
                status = (Chinese ? "下一张发给 " : "Deal next to ") + name;
            }
            GUI.Label(new Rect(24, 51, 425, 29), status, accent);
            GUI.Label(new Rect(right - 424, 51, 310, 29), T("Natural pays 3:2"), body);
            GUI.Label(new Rect(right - 97, 51, 97, 29), F("Round {0}", roundNumber), accent);

            const float gap = 14f;
            const float skillWidth = 410f;
            const float guestTop = 302f;
            float seatWidth = (right - 24f - gap * (BlackjackGame.SeatCount - 1)) / BlackjackGame.SeatCount;
            var dealerArea = new Rect(24, 88, right - 24 - gap - skillWidth, 200);
            Rect? flightTarget = null;
            PixelCasinoSkin.Draw(new Rect(8, 264, area.width - 16, area.height - 310), "PokerFelt", ScaleMode.StretchToFill);
            DrawDealer(dealerArea, ref flightTarget);
            DrawShoeControls(new Rect(dealerArea.xMax + gap, dealerArea.y, skillWidth, dealerArea.height));
            foreach (GuestState guest in snapshot.Guests)
            {
                var guestArea = new Rect(24 + (guest.Seat - 1) * (seatWidth + gap), guestTop,
                    seatWidth, area.height - guestTop - 65);
                DrawGuest(guest, guestArea, ref flightTarget);
            }
            DrawControls(area.width, area.height);
            if (flightTarget.HasValue && cardInFlight is CardFlight flight)
                DrawFlyingCard(ShoeCardSlot(dealerArea), flightTarget.Value, flight.Face);
        }
        finally
        {
            GUI.enabled = inputEnabled;
            DealerQteArt.Draw(new Rect(area.width * .5f - 195, 290, 390, 145), technique);
            GUI.EndGroup();
        }
    }

    void DrawDealer(Rect area, ref Rect? flightTarget)
    {
        Fill(area, Felt);
        var dealerCards = new Rect(area.x + 20, area.y + 45, area.width - 190, 72);
        GUI.Label(new Rect(dealerCards.x, area.y + 8, dealerCards.width, 26), T("Dealer"), centered);
        DrawHand(dealerCards, game.VisibleDealerCards, game.DealerCardCount, VisibleDealerCount,
            -1, 0, false, ref flightTarget);
        DrawShoe(area);

        if (VisibleDealerCount > 0)
        {
            string value = dealerRevealed ? HandLabel(new BlackjackHandValue(game.VisibleDealerCards)) :
                F("Upcard {0}", RankLabel(game.VisibleDealerCards[0]));
            GUI.Label(new Rect(dealerCards.x, area.y + 120, dealerCards.width, 26), value, centered);
        }
        if (!dealerRevealed && game.KnownDealerHoleCard is Card known &&
            !(cardInFlight is CardFlight flight && flight.Seat == -1 && flight.Index == 1))
        {
            GUI.Label(new Rect(area.x + 20, area.y + 160, 130, 26), T("Known hole card"), body);
            DrawCard(new Rect(area.x + 152, area.y + 145, 32, 46), known, true);
        }

        float controlsY = area.yMax - 46;
        if (CanDealNext)
        {
            if (Button(new Rect(area.xMax - 176, controlsY, 162, 34), "Deal")) TryDealNext();
        }
        else if (CanStandDealer)
        {
            if (CanRequestDealerHit && Button(new Rect(area.xMax - 224, controlsY, 101, 34), "Hit")) TryRequestDealerHit();
            else if (Button(new Rect(area.xMax - 115, controlsY, 101, 34), "Stand")) TryStandDealer();
        }
    }

    static Rect ShoeCardSlot(Rect dealerArea) => new Rect(dealerArea.xMax - 113, dealerArea.y + 48, 48, 64);

    void DrawShoe(Rect dealerArea)
    {
        Rect mouth = ShoeCardSlot(dealerArea);
        GUI.Label(new Rect(mouth.center.x - 74, dealerArea.y + 8, 148, 26), T("Card shoe"), centered);
        Fill(new Rect(mouth.x - 14, mouth.y - 12, 76, 87), Ink);
        Fill(new Rect(mouth.x - 11, mouth.y - 9, 70, 81), Rule);
        Fill(new Rect(mouth.x - 7, mouth.y - 7, 62, 74), Slate);
        if (game.CardsRemaining > 0)
        {
            int layers = Mathf.Min(game.CardsRemaining, 3);
            for (int layer = layers - 1; layer >= 0; layer--)
                DrawCard(new Rect(mouth.x, mouth.y - layer * 3, mouth.width, mouth.height), null);
        }
        Fill(new Rect(mouth.x - 12, mouth.yMax - 2, 10, 13), Ink);
        Fill(new Rect(mouth.xMax + 2, mouth.yMax - 2, 10, 13), Ink);
        Fill(new Rect(mouth.x - 12, mouth.yMax + 7, 72, 3), Gold);
        GUI.Label(new Rect(mouth.center.x - 76, mouth.yMax + 12, 152, 24), F("{0} cards remaining", game.CardsRemaining), centered);
    }

    void DrawGuest(GuestState guest, Rect area, ref Rect? flightTarget)
    {
        int seatIndex = guest.Seat - 1;
        bool active = (CanDealNext ? NextRecipient()?.Seat : game.ActiveGuest?.Seat ?? highlightedSeat) == seatIndex;
        bool isWishGuest = guest.Id == wishGuestId && session.Tracks(BlackjackGame.AnchorId);
        if (active) Fill(new Rect(area.x + 6, area.y + 3, area.width - 12, 95), new Color(.16f, .22f, .20f, .75f));
        Fill(new Rect(area.x, area.y, area.width, 2), active ? Jade : isWishGuest ? Gold : Rule);
        var seat = game.Seats.FirstOrDefault(entry => entry.Seat == seatIndex);
        var seatResult = game.SeatSettlements.FirstOrDefault(entry => entry.Seat == seatIndex);
        float x = area.x + 12, w = area.width - 24;
        string name = T(guest.Name);
        if (isWishGuest) name += " · " + T("Wish guest");
        var portrait = guest.Name == session.SeatName(BlackjackGame.AnchorId)
            ? CasinoCharacterArt.SpriteFor(session.SeatLook) : CasinoCharacterArt.Guest(guest.IdentityId);
        CasinoCharacterArt.DrawPortrait(new Rect(area.xMax - 95, area.y - 13, 67, 108), portrait);
        float alert = Mathf.Clamp01((float)guest.Alertness / 100) * 78;
        Fill(new Rect(area.xMax - 18, area.y, 5, 78), PixelCasinoSkin.Rule);
        Fill(new Rect(area.xMax - 18, area.y + 78 - alert, 5, alert), PixelCasinoSkin.Alert);
        GUI.Label(new Rect(x, area.y + 9, w, 24), name, accent);
        GUI.Label(new Rect(x, area.y + 33, w, 22), GuestTraits(guest.Personality), body);
        var cash = new Rect(x, area.y + 58, 85, 17);
        int chipCount = Mathf.Clamp(Mathf.CeilToInt(guest.Chips / 30f), 0, 20);
        for (int chip = 0; chip < chipCount; chip++)
            Fill(new Rect(cash.x + chip / 5 * 16, cash.yMax - chip % 5 * 3, 13, 3), chip % 2 == 0 ? Gold : Rose);
        if (cash.Contains(Event.current.mousePosition))
            GUI.Label(new Rect(cash.xMax, cash.y - 7, 140, 25), F("Chip balance: {0}", guest.Chips), body);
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

            var cardArea = new Rect(handX, area.y + 123, handWidth, 58);
            DrawHand(cardArea, hand.Cards, hand.Cards.Count, hand.Cards.Count, seatIndex, index, split, ref flightTarget);
            string value = hand.Cards.Count == 1 ? T("Waiting for card") : HandLabel(hand.Value);
            GUI.Label(new Rect(handX, area.y + 181, handWidth, 22), value, centered);
            if (activeHand)
                GUI.Label(new Rect(handX, area.y + 203, handWidth, 24), T(GuestActionLabel(game.PendingDeal)), centered);
            var result = game.Settlements.FirstOrDefault(entry => entry.Seat == seatIndex && entry.HandIndex == index);
            if (recorded && result != null)
            {
                Color previous = centered.normal.textColor;
                centered.normal.textColor = result.ChipDelta > 0 ? Jade : result.ChipDelta < 0 ? Rose : Paper;
                string caption = split ? OutcomeLabel(result.Outcome) + " · " + Signed(result.ChipDelta) :
                    F("{0} · Net {1}", OutcomeLabel(result.Outcome), Signed(result.ChipDelta));
                GUI.Label(new Rect(handX, area.y + 203, handWidth, 24), caption, centered);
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

    void DrawHand(Rect area, IReadOnlyList<Card> cards, int count, int visible, int seat, int hand,
        bool compact, ref Rect? flightTarget)
    {
        if (count == 0) return;
        float width = compact ? 34f : 48f;
        float step = count == 1 ? 0 : Mathf.Min(width + 8f, (area.width - width) / (count - 1));
        float x = area.center.x - (width + step * (count - 1)) * .5f;
        for (int i = 0; i < count; i++)
        {
            var slot = new Rect(x + step * i, area.y, width, area.height);
            if (cardInFlight is CardFlight flight && flight.Seat == seat && flight.Hand == hand && flight.Index == i)
            {
                flightTarget = slot;
            }
            else DrawCard(slot, i < visible ? cards[i] : (Card?)null, compact);
        }
    }

    void DrawCard(Rect card, Card? face, bool compact = false)
    {
        Fill(card, Paper);
        if (!face.HasValue)
        {
            Fill(new Rect(card.x + 2, card.y + 2, card.width - 4, card.height - 4), Rule);
            Fill(new Rect(card.x + 6, card.y + 6, card.width - 12, card.height - 12), Slate);
            Fill(new Rect(card.center.x - 3, card.center.y - 7, 6, 14), Gold);
            return;
        }

        Card value = face.Value;
        GUIStyle style = compact ? smallCardFace : cardFace;
        style.normal.textColor = value.Suit == 1 || value.Suit == 2 ? RedSuit : Ink;
        GUI.Label(new Rect(card.x + 2, card.y + 2, card.width - 4, 22), RankLabel(value), style);
        GUI.Label(new Rect(card.x + 2, card.y + card.height * .43f, card.width - 4, 22), Suits[value.Suit], style);
    }

    void DrawFlyingCard(Rect origin, Rect target, Card? face)
    {
        float remaining = flightSecondsRemaining / DealDuration;
        float progress = 1f - remaining * remaining;
        Vector2 position = Vector2.Lerp(origin.position, target.position, progress);
        Vector2 size = Vector2.Lerp(origin.size, target.size, progress);
        position.y -= Mathf.Sin(progress * Mathf.PI) * 14f;
        Fill(new Rect(position + new Vector2(3, 4), size), Ink);
        DrawCard(new Rect(position, size), face, target.width < 40f);
    }

    void DrawControls(float width, float height)
    {
        float right = width - 24;
        var action = new Rect(right - 244, height - 57, 244, 38);
        if (HasInspection)
        {
            string initiator = snapshot.Guests.First(guest => guest.Id == snapshot.PendingInspection.InitiatorGuestId).Name;
            bool canPurge = session.Credits >= PurgeCost;
            string notice = F("{0} requests an inspection", T(initiator));
            if (!canPurge) notice += " · " + T("Not enough credits to purge");
            GUI.Label(new Rect(24, height - 53, right - 424, 31), notice, accent);
            if (Button(new Rect(right - 388, action.y, 184, action.height), F("Purge trace ({0} cr)", PurgeCost), canPurge)) TryPurgeInspection();
            else if (Button(new Rect(right - 192, action.y, 192, action.height), "Confirm tampering")) TryConfirmInspection();
        }
        else if (game.Phase == BlackjackPhase.Betting && Button(action, "Lock wagers", game.Seats.Count > 0)) LockBets();
        else if (IsShowingResult && Button(action, "Choose an upgrade")) ShowUpgrades();

        if (recorded)
            GUI.Label(new Rect(24, height - 53, action.x - 36, 31), Receipt(session.LastResult), accent);
    }

    bool showAllShoeSkills;

    void DrawShoeControls(Rect area)
    {
        Fill(area, Slate);
        float x = area.x + 14;
        if (game.Phase == BlackjackPhase.Betting || recorded || HasInspection)
        {
            GUI.Label(new Rect(x, area.y + 25, 194, 115), game.Phase == BlackjackPhase.Betting
                ? (Chinese ? "赌客已经下注。先锁定下注，再发第一张牌。" : "Wagers are in. Lock them to begin the deal.")
                : HasInspection ? T("Inspection pending") : T("Choose an upgrade"), body);
        }
        else
        {
            if (Button(new Rect(x, area.y + 10, 192, 29), showAllShoeSkills
                ? (Chinese ? "收起牌靴工具" : "Hide shoe tools")
                : (Chinese ? "牌靴工具" : "Shoe tools"))) showAllShoeSkills = !showAllShoeSkills;
            if (showAllShoeSkills)
            {
                DrawSkillButton(x, area.y + 43, BlackjackSkill.PeekShoe, "Peek at shoe ({0})", game.PeeksLeft);
                var intervention = game.Phase == BlackjackPhase.DealerTurn ? BlackjackSkill.BuryTop : BlackjackSkill.DivertHit;
                DrawSkillButton(x, area.y + 99, intervention, intervention == BlackjackSkill.BuryTop
                    ? "Bury top card ({0})" : "Divert hit ({0})", game.InterventionsLeft);
            }
            else GUI.Label(new Rect(x, area.y + 55, 192, 90),
                Chinese ? "需要看牌或改变下一张牌时，展开工具。" : "Open tools to inspect or change the next card.", body);
        }

        Fill(new Rect(area.x + 220, area.y + 12, 1, 142), Rule);
        float previewX = area.x + 230;
        const float previewWidth = 168f;
        GUI.Label(new Rect(previewX, area.y + 8, previewWidth, 26), T("Shoe preview"), centered);
        int count = Mathf.Min(2, game.CardsRemaining);
        bool showing = IsShowingPeek;
        float left = previewX + (previewWidth - (count * 48 + (count - 1) * 12)) * .5f;
        for (int offset = 0; offset < count; offset++)
        {
            var slot = new Rect(left + offset * 60, area.y + 41, 48, 66);
            DrawCard(slot, showing ? game.KnownShoeCard(offset) : null);
        }
        if (showing && Button(new Rect(previewX + 20, area.y + 117, 128, 29), "Close preview")) ClosePeek();

        if (pendingSkill.HasValue)
        {
            GUI.Label(new Rect(x, area.y + 162, 226, 27), F("Skill in progress · {0:0.0} s", skillSecondsRemaining), accent);
            if (Button(new Rect(area.xMax - 144, area.y + 162, 130, 29), "Cancel action")) CancelSkill();
        }
        else
        {
            string notice = skillNotice == null ? T("Divert and bury share one use") : T(skillNotice);
            GUI.Label(new Rect(x, area.y + 162, area.width - 28, 26), notice, body);
        }
    }

    void DrawSkillButton(float x, float y, BlackjackSkill skill, string label, int charges)
    {
        BlackjackSkillBlock block = GetSkillBlock(skill);
        if (Button(new Rect(x, y, 192, 27), F(label, charges), block == BlackjackSkillBlock.None))
        {
            var pattern = skill == BlackjackSkill.PeekShoe ? QtePattern.Glance :
                skill == BlackjackSkill.DivertHit ? QtePattern.Precision : QtePattern.Tap;
            technique.Start(T(label).Replace("{0}", charges.ToString()), pattern, session.Run.WorkMultiplier,
                (result, _) => result == QteResult.Success && TryStartSkill(skill));
        }
        GUI.Label(new Rect(x, y + 27, 192, 22), block == BlackjackSkillBlock.None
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

    bool Button(Rect area, string key, bool enabled = true)
    {
        bool previous = GUI.enabled;
        GUI.enabled = previous && enabled;
        var kind = key == "Return to lobby" ? CasinoControls.Kind.Back :
            key == "Confirm tampering" ? CasinoControls.Kind.Danger :
            key == "Deal" || key == "Lock wagers" || key == "Choose an upgrade" ? CasinoControls.Kind.Primary : CasinoControls.Kind.Normal;
        bool pressed = GUI.Button(area, T(key), CasinoControls.Button(16, kind));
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
        button = CasinoControls.Button(15);
    }
}
