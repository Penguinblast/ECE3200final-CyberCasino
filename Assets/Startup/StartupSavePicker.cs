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
        internal Button Button, Clear;
        internal Text ClearLabel;
        internal Text Title, Wealth, Level, Timestamp, Legend;
    }

    readonly RectTransform root;
    readonly SaveCard[] cards = new SaveCard[CasinoSession.SlotCount];
    readonly Text heading, backLabel, warningLabel;
    readonly Button back, cancel, erase;
    readonly RectTransform layout, confirmation;
    readonly Text confirmText, cancelText, eraseText;
    int pendingClear;

    internal bool Visible => root.gameObject.activeSelf;

    internal StartupSavePicker(RectTransform parent, Action<int> open, Action close)
    {
        root = Place(parent, "Save picker", 0, 0, 1, 1);
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(.015f, .014f, .024f, .87f);
        layout = Place(root, "Save picker layout", 0, 0, 1, 1);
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
            var row = panel;
            panel = Place(row, "Open save", 0, 0, .81f, 1);
            var clearRect = Place(row, "Clear save", .83f, 0, 1, 1);
            cards[i] = new SaveCard
            {
                Clear = CreateButton(clearRect, false, () => Confirm(slot)),
                ClearLabel = Label(Place(clearRect, "Clear caption", .03f, .04f, .83f, .96f), 20,
                    Gold, TextAnchor.MiddleCenter),
                Button = CreateButton(panel, false, () => open(slot)),
                Title = Label(Place(panel, "Slot name", .043f, .472f, .92f, .916f), 27,
                    Ivory, TextAnchor.MiddleLeft, FontStyle.Bold),
                Legend = Label(Place(panel, "Legend", .043f, .375f, .92f, .645f), 18,
                    Ivory, TextAnchor.MiddleLeft),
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
        confirmation = Place(root, "Confirm slot deletion", .22f, .32f, .78f, .68f);
        confirmation.gameObject.AddComponent<Image>().color = new Color(.07f, .09f, .13f, 1f);
        confirmText = Label(Place(confirmation, "Delete warning", .07f, .44f, .93f, .95f), 30, Ivory, TextAnchor.MiddleCenter);
        var keep = Place(confirmation, "Cancel", .07f, .11f, .47f, .37f);
        var remove = Place(confirmation, "Confirm", .53f, .11f, .93f, .37f);
        cancel = CreateButton(keep, false, CancelClear);
        erase = CreateButton(remove, true, Clear);
        cancelText = Label(Place(keep, "Caption", .05f, .02f, .84f, .98f), 22, Ivory, TextAnchor.MiddleCenter);
        eraseText = Label(Place(remove, "Caption", .05f, .02f, .84f, .98f), 22, Gold, TextAnchor.MiddleCenter);
        SetVerticalNavigation(new[] { cancel, erase });
        Hide();
    }

    void Confirm(int slot)
    {
        pendingClear = slot;
        bool zh = CasinoLanguage.Chinese;
        confirmText.text = zh ? $"清空存档 {slot:00}？财富、等级和行动进度都将删除。" :
            $"Clear slot {slot:00}? Its wealth, level and run progress will be deleted.";
        cancelText.text = zh ? "保留存档" : "Keep save";
        eraseText.text = zh ? "确认清空" : "Clear slot";
        layout.gameObject.SetActive(false);
        confirmation.gameObject.SetActive(true);
        cancel.Select();
    }

    internal bool CancelIfConfirming()
    {
        if (pendingClear == 0) return false;
        CancelClear();
        return true;
    }

    void CancelClear()
    {
        var previous = cards[pendingClear - 1].Clear;
        Show("");
        previous.Select();
    }

    void Clear()
    {
        if (pendingClear == 0) return;
        var card = cards[pendingClear - 1];
        bool ok = CasinoSession.TryClearSlot(pendingClear);
        Show(ok ? "" : (CasinoLanguage.Chinese ? "清空失败，请重试。" : "Could not clear the slot. Please retry."));
        (ok ? card.Button : card.Clear).Select();
    }

    internal Button Show(string warning)
    {
        bool zh = CasinoLanguage.Chinese;
        pendingClear = 0;
        layout.gameObject.SetActive(true);
        confirmation.gameObject.SetActive(false);
        heading.text = zh ? "选择存档" : "Select Save";
        backLabel.text = zh ? "返回主菜单" : "Main Menu";
        warningLabel.text = CasinoLanguage.T(warning);
        var navigation = new List<Button>(cards.Length + 1);
        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            var info = CasinoSession.InspectSlot(i + 1);
            card.Title.text = zh ? $"存档 {i + 1:00}" : $"Slot {i + 1:00}";
            bool completed = info.State == CasinoSession.SlotState.Completed;
            card.Button.interactable = !completed && info.State != CasinoSession.SlotState.Unreadable;
            card.Title.color = completed ? Gold : Ivory;
            card.Title.rectTransform.anchorMin = new Vector2(.043f, completed ? .635f : .472f);
            card.Legend.gameObject.SetActive(completed);
            if (completed)
            {
                card.Title.text = CasinoSession.EndingTitle;
                card.Legend.font = CasinoLanguage.NameFont;
                card.Legend.supportRichText = false;
                card.Legend.text = info.Legend;
            }
            foreach (var label in new[] { card.Wealth, card.Level, card.Timestamp })
            {
                var rect = label.rectTransform;
                rect.anchorMin = new Vector2(rect.anchorMin.x, completed ? .075f : .115f);
                rect.anchorMax = new Vector2(rect.anchorMax.x, completed ? .355f : .476f);
            }
            if (card.Button.interactable) navigation.Add(card.Button);
            card.ClearLabel.text = zh ? "清空" : "Clear";
            card.Clear.gameObject.SetActive(info.State != CasinoSession.SlotState.Empty);
            if (info.State != CasinoSession.SlotState.Empty) navigation.Add(card.Clear);

            if (info.State == CasinoSession.SlotState.Saved || completed)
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
