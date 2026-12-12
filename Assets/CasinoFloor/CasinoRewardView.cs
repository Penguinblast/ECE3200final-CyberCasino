using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static CasinoLanguage;

internal sealed class CasinoRewardView
{
    static readonly Color Ink = PixelCasinoSkin.Ink;
    static readonly Color Slate = PixelCasinoSkin.Slate;
    static readonly Color Paper = PixelCasinoSkin.Paper;
    static readonly Color Mist = PixelCasinoSkin.Muted;
    static readonly Color Jade = PixelCasinoSkin.Mint;
    static readonly Color Gold = PixelCasinoSkin.Gold;

    sealed class Card
    {
        internal RectTransform Root;
        internal Image Accent, Icon;
        internal Text Track, Title, Scope, Change;
        internal Button Pick;
        internal UpgradeId Id;
    }

    readonly Canvas canvas;
    readonly GameObject options, destinations;
    readonly Text status, heading, subtitle, languageCaption, rerollUsed, timerNotice, pickedTitle, pickedEffect;
    readonly Image pickedAccent;
    readonly Button rerollButton, continueButton, withdrawButton;
    readonly Card[] cards = new Card[3];

    GameObject input;
    CasinoRun previousRun;
    UpgradeId[] previousChoices;
    UpgradeId? previousClaim;
    bool previousChinese;

