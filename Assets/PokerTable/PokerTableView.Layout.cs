using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;

namespace CyberCasino.Poker
{
    public sealed partial class PokerTableView
    {
        private static readonly Color Ink = PixelCasinoSkin.Paper;
        private static readonly Color Muted = PixelCasinoSkin.Muted;
        private static readonly Color Gold = PixelCasinoSkin.Gold;
        private static readonly Color Edge = PixelCasinoSkin.Rule;
        private static readonly Color PanelFill = PixelCasinoSkin.Slate;
        private static readonly Color ActingPanel = Rgb(0x27312C);
        private static readonly Color Alert = PixelCasinoSkin.Alert;
        private static readonly Color Paper = Rgb(0xFAEDD1);
        private static readonly Color EmptyCard = Rgb(0x244039);
        private static readonly Color DarkSuit = Rgb(0x152A2C);
        private static readonly Color RedSuit = Rgb(0xA7293A);
        [SerializeField] private Sprite tableFelt;
        [SerializeField] private Sprite cardBack;
        internal Sprite FeltSprite=>tableFelt;
        private Font dataFont => UiFont;
        private RectTransform layout;
        private Image feltImage;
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
            if(settingsBody!=null)settingsBody.text=SettingsText(settingsPage);
            if (exitToMenu)
            {
                lobbyButton.GetComponentInChildren<Text>(true).text = Chinese ? "\u4e3b\u83dc\u5355" : "Menu";
                settlementReturn.GetComponentInChildren<Text>(true).text = Chinese ? "\u8fd4\u56de\u4e3b\u83dc\u5355" : "Return to main menu";
            }
            if (reactionNotice.activeSelf) RenderLatestReaction();
        }

