using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static CasinoStartupMenu;

internal sealed class StartupSavePicker
{
    sealed class SaveCard
    {
        internal Button Button;
        internal Text Title, Wealth, Level, Timestamp;
    }

    readonly RectTransform root;
    readonly SaveCard[] cards = new SaveCard[CasinoSession.SlotCount];
    readonly Text heading, backLabel, warningLabel;
    readonly Button back;

    internal bool Visible => root.gameObject.activeSelf;

    internal StartupSavePicker(RectTransform parent, Action<int> open, Action close)
    {
        root = Place(parent, "Save picker", 0, 0, 1, 1);
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(.015f, .014f, .024f, .87f);
        var layout = Place(root, "Save picker layout", 0, 0, 1, 1);
        var fit = layout.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;

        heading = Label(Place(layout, "Select save title", .19f, .797f, .81f, .913f), 49,
            Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        for (int i = 0; i < cards.Length; i++)
        {
            int slot = i + 1;
            float top = .765f - i * .177f;
            var panel = Place(layout, $"Save slot {slot}", .19f, top - .147f, .81f, top);
            cards[i] = new SaveCard
            {
                Button = CreateButton(panel, false, () => open(slot)),
                Title = Label(Place(panel, "Slot name", .043f, .472f, .92f, .916f), 27,
                    Ivory, TextAnchor.MiddleLeft, FontStyle.Bold),
                Wealth = Label(Place(panel, "Player wealth", .043f, .115f, .31f, .476f), 19,
                    Gold, TextAnchor.MiddleLeft),
                Level = Label(Place(panel, "Player level", .318f, .115f, .50f, .476f), 19,
                    Teal, TextAnchor.MiddleLeft),
                Timestamp = Label(Place(panel, "Last saved", .51f, .115f, .935f, .476f), 18,
                    Teal, TextAnchor.MiddleLeft),
            };
        }

        var backRect = Place(layout, "Back to main menu", .19f, .095f, .35f, .172f);
        back = CreateButton(backRect, false, close);
        backLabel = Label(Place(backRect, "Back caption", .088f, .04f, .81f, .96f), 21,
            Ivory, TextAnchor.MiddleLeft);
        warningLabel = Label(Place(layout, "Save warning", .369f, .095f, .81f, .172f), 18,
            Gold, TextAnchor.MiddleLeft);
        Hide();
    }

    internal Button Show(string warning)
    {
        bool zh = CasinoLanguage.Chinese;
        heading.text = zh ? "选择存档" : "Select Save";
        backLabel.text = zh ? "返回主菜单" : "Main Menu";
        warningLabel.text = CasinoLanguage.T(warning);
        var navigation = new List<Button>(cards.Length + 1);
        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            var info = CasinoSession.InspectSlot(i + 1);
            card.Title.text = zh ? $"存档 {i + 1:00}" : $"Slot {i + 1:00}";
            card.Button.interactable = info.State != CasinoSession.SlotState.Unreadable;
            if (card.Button.interactable) navigation.Add(card.Button);

            if (info.State == CasinoSession.SlotState.Saved)
            {
                var time = info.SavedAt?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";
                card.Wealth.text = zh ? $"财富  {info.Credits} 筹码" : $"Wealth  {info.Credits} cr";
                card.Level.text = zh ? $"等级  {info.Level}" : $"Level  {info.Level}";
                card.Timestamp.text = zh ? $"上次存档  {time}" : $"Last saved  {time}";
            }
            else
            {
                card.Wealth.text = info.State == CasinoSession.SlotState.Empty
                    ? (zh ? "新存档" : "New Save")
                    : (zh ? "存档无法读取" : "Save unavailable");
                card.Level.text = card.Timestamp.text = "";
            }
        }
        navigation.Add(back);
        SetVerticalNavigation(navigation);
        root.gameObject.SetActive(true);
        return navigation[0];
    }

    internal void Hide() => root.gameObject.SetActive(false);
}