    internal CasinoRewardView(Transform parent, Action<UpgradeId> claim, Action reroll, Action nextTable,
        Action sameTable, Action withdraw)
    {
        var host = new GameObject("Casino upgrade UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        host.transform.SetParent(parent, false);
        canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70;
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var veil = Fill((RectTransform)host.transform, "Reward backdrop", 0, 0, 0, 0, new Color32(15, 12, 18, 235));
        veil.rectTransform.anchorMin = Vector2.zero;
        veil.rectTransform.anchorMax = Vector2.one;
        veil.rectTransform.offsetMin = Vector2.zero;
        veil.rectTransform.offsetMax = Vector2.zero;
        veil.raycastTarget = true;
        var panel = Fill((RectTransform)host.transform, "Reward panel", 0, 0, 1000, 570, Ink).rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        Fill(panel, "Panel accent", 0, 0, 1000, 4, Gold);

        status = Label(panel, "Table and run", 30, 19, 790, 25, 16, Jade);
        heading = Label(panel, "Reward heading", 30, 53, 780, 51, 34, Paper);
        subtitle = Label(panel, "Round receipt", 32, 101, 936, 98, 17, Mist);
        MakeButton(panel, "Reward language", 840, 24, 130, 36, Slate, Paper, Toggle, out languageCaption);

        var choiceLayout = Place(panel, "Award choices", 0, 60, 1000, 500);
        options = choiceLayout.gameObject;
        for (int i = 0; i < cards.Length; i++)
        {
            var root = Fill(choiceLayout, "Upgrade card " + i, 30 + 320 * i, 149, 300, 252, Slate).rectTransform;
            var item = new Card
            {
                Root = root,
                Accent = Fill(root, "Category accent", 0, 0, 300, 3, Jade),
                Icon = Fill(root, "Track icon", 16, 12, 22, 22, Color.white),
                Track = Label(root, "Enhancement category", 46, 13, 238, 25, 15, Jade),
                Title = Label(root, "Enhancement name", 15, 45, 270, 38, 24, Paper),
                Scope = Label(root, "Supported tables", 16, 90, 270, 24, 14, Mist),
                Change = Label(root, "Numerical change", 16, 119, 268, 69, 17, Paper),
            };
            item.Pick = MakeButton(root, "Upgrade choice " + i, 15, 196, 270, 40, Jade, Ink,
                () => claim(item.Id), out _);
            cards[i] = item;
        }

        rerollButton = MakeButton(choiceLayout, "Reroll upgrades", 30, 425, 208, 42, Slate, Paper, reroll, out _);
        rerollUsed = Label(choiceLayout, "Reroll status", 31, 425, 242, 42, 16, Mist);
        timerNotice = Label(panel, "Paused timer", 405, 515, 565, 28, 15, Mist, TextAnchor.MiddleRight);
        var nextLayout = Place(panel, "Choose where to play", 0, 60, 1000, 500);
        destinations = nextLayout.gameObject;
        var summary = Fill(nextLayout, "Selected upgrade", 30, 147, 940, 159, Slate).rectTransform;
        pickedAccent = Fill(summary, "Selected upgrade accent", 0, 0, 4, 159, Jade);
        pickedTitle = Label(summary, "Selected upgrade title", 22, 16, 893, 58, 30, Jade);
        pickedEffect = Label(summary, "Selected upgrade effect", 23, 77, 891, 50, 21, Paper);
        MakeButton(nextLayout, "Choose next table", 30, 376, 346, 58, Jade, Ink, nextTable, out _);
        continueButton = MakeButton(nextLayout, "Play this table again", 393, 376, 277, 58, Slate, Paper, sameTable, out _);
        withdrawButton = MakeButton(nextLayout, "Extract and end run", 686, 376, 282, 58, Gold, Ink, withdraw, out _);
        host.SetActive(false);
    }

    internal void Update(bool visible, CasinoSession session, UpgradeId? claimed, bool canContinue)
    {
        if (canvas.gameObject.activeSelf != visible) canvas.gameObject.SetActive(visible);
        if (!visible)
        {
            if (input != null && input.activeSelf) input.SetActive(false);
            previousRun = null;
            return;
        }

        EnsureInput();
        var run = session.Run;
        bool chinese = Chinese;
        if (ReferenceEquals(run, previousRun) && ReferenceEquals(run.choices, previousChoices) &&
            previousClaim == claimed && previousChinese == chinese) return;
        previousRun = run;
        previousChoices = run.choices;
        previousClaim = claimed;
        previousChinese = chinese;

        string table = session.TableName(run.rewardTable);
        status.text = string.IsNullOrEmpty(table) ? CasinoConsole.RunStatus(run) :
            T(table) + "  /  " + CasinoConsole.RunStatus(run);
        languageCaption.text = SwitchLabel;
        timerNotice.text = T("Contract timer paused");
        options.SetActive(!claimed.HasValue);
        destinations.SetActive(claimed.HasValue);
        if (claimed.HasValue) RenderClaim(run, claimed.Value, canContinue);
        else RenderChoices(run);
        subtitle.text = session.RoundReceipt;
    }

    void EnsureInput()
    {
        if (EventSystem.current != null) return;
        if (input == null)
        {
            input = new GameObject("Upgrade input", typeof(EventSystem), typeof(StandaloneInputModule));
            input.transform.SetParent(canvas.transform, false);
        }
        else input.SetActive(true);
    }

    void RenderChoices(CasinoRun run)
    {
        heading.text = T("Choose your next upgrade");
        rerollButton.gameObject.SetActive(run.CanReroll);
        Caption(rerollButton).text = T("Free reroll");
        rerollUsed.text = run.rerollUsed ? T("Free reroll used") : "";

        int count = run.choices.Length;
        float first = (1000 - (count * 300 + (count - 1) * 20)) * .5f;
        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            card.Root.gameObject.SetActive(i < count);
            if (i >= count) continue;
            card.Root.anchoredPosition = new Vector2(first + i * 320, -149);
            card.Id = run.choices[i];
            bool cash = card.Id == UpgradeId.Cash;
            var upgrade = cash ? null : CasinoRun.Upgrades[(int)card.Id];
            int rank = cash ? 0 : run.Rank(card.Id);
            Color accent = cash ? Gold : TrackColor(upgrade.Track);
            card.Accent.color = card.Track.color = card.Pick.image.color = accent;
            card.Icon.sprite = PixelCasinoSkin.Icon(cash ? 5 : upgrade.Track == UpgradeTrack.Speed ? 3 :
                upgrade.Track == UpgradeTrack.Stability ? 4 : 5);
            card.Track.text = T(cash ? "One-time reward" : TrackLabel(upgrade.Track));
            card.Title.text = cash ? T("Spare credits") : F("{0}  {1}", T(upgrade.Title), RomanRank(rank + 1));
            card.Scope.text = Scope(card.Id);
            card.Change.text = cash ? F("Gain {0} cr now", CasinoRun.CashAward) :
                F("{0} → {1}", Effect(upgrade, rank), Effect(upgrade, rank + 1));
            Caption(card.Pick).text = T(cash ? "Collect" : "Choose");
        }
    }

