using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;

namespace CyberCasino.Poker
{
    public sealed partial class PokerTableView
    {
        private static readonly Color Ink = Rgb(0xEDE9DD);
        private static readonly Color Muted = Rgb(0xA5B5B5);
        private static readonly Color Gold = Rgb(0xF4C982);
        private static readonly Color Edge = Rgb(0x375054);
        private static readonly Color PanelFill = Rgb(0x152428);
        private static readonly Color ActingPanel = Rgb(0x27312C);
        private static readonly Color Alert = Rgb(0xFDA197);
        private static readonly Color Paper = Rgb(0xFAEDD1);
        private static readonly Color EmptyCard = Rgb(0x20473E);
        private static readonly Color DarkSuit = Rgb(0x152A2C);
        private static readonly Color RedSuit = Rgb(0xA7293A);
        [SerializeField] private Sprite tableFelt;
        [SerializeField] private Sprite cardBack;
        private RectTransform layout;
        private readonly List<(Text Label, string Key)> localizedLabels = new List<(Text, string)>();
        private bool? displayedChinese;
        private Button languageButton;
        private Text languageLabel;
        private Button lobbyButton;
        private Button handButton;
        private Button settlementReturn;
        private Text handButtonLabel;
        private Text settlementText;
        private Text titleText;
        private Text linkStatus;
        private Button settlementNext;
        private Action nextAction;
        private GameObject settlementOverlay;
        private Action lobbyAction;
        private Action handAction;

        private void RefreshLanguage()
        {
            if (displayedChinese == Chinese) return;
            displayedChinese = Chinese;
            foreach (var entry in localizedLabels)
                entry.Label.text = T(entry.Key);
            languageLabel.text = SwitchLabel;
            if (reactionNotice.activeSelf) RenderLatestReaction();
        }

        public void SetLobbyAction(Action exit)
        {
            EnsureLayout();
            lobbyAction = exit;
            lobbyButton.gameObject.SetActive(exit != null);
            settlementReturn.gameObject.SetActive(exit != null);
        }

        internal void SetHandAction(string label, Action action)
        {
            EnsureLayout();
            handAction = action;
            handButtonLabel.text = label;
            handButton.gameObject.SetActive(action != null);
        }

        internal void SetLinkStatus(string title, string status)
        {
            EnsureLayout();
            titleText.text = title;
            linkStatus.text = status;
        }