        public void SetLobbyAction(Action exit)
        {
            EnsureLayout();
            lobbyAction = exit;
            lobbyButton.gameObject.SetActive(exit != null);
            settlementReturn.gameObject.SetActive(false);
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

        internal void SetVipFelt(bool vip)
        {
            EnsureLayout();
            feltImage.sprite = PixelCasinoSkin.Art(vip ? "VipFelt" : "PokerFelt") ?? tableFelt;
            feltImage.enabled = feltImage.sprite != null;
            showTools = false;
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

        internal void SetCoveredByReward(bool covered)
        {
            if (layout == null) return;
            var canvas = layout.parent.GetComponent<Canvas>();
            if (canvas.enabled == !covered) return;
            canvas.enabled = !covered;
            layout.parent.GetComponent<GraphicRaycaster>().enabled = !covered;
        }
        internal (Button Deal, Button NextStreet) AddPreviewToolbar(
            Action nextActor, Action subtract, Action reset, Action add,
            Action reactionA, Action reactionB, Action deal, Action nextStreet, Action newHand)
        {
            EnsureLayout();
            var tools = Panel(layout, "Development preview", 58, 670, 1164, 36, Edge, PanelFill);
            linkStatus.gameObject.SetActive(false);
            Label(tools, "Label", "DEV PREVIEW", 12, 0, 96, 34, 13, Gold, TextAnchor.MiddleLeft, true);
            MakeButton(tools, "Next actor", 112, 3, 94, 28, nextActor, true);
            MakeButton(tools, "-5 s", 211, 3, 43, 28, subtract, true);
            MakeButton(tools, "Reset time", 259, 3, 84, 28, reset, true);
            MakeButton(tools, "+5 s", 348, 3, 43, 28, add, true);
            var dealButton = MakeButton(tools, "Deal next card", 399, 3, 124, 28, deal, true);
            var nextStreetButton = MakeButton(tools, "Next street", 529, 3, 96, 28, nextStreet, true);
            MakeButton(tools, "New hand", 631, 3, 91, 28, newHand, true);
            MakeButton(tools, "Test A (Seat 02)", 730, 3, 143, 28, reactionA);
            MakeButton(tools, "Test B (Seat 03)", 879, 3, 155, 28, reactionB);
            return (dealButton, nextStreetButton);
        }
        bool exitToMenu;
        internal void SetLobbyAction(Action exit, bool menu)
        {
            exitToMenu = menu;
            SetLobbyAction(exit);
            displayedChinese = null;
            RefreshLanguage();
        }
        private Button practiceWindowButton;
        internal void SetDealerWindowAction(string label,Action action){EnsureLayout();if(practiceWindowButton==null)practiceWindowButton=MakeButton(layout,"",58,620,220,32);practiceWindowButton.onClick.RemoveAllListeners();if(action!=null)practiceWindowButton.onClick.AddListener(()=>action());practiceWindowButton.GetComponentInChildren<Text>().text=T(label);practiceWindowButton.gameObject.SetActive(action!=null);}
        bool pauseInput;

        internal void SetPausedByMenu(bool paused)
        {
            pauseInput = paused;
            if (layout == null) return;
            var group = layout.parent.GetComponent<CanvasGroup>();
            group.interactable = !paused;
            group.blocksRaycasts = !paused;
            if (paused && UnityEngine.EventSystems.EventSystem.current)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        private void EnsureLayout()
        {
            if (layout != null) return;

            var canvas = new GameObject("Dealer View UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var canvasRect = (RectTransform)canvas.transform;
            var background = new GameObject("Room background", typeof(RectTransform), typeof(RawImage));
            var backdrop = (RectTransform)background.transform;
            backdrop.SetParent(canvasRect, false);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var roomImage = background.GetComponent<RawImage>();
            roomImage.raycastTarget = false;
            var roomTexture = PixelCasinoSkin.Texture(PixelCasinoSkin.TableRoom);
            if (roomTexture)
            {
                roomImage.texture = roomTexture;
                var aspect = background.AddComponent<AspectRatioFitter>();
                aspect.aspectRatio = (float)roomTexture.width / roomTexture.height;
                aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            else
            {
                roomImage.color = PixelCasinoSkin.Ink;
            }

            layout = Place(canvasRect, "Fixed dealer composition", 0, 0, 1280, 720);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
            layout.anchoredPosition = Vector2.zero;

            Block(layout, "Top rail", 0, 0, 1280, 76, new Color32(21, 21, 27, 176));
            Block(layout, "Title rule", 58, 76, 1164, 1, Edge);
            Block(layout, "Title accent", 58, 27, 4, 35, Gold);
            titleText = Label(layout, "Table title", "", 0, 0, 1, 1, 10, Ink, TextAnchor.MiddleLeft);
            titleText.gameObject.SetActive(false);
            rulesButton = MakeButton(layout, "Rules F1", 365, 26, 116, 34, () => RulesRequested?.Invoke(), true);
            handButton = MakeButton(layout, "Hand action", 838, 26, 201, 34, () => handAction?.Invoke(), true);
            handButtonLabel = handButton.GetComponentInChildren<Text>();
            handButton.gameObject.SetActive(false);
            lobbyButton = MakeButton(layout, "Return to lobby", 1053, 26, 169, 34, () => lobbyAction?.Invoke(), true);
            lobbyButton.gameObject.SetActive(false);
            languageButton = MakeButton(layout, "Language", 692, 26, 124, 34, () =>
            {
                Toggle();
                RefreshLanguage();
                LanguageChanged?.Invoke();
            });
            languageLabel = languageButton.GetComponentInChildren<Text>();
            languageLabel.text = SwitchLabel;

            var feltBounds = CasinoTableLayout.Felt;
            feltImage = Block(layout, "Perspective table", feltBounds.x, feltBounds.y, feltBounds.width, feltBounds.height, Color.white);
            feltImage.sprite = PixelCasinoSkin.Art("PokerFelt") ?? tableFelt;
            feltImage.enabled = feltImage.sprite != null;

            for (int i = 0; i < seats.Length; i++)
                seats[i] = BuildSeat(i);

            streetText = Label(layout, "Street", "", 65, 397, 112, 25, 16, Ink, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < cards.Length; i++)
                cards[i] = BuildCard(layout, "Community card " + (i + 1), 390 + i * 90, 330, 74, 94, true);

            var pot = Place(layout, "Pot display", 970,390,200,90);
            potChips = BuildChips(pot, 16, 24, 1);

            potText = Label(pot, "Pot amount", "", 75, 23, 130, 33, 29, Gold, TextAnchor.MiddleLeft, true);
            BuildReactionNotice();

            var dealer = Place(layout, "Inspection actions", 58, 550, 1164, 90);
            inspectionControls=dealer.gameObject;

            actorText = Label(layout, "Current stage", "", 58, 20, 360, 42, 25, Ink, TextAnchor.MiddleLeft, true);

            timerHeading = Label(layout, "Timer label", "", 440, 20, 140, 42, 16, Muted, TextAnchor.MiddleLeft, true);
            secondsText = Label(layout, "Remaining seconds", "", 72, 20, 118, 42, 29, Ink, TextAnchor.MiddleLeft, true);
            secondsText.resizeTextMinSize = 12;

            stageHintText = Label(dealer, "Stage hint", "", 389, 17, 137, 72, 14, Ink, TextAnchor.MiddleLeft, true);

            stageHintText.gameObject.SetActive(false);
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
                        SkillRequested?.Invoke(skill.Id);ContextualSkillRequested?.Invoke(skill.Request);
                    }
                });
                skills[i] = skill;
            }

            linkStatus = Label(layout, "Link status", "", 63, 663, 1154, 36, 16, Muted, TextAnchor.MiddleLeft);
            linkStatus.gameObject.SetActive(false);
            streetText.gameObject.SetActive(false);
            BuildSettlement();
            BuildSettings();
        }

        private void BuildSettlement()
        {
            var dialog = Panel(layout,"Table result",58,543,1164,160,Gold,PanelFill);
            Label(dialog,"Heading","HAND RESULT — stay at table or start next hand",15,5,800,24,20,Gold,TextAnchor.MiddleLeft,true);
            settlementText=Label(dialog,"Result","",15,32,795,117,16,Ink,TextAnchor.UpperLeft,textFont:dataFont);
            settlementNext=MakeButton(dialog,"Next hand",846,52,293,38,()=>nextAction?.Invoke(),true);
            settlementReturn=MakeButton(dialog,"Return to lobby",846,104,293,35,()=>lobbyAction?.Invoke(),true);
            settlementNext.gameObject.SetActive(nextAction!=null);settlementReturn.gameObject.SetActive(false);
            settlementOverlay=dialog.parent.gameObject;settlementOverlay.SetActive(false);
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

        const float MoneyX = CasinoTableLayout.MoneyX, MoneyY = CasinoTableLayout.MoneyY;

        private SeatDisplay BuildSeat(int index)
        {
            var seat = CasinoTableLayout.SeatOrigin(index);
            var root = Place(layout, "Standing guest " + index, seat.x, seat.y, 240, 168);
            var portraitBounds = CasinoTableLayout.Portrait;
            var portrait = Block(root, "Standing character", portraitBounds.x, portraitBounds.y, portraitBounds.width, portraitBounds.height, Color.white);
            portrait.preserveAspect = true;
            var turn = Block(root, "Turn marker", 83, 141, 68, 3, Gold);
            var reaction = Block(root, "Reaction marker", 83, 138, 68, 3, Alert).gameObject;
            reaction.SetActive(false);
            var alertBounds = CasinoTableLayout.Alertness;
            var alertTrack = Block(root, "Alertness track", alertBounds.x, alertBounds.y, alertBounds.width, alertBounds.height, Edge);
            var alertFill = Block(alertTrack.rectTransform, "Alertness fill", 1, 1, alertBounds.width - 2, alertBounds.height - 2, Alert);
            // Bottom-anchored height is animated in Update; no sprite or filled-image dependency.
            alertFill.rectTransform.anchorMin = alertFill.rectTransform.anchorMax = new Vector2(0,0);
            alertFill.rectTransform.pivot = new Vector2(0,0);
            alertFill.rectTransform.anchoredPosition = new Vector2(1,1);
            var position=Label(root,"Dealer and blinds","",185,90,45,20,14,Gold,TextAnchor.MiddleCenter,true);
            var outcome=Label(root,"Outcome","",55,-25,145,24,17,Gold,TextAnchor.MiddleCenter,true);
            var emotion=Label(root,"Emotion","",0,7,65,35,15,Ink,TextAnchor.MiddleCenter,true);
            var action=Label(root,"Bet action","",0,108,240,22,16,Gold,TextAnchor.MiddleCenter,true);
            var partner = Label(root, "Partner badge", "ALLY", 0, 56, 65, 22, 15, Gold, TextAnchor.MiddleCenter, true);
            var escort = Label(root, "Escort badge", "ESCORT", 0, 81, 65, 22, 14, Alert, TextAnchor.MiddleCenter, true);
            var info = Panel(root, "Guest hover details", -5, -65, 250, 61, Edge, PanelFill);
            var name = Label(info, "Name", "", 7, 3, 234, 23, 20, Ink, TextAnchor.MiddleLeft, true, dataFont);
            var traits = Label(info, "Traits", "", 7, 27, 234, 30, 13, Muted, TextAnchor.MiddleLeft, textFont: dataFont);
            var holeCards = new[] {
                BuildCard(root, "Upright hole card 1", 75, 62, 38, 54, true),
                BuildCard(root, "Upright hole card 2", 117, 62, 38, 54, true)
            };
            var money = Place(root, "Personal chip stacks", MoneyX, MoneyY, 87, 53);
            var chips = new GameObject[CasinoChipStack.Capacity];
            for (int i=0;i<chips.Length;i++) {
                Rect slot = CasinoChipStack.ChipRect(i);
                var chip = Block(money, "Chip " + i, slot.x, slot.y, slot.width, slot.height, Color.white);
                chip.sprite = CasinoChipStack.SpriteAt(i);
                chips[i] = chip.gameObject;
            }
            var moneyInfo = Panel(root, "Chip hover amount", 122, 104, 123, 38, Edge, PanelFill);
            var stack = Label(moneyInfo, "Asset amount", "", 3, 0, 115, 19, 16, Ink, TextAnchor.MiddleCenter, true);
            var delta = Label(moneyInfo, "Asset delta", "", 3, 19, 115, 17, 12, Muted, TextAnchor.MiddleCenter);
            var bet = Label(root, "Current wager", "", 164, 216, 88, 18, 13, Gold, TextAnchor.MiddleCenter);
            info.parent.gameObject.SetActive(false); moneyInfo.parent.gameObject.SetActive(false);
            return new SeatDisplay {
                Root=root, Portrait=portrait, Position=position, Outcome=outcome, Emotion=emotion, Action=action, Name=name, Traits=traits, Stack=stack, Delta=delta, Bet=bet,
                HoleCards=holeCards, ReactionHighlight=reaction, Turn=turn.gameObject,
                Info=info.parent.gameObject, MoneyInfo=moneyInfo.parent.gameObject,
                MoneyRect=money, ChipPieces=chips, AlertFill=alertFill.rectTransform,
                Partner=partner.gameObject, Escort=escort.gameObject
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
            var back = Block(card, "Card back", 0, 0, width - 2, height - 2, Color.white);
            back.sprite = PixelCasinoSkin.Card(null, 0) ?? cardBack;
            GameObject slotMark = null;
            if (showSlot)
                slotMark = Label(card, "Empty slot", "—", 0, 0, width - 2, height - 2, 23, Muted, TextAnchor.MiddleCenter).gameObject;
            return new CardDisplay
            {
                Root = card.parent.gameObject, Face = face, Back = back.gameObject, BackGraphic = back,
                Rank = rank, Suit = suit, SlotMark = slotMark
            };
        }

        private static GameObject BuildChips(RectTransform parent, float x, float y, float scale)
        {
            var chips = Place(parent, "Chips", x, y, 48 * scale, 28 * scale);
            CasinoChipStack.Render(chips.gameObject, 5);
            return chips.gameObject;
        }

        private Button MakeButton(RectTransform parent, string name, float x, float y, float w, float h,
            Action click = null, bool clickSound = false)
        {
            var outline = Block(parent, name, x, y, w, h, Edge);
            var fill = Block(outline.rectTransform, "Fill", 1, 1, w - 2, h - 2, Color.white);
            fill.raycastTarget = true;
            PixelCasinoSkin.Skin(fill);
            var button = outline.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.normalColor = Rgb(0x41333A);
            colors.highlightedColor = Rgb(0x634640);
            colors.pressedColor = Rgb(0x806442);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = Rgb(0x302630);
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
            int size, Color color, TextAnchor alignment, bool bold = false, Font textFont = null)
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