    void RenderClaim(CasinoRun run, UpgradeId id, bool canContinue)
    {
        heading.text = T("Upgrade chosen");
        bool cash = id == UpgradeId.Cash;
        var upgrade = cash ? null : CasinoRun.Upgrades[(int)id];
        int rank = cash ? 0 : run.Rank(id);
        Color accent = cash ? Gold : TrackColor(upgrade.Track);
        pickedAccent.color = pickedTitle.color = accent;
        pickedTitle.text = cash ? T("Spare credits") : F("{0}  {1}", T(upgrade.Title), RomanRank(rank));
        pickedEffect.text = cash ? F("Collected {0} cr", CasinoRun.CashAward) : Effect(upgrade, rank);
        continueButton.gameObject.SetActive(canContinue);
        withdrawButton.gameObject.SetActive(run.CanWithdraw);
        foreach (var button in destinations.GetComponentsInChildren<Button>(true))
            Caption(button).text = T(button.name);
    }

    static RectTransform Place(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var child = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    static Image Fill(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Place(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Text Label(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Place(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = UiFont;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    static Button MakeButton(RectTransform parent, string name, float x, float y, float w, float h,
        Color color, Color ink, Action click, out Text caption)
    {
        var image = Fill(parent, name, x, y, w, h, color);
        image.raycastTarget = true;
        PixelCasinoSkin.Skin(image);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        caption = Label(image.rectTransform, "Caption", 6, 0, w - 12, h, 18, ink, TextAnchor.MiddleCenter);
        caption.text = T(name);
        return button;
    }

    static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
    static string Scope(UpgradeId id)
    {
        switch (id)
        {
            case UpgradeId.FastInjection: return T("Poker / VIP") + " / " + T("Blackjack");
            case UpgradeId.CooldownCircuit: return T("Poker / VIP");
            case UpgradeId.EmergencyPurge: return Chinese ? "扑克、VIP、二十一点、赛鸭、弹珠、霓虹穿梭"
                : "Poker, VIP, Blackjack, Ducks, Pinball, Neon Shuttle";
            case UpgradeId.NoiseProtocol: return Chinese ? "有暴露风险的主动干预" : "Interventions with skill exposure";
            case UpgradeId.MirrorTip: return T("Wishing mirror");
            case UpgradeId.PerformanceBonus: return T("Manager's office");
            default: return T("All tables");
        }
    }

    internal static string Effect(CasinoUpgrade upgrade, int rank) => upgrade.Id == UpgradeId.ProfitShare
        ? F(upgrade.Format, upgrade.Value(rank), CasinoRun.ProfitCap(rank)) : F(upgrade.Format, upgrade.Value(rank));
    static string RomanRank(int rank) => rank == 1 ? "I" : rank == 2 ? "II" : "III";
    static string TrackLabel(UpgradeTrack track) => track == UpgradeTrack.Speed ? "Speed" :
        track == UpgradeTrack.Stability ? "Stability" : "Income";
    static Color TrackColor(UpgradeTrack track) => track == UpgradeTrack.Speed ? Jade :
        track == UpgradeTrack.Stability ? Mist : Gold;
}
