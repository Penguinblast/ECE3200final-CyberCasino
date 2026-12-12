using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static CasinoStartupMenu;

internal sealed class StartupLuckScreen
{
    const float TossSeconds = 1.05f;
    const float FeedbackSeconds = 2f;

    readonly CasinoStartupMenu owner;
    readonly RectTransform page;
    readonly Image coin;
    readonly Sprite heads;
    readonly Sprite tails;
    readonly Text prompt;
    readonly Button tossButton;
    readonly Action enterMenu;

    internal Button SkipButton { get; }

    internal StartupLuckScreen(CasinoStartupMenu owner, RectTransform root, Texture2D exterior, Action enterMenu)
    {
        this.owner = owner;
        this.enterMenu = enterMenu;
        page = Place(root, "Startup luck screen", 0f, 0f, 1f, 1f);
        var background = Place(page, "Dim casino exterior", 0f, 0f, 1f, 1f).gameObject.AddComponent<RawImage>();
        background.texture = exterior;
        background.color = new Color32(46, 39, 59, 255);
        background.raycastTarget = false;
        if (exterior)
        {
            var fit = background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)exterior.width / exterior.height;
        }

        var shade = Place(page, "Dark overlay", 0f, 0f, 1f, 1f).gameObject.AddComponent<Image>();
        shade.color = new Color32(12, 10, 18, 164);

        var layout = Place(page, "Luck screen content", 0f, 0f, 1f, 1f);
        var layoutFit = layout.gameObject.AddComponent<AspectRatioFitter>();
        layoutFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        layoutFit.aspectRatio = .9f;

        heads = Resources.Load<Sprite>("PixelCasino/LuckCoinHeads");
        tails = Resources.Load<Sprite>("PixelCasino/LuckCoinTails");
        coin = Place(layout, "Luck coin", .333f, .473f, .667f, .773f).gameObject.AddComponent<Image>();
        coin.sprite = heads;
        coin.preserveAspect = true;
        coin.raycastTarget = false;

        prompt = Label(Place(layout, "Luck prompt", .04f, .275f, .96f, .405f), 48,
            Ivory, TextAnchor.MiddleCenter, FontStyle.Bold);
        prompt.text = "手气好吗？";

        tossButton = AddChoice(layout, "Toss coin", "爆好", .19f, .475f, true, Toss);
        SkipButton = AddChoice(layout, "Skip coin toss", "不好", .525f, .81f, false, Skip);
        tossButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = SkipButton };
        SkipButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = tossButton };
    }

    internal void Close()
    {
        page.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(page.gameObject);
    }

    void Skip()
    {
        if (LockChoices())
            owner.StartCoroutine(ShowFeedback("手气不好还敢开局，胆子倒是挺好。", enterGame: true));
    }

    void Toss()
    {
        if (!LockChoices()) return;
        owner.StartCoroutine(AnimateToss(UnityEngine.Random.Range(0, 2) == 0));
    }

    bool LockChoices()
    {
        if (!tossButton.interactable) return false;
        tossButton.interactable = SkipButton.interactable = false;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        return true;
    }

    IEnumerator AnimateToss(bool landedHeads)
    {
        var rect = coin.rectTransform;
        float start = Time.unscaledTime;
        float turnAngle = (landedHeads ? 6 : 7) * Mathf.PI;
        float progress;
        while ((progress = (Time.unscaledTime - start) / TossSeconds) < 1f)
        {
            float remaining = 1f - progress;
            float face = Mathf.Cos(turnAngle * (1f - remaining * remaining));
            rect.anchoredPosition = Vector2.up * (rect.rect.height * .42f * 4f * progress * remaining);
            rect.localScale = new Vector3(Mathf.Max(.045f, Mathf.Abs(face)), 1f, 1f);
            coin.sprite = face >= 0f ? heads : tails;
            yield return null;
        }

        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;
        coin.sprite = landedHeads ? heads : tails;

        yield return ShowFeedback(
            landedHeads ? "真幸运，你可以玩游戏了" : "真倒霉:( 现在要关闭游戏了",
            enterGame: landedHeads);
    }

    IEnumerator ShowFeedback(string message, bool enterGame)
    {
        tossButton.gameObject.SetActive(false);
        SkipButton.gameObject.SetActive(false);
        prompt.text = message;
        prompt.fontSize = prompt.resizeTextMaxSize = 35;
        yield return new WaitForSecondsRealtime(FeedbackSeconds);

        if (enterGame)
        {
            enterMenu();
            yield break;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }

    static Button AddChoice(RectTransform parent, string id, string caption, float left, float right,
        bool primary, Action action)
    {
        var rect = Place(parent, id, left, .147f, right, .238f);
        var button = CreateButton(rect, primary, action);
        var label = Label(Place(rect, "Caption", .06f, .06f, .82f, .94f), 29,
            primary ? Gold : Ivory, TextAnchor.MiddleCenter, FontStyle.Bold);
        label.text = caption;
        return button;
    }
}