        internal void SetNextHand(Action next)
        {
            EnsureLayout();
            nextAction = next;
            settlementNext.gameObject.SetActive(next != null);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal (Button Deal, Button NextStreet, Text DealerWindow) AddPreviewToolbar(
            Action nextActor, Action subtract, Action reset, Action add, Action toggleDealerWindow,
            Action reactionA, Action reactionB, Action deal, Action nextStreet, Action newHand)
        {
            EnsureLayout();
            var tools = Panel(layout, "Development preview", 58, 670, 1164, 36, Edge, PanelFill);
            Label(tools, "Label", "DEV PREVIEW", 12, 0, 96, 34, 13, Gold, TextAnchor.MiddleLeft, true);
            MakeButton(tools, "Next actor", 112, 3, 94, 28, nextActor, true);
            MakeButton(tools, "-5 s", 211, 3, 43, 28, subtract, true);
            MakeButton(tools, "Reset time", 259, 3, 84, 28, reset, true);
            MakeButton(tools, "+5 s", 348, 3, 43, 28, add, true);
            var dealerWindow = MakeButton(tools, "Dealer window", 399, 3, 153, 28, toggleDealerWindow, true);
            var dealButton = MakeButton(tools, "Deal hands", 559, 3, 89, 28, deal, true);
            var nextStreetButton = MakeButton(tools, "Next street", 653, 3, 96, 28, nextStreet, true);
            MakeButton(tools, "New hand", 754, 3, 82, 28, newHand, true);
            MakeButton(tools, "Test A (Seat 02)", 844, 3, 143, 28, reactionA);
            MakeButton(tools, "Test B (Seat 03)", 992, 3, 155, 28, reactionB);
            return (dealButton, nextStreetButton, dealerWindow.GetComponentInChildren<Text>());
        }
#endif

        private void EnsureLayout()
        {
            if (layout != null) return;

            var canvas = new GameObject("Dealer View UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var canvasRect = (RectTransform)canvas.transform;
            var backdrop = Block(canvasRect, "Room background", 0, 0, 0, 0, Rgb(0x0C171B)).rectTransform;
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            layout = Place(canvasRect, "Fixed dealer composition", 0, 0, 1280, 720);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
            layout.anchoredPosition = Vector2.zero;

            Block(layout, "Back wall", 0, 81, 1280, 271, Rgb(0x142429));
            Block(layout, "Wall trim", 0, 234, 1280, 2, Rgb(0x304244));
            Block(layout, "Title rule", 58, 76, 1164, 1, Edge);
            Block(layout, "Title accent", 58, 27, 4, 35, Gold);
            titleText = Label(layout, "Table title", "", 74, 19, 420, 48, 33, Ink, TextAnchor.MiddleLeft, true);
            handButton = MakeButton(layout, "Hand action", 838, 26, 201, 34, () => handAction?.Invoke(), true);
            handButtonLabel = handButton.GetComponentInChildren<Text>();
            handButton.gameObject.SetActive(false);
            lobbyButton = MakeButton(layout, "Lobby  [Esc]", 1053, 26, 169, 34, () => lobbyAction?.Invoke(), true);
            lobbyButton.gameObject.SetActive(false);
            languageButton = MakeButton(layout, "Language", 692, 26, 124, 34, () =>
            {
                Toggle();
                RefreshLanguage();
                LanguageChanged?.Invoke();
            });
            languageLabel = languageButton.GetComponentInChildren<Text>();
            languageLabel.text = SwitchLabel;

            var felt = Block(layout, "Perspective table", 38, 241, 1204, 349, Color.white);
            felt.sprite = tableFelt;
            felt.enabled = tableFelt != null;

            for (int i = 0; i < seats.Length; i++)
                seats[i] = BuildSeat(i, 147 + i * 335, i == 1 ? 94 : 107);

            streetText = Label(layout, "Street", "", 386, 277, 508, 25, 20, Ink, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < cards.Length; i++)
                cards[i] = BuildCard(layout, "Community card " + (i + 1), 435 + i * 84, 308, 74, 94, true);

            var pot = Panel(layout, "Pot display", 528, 427, 224, 65, Rgb(0x638071), Rgb(0x122B28));
            potChips = BuildChips(pot, 16, 24, 1);
            Label(pot, "Pot label", "TOTAL POT", 75, 7, 130, 17, 13, Muted, TextAnchor.MiddleLeft, true);
            potText = Label(pot, "Pot amount", "", 75, 23, 130, 33, 29, Gold, TextAnchor.MiddleLeft, true);
            BuildReactionNotice();

            var dealer = Panel(layout, "Dealer console", 58, 543, 1164, 113, Rgb(0x956F4A), Rgb(0x142327));
            Label(dealer, "Actor label", "CURRENT TURN", 22, 17, 215, 18, 13, Muted, TextAnchor.MiddleLeft, true);
            actorText = Label(dealer, "Current actor", "", 22, 37, 215, 52, 34, Ink, TextAnchor.MiddleLeft, true);
            Block(dealer, "Actor divider", 246, 19, 1, 73, Edge);
            timerHeading = Label(dealer, "Timer label", "", 270, 17, 104, 18, 13, Muted, TextAnchor.MiddleLeft, true);
            secondsText = Label(dealer, "Remaining seconds", "", 270, 37, 106, 52, 39, Ink, TextAnchor.MiddleLeft, true);
            secondsText.resizeTextMinSize = 12;
            Label(dealer, "Timer target label", "TIMER FOR", 389, 17, 137, 18, 13, Muted, TextAnchor.MiddleLeft, true);
            timerTargetText = Label(dealer, "Timer target", "", 389, 37, 137, 52, 20, Ink, TextAnchor.MiddleLeft, true);
            Block(dealer, "Skill divider", 542, 19, 1, 73, Edge);
            Label(dealer, "Skill label", "REMOTE OPERATIONS", 567, 17, 574, 18, 13, Muted, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < skills.Length; i++)
            {
                var button = MakeButton(dealer, "Skill " + (i + 1), 567 + i * 193, 41, 180, 38);
                var skillLabel = button.GetComponentInChildren<Text>();
                var reason = Label((RectTransform)button.transform, "Disabled reason", "", 4, 40, 172, 29,
                    12, Alert, TextAnchor.MiddleCenter);
                var skill = new SkillDisplay { Button = button, Label = skillLabel, DisabledReason = reason };
                button.onClick.AddListener(() =>
                {
                    if (button.isActiveAndEnabled && button.IsInteractable() && !string.IsNullOrEmpty(skill.Id))
                    {
                        PlayButtonClick();
                        SkillRequested?.Invoke(skill.Id);
                    }
                });
                skills[i] = skill;
            }

            linkStatus = Label(layout, "Link status", "", 63, 663, 1154, 36, 16, Muted, TextAnchor.MiddleLeft);
            BuildSettlement();
        }

        private void BuildSettlement()
        {
            var shade = Block(layout, "Settlement", 0, 0, 1280, 720, new Color32(6, 11, 13, 210));
            shade.raycastTarget = true;
            var dialog = Panel(shade.rectTransform, "Settlement dialog", 377, 231, 526, 253, Gold, PanelFill);
            Label(dialog, "Heading", "HAND SETTLEMENT", 20, 22, 484, 45, 28, Gold, TextAnchor.MiddleCenter, true);
            settlementText = Label(dialog, "Result", "", 25, 75, 474, 84, 21, Ink, TextAnchor.MiddleCenter);
            settlementReturn = MakeButton(dialog, "Return to lobby", 41, 183, 214, 43, () => lobbyAction?.Invoke(), true);
            settlementNext = MakeButton(dialog, "Next hand", 271, 183, 214, 43, () => nextAction?.Invoke(), true);
            settlementNext.gameObject.SetActive(false);
            settlementReturn.gameObject.SetActive(false);
            settlementOverlay = shade.gameObject;
            settlementOverlay.SetActive(false);
        }

        private void BuildReactionNotice()
        {
            var notice = Panel(layout, "Latest reaction", 227, 497, 826, 41, Rgb(0xD48E75), Rgb(0x252523));
            Block(notice, "Reaction accent", 0, 0, 4, 39, Alert);
            reactionSummary = Label(notice, "Summary", "", 14, 0, 626, 21, 17, Ink, TextAnchor.MiddleLeft, true);
            reactionEffect = Label(notice, "Effect", "", 14, 20, 626, 18, 13, Muted, TextAnchor.MiddleLeft);
            reactionSuspicion = Label(notice, "Suspicion change", "", 645, 0, 164, 39, 16, Alert, TextAnchor.MiddleRight, true);
            reactionNotice = notice.parent.gameObject;
            reactionNotice.SetActive(false);
        }

        private SeatDisplay BuildSeat(int index, float x, float y)
        {
            const float width = 316;
            const float height = 106;
            Block(layout, "Seat shadow", x + 3, y + 4, width, height, Rgb(0x0A1215));
            var reaction = Block(layout, "Reaction highlight for seat " + (index + 1),
                x - 3, y - 3, width + 6, height + 6, Alert).gameObject;
            reaction.SetActive(false);
            var edge = Block(layout, "Seat " + (index + 1).ToString("00"), x, y, width, height, Edge);
            var face = Block(edge.rectTransform, "Seat background", 1, 1, width - 2, height - 2, PanelFill);
            var root = face.rectTransform;
            Block(root, "Portrait background", 9, 9, 58, 84, Rgb(0x0E1B1E));
            var portrait = Block(root, "Portrait", 8, 7, 60, 89, Color.white);
            portrait.preserveAspect = true;
            Label(root, "Seat number", "SEAT " + (index + 1).ToString("00"), 79, 8, 71, 16, 12, Muted,
                TextAnchor.MiddleLeft, true);
            var status = Label(root, "Turn indicator", "", 151, 8, 78, 16, 12, Gold, TextAnchor.MiddleRight, true);
            var name = Label(root, "Player name", "", 78, 24, 151, 28, 22, Ink, TextAnchor.MiddleLeft, true);
            Block(root, "Player divider", 78, 57, 151, 1, Edge);
            Label(root, "Stack label", "STACK", 78, 62, 70, 13, 11, Muted, TextAnchor.MiddleLeft, true);
            Label(root, "Bet label", "BET", 152, 62, 77, 13, 11, Muted, TextAnchor.MiddleLeft, true);
            var stack = Label(root, "Stack", "", 78, 75, 70, 20, 17, Ink, TextAnchor.MiddleLeft);
            var betChips = BuildChips(root, 152, 79, 0.39f);
            var bet = Label(root, "Bet", "", 174, 75, 57, 20, 17, Gold, TextAnchor.MiddleLeft);
            bet.resizeTextMinSize = 8;
            Block(root, "Cards divider", 236, 10, 1, 84, Edge);
            Label(root, "Hole cards label", "HOLE CARDS", 241, 17, 69, 16, 11, Muted, TextAnchor.MiddleCenter, true);
            var holeCards = new[]
            {
                BuildCard(root, "Hole card 1", 242, 38, 32, 44, false),
                BuildCard(root, "Hole card 2", 277, 38, 32, 44, false)
            };
            return new SeatDisplay
            {
                Outline = edge, Face = face, Portrait = portrait, Name = name, Status = status,
                Stack = stack, Bet = bet, BetChips = betChips, HoleCards = holeCards,
                ReactionHighlight = reaction
            };
        }

        private CardDisplay BuildCard(RectTransform parent, string name, float x, float y, int width, int height, bool showSlot)
        {
            float scale = width / 74f;
            var card = Panel(parent, name, x, y, width, height, Rgb(0x799183), Paper);
            var face = card.GetComponent<Image>();
            var rank = Label(card, "Rank", "", 7 * scale, 5 * scale, 55 * scale, 32 * scale,
                Mathf.RoundToInt(29 * scale), DarkSuit, TextAnchor.MiddleLeft, true);
            var suit = Label(card, "Suit", "", 21 * scale, 32 * scale, 45 * scale, 52 * scale,
                Mathf.RoundToInt(44 * scale), DarkSuit, TextAnchor.MiddleCenter);
            var back = Block(card, "Card back", 0, 0, width - 2, height - 2, cardBack ? Color.white : Rgb(0x314E6A));
            back.sprite = cardBack;
            GameObject slotMark = null;
            if (showSlot)
                slotMark = Label(card, "Empty slot", "—", 0, 0, width - 2, height - 2, 23, Muted, TextAnchor.MiddleCenter).gameObject;
            return new CardDisplay
            {
                Root = card.parent.gameObject, Face = face, Back = back.gameObject,
                Rank = rank, Suit = suit, SlotMark = slotMark
            };
        }

        private static GameObject BuildChips(RectTransform parent, float x, float y, float scale)
        {
            var chips = Place(parent, "Chips", x, y, 48 * scale, 28 * scale);
            for (int i = 0; i < 3; i++)
            {
                Block(chips, "Red chip edge", 0, (14 - i * 5) * scale, 26 * scale, 6 * scale, Rgb(0x97574B));
                Block(chips, "Red chip face", 2 * scale, (13 - i * 5) * scale, 22 * scale, 2 * scale, Rgb(0xDC8C73));
            }

            for (int i = 0; i < 4; i++)
            {
                Block(chips, "Gold chip edge", 24 * scale, (20 - i * 5) * scale, 24 * scale, 6 * scale, Rgb(0xA77742));
                Block(chips, "Gold chip face", 26 * scale, (19 - i * 5) * scale, 20 * scale, 2 * scale, Gold);
            }
            return chips.gameObject;
        }

        private Button MakeButton(RectTransform parent, string name, float x, float y, float w, float h,
            Action click = null, bool clickSound = false)
        {
            var outline = Block(parent, name, x, y, w, h, Edge);
            var fill = Block(outline.rectTransform, "Fill", 1, 1, w - 2, h - 2, Color.white);
            fill.raycastTarget = true;
            var button = outline.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.normalColor = Rgb(0x23393D);
            colors.highlightedColor = Rgb(0x385B5A);
            colors.pressedColor = Rgb(0x806442);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = Rgb(0x142124);
            colors.fadeDuration = 0;
            button.colors = colors;
            Label(outline.rectTransform, "Label", name, 4, 0, w - 8, h, h > 36 ? 18 : 14, Ink, TextAnchor.MiddleCenter, true);
            if (click != null)
            {
                button.onClick.AddListener(() =>
                {
                    if (!button.isActiveAndEnabled || !button.IsInteractable()) return;
                    click();
                    if (clickSound) PlayButtonClick();
                });
            }
            return button;
        }

        private RectTransform Panel(RectTransform parent, string name, float x, float y, float w, float h,
            Color outline, Color fill)
        {
            var edge = Block(parent, name, x, y, w, h, outline).rectTransform;
            return Block(edge, "Fill", 1, 1, w - 2, h - 2, fill).rectTransform;
        }

        private static Image Block(RectTransform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Place(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(RectTransform parent, string name, string value, float x, float y, float w, float h,
            int size, Color color, TextAnchor alignment, bool bold = false)
        {
            var label = Place(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = UiFont;
            label.text = T(value);
            if (HasTranslation(value)) localizedLabels.Add((label, value));
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(10, size / 2);
            label.resizeTextMaxSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Place(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static Color32 Rgb(uint hex)
        {
            return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        }
    }
}
