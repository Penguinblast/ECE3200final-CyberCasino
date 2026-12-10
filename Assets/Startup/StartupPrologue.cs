using System;
using UnityEngine;
using UnityEngine.UI;
using static CasinoStartupMenu;

internal sealed class StartupPrologue
{
    const float RevealDuration = .36f;
    const float AdvanceDelay = 6f;
    const float BoardWidth = 1920;
    const float BoardHeight = 1080;
    // Pixel bounds of the four panels in the approved bilingual artwork.
    static readonly Rect[] bounds =
    {
        PanelBounds(64, 40, 881, 487), PanelBounds(975, 40, 881, 487),
        PanelBounds(64, 553, 881, 487), PanelBounds(975, 553, 881, 487),
    };

    readonly RectTransform root;
    readonly RawImage[] panels = new RawImage[bounds.Length];
    readonly StartupPrologueNoise[] noise = new StartupPrologueNoise[bounds.Length];
    readonly float[] revealedAt = new float[bounds.Length];
    readonly Text hint;
    readonly Action complete;
    int shown;
    bool chinese;

    internal bool Visible => root.gameObject.activeSelf;
    internal Button AdvanceButton { get; }

    internal StartupPrologue(RectTransform parent, Action complete)
    {
        this.complete = complete;
        root = Place(parent, "Casino prologue", 0, 0, 1, 1);
        var black = root.gameObject.AddComponent<Image>();
        black.color = Color.black;
        AdvanceButton = root.gameObject.AddComponent<Button>();
        AdvanceButton.targetGraphic = black;
        AdvanceButton.transition = Selectable.Transition.None;
        AdvanceButton.navigation = new Navigation { mode = Navigation.Mode.None };
        AdvanceButton.onClick.AddListener(() => Advance(Time.unscaledTime));

        var board = Place(root, "Four-panel comic", 0, 0, 1, 1);
        var fit = board.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = BoardWidth / BoardHeight;
        for (int i = 0; i < panels.Length; i++)
        {
            var frame = Place(board, $"Prologue panel {i + 1}", 0, 0, 1, 1);
            panels[i] = frame.gameObject.AddComponent<RawImage>();
            panels[i].raycastTarget = false;
            noise[i] = Place(frame, "Signal noise", 0, 0, 1, 1).gameObject.AddComponent<StartupPrologueNoise>();
            noise[i].raycastTarget = false;
        }
        hint = Label(Place(board, "Prologue controls", .25f, .002f, .75f, .034f), 14,
            Teal, TextAnchor.MiddleCenter);
        Hide();
    }

    internal bool Show(bool zh, float now)
    {
        var texture = Resources.Load<Texture2D>(zh ? "CasinoPrologue/Chinese" : "CasinoPrologue/English");
        if (!texture) return false;
        chinese = zh;
        shown = 0;
        foreach (var panel in panels)
        {
            panel.texture = texture;
            panel.gameObject.SetActive(false);
        }
        root.gameObject.SetActive(true);
        Advance(now);
        return true;
    }

    internal void Hide() => root.gameObject.SetActive(false);

    internal void DelayPlayback(float seconds)
    {
        for (int i = 0; i < shown; i++) revealedAt[i] += seconds;
    }

    internal void Tick(float now)
    {
        for (int i = 0; i < shown; i++)
        {
            if (noise[i].enabled) DrawReveal(i, now);
        }
        if (shown < panels.Length && now - revealedAt[shown - 1] >= AdvanceDelay) Advance(now);
    }

    void Advance(float now)
    {
        if (!Visible) return;
        if (shown == panels.Length)
        {
            if (now - revealedAt[shown - 1] >= RevealDuration) complete();
            return;
        }

        int index = shown++;
        revealedAt[index] = now;
        panels[index].gameObject.SetActive(true);
        DrawReveal(index, now);
        hint.text = shown < panels.Length
            ? (chinese ? "点击继续" : "Click to continue")
            : (chinese ? "点击进入赌场" : "Click to enter the casino");
    }

    void DrawReveal(int index, float now)
    {
        float progress = Mathf.Clamp01((now - revealedAt[index]) / RevealDuration);
        float stepped = Mathf.Floor(progress * 10f) * .1f;
        var frame = bounds[index];
        float coverage = Mathf.Lerp(.065f, 1f, Mathf.SmoothStep(0f, 1f, stepped));
        frame.yMin = frame.yMax - frame.height * coverage;
        var panel = panels[index];
        panel.rectTransform.anchorMin = frame.min;
        panel.rectTransform.anchorMax = frame.max;
        panel.uvRect = frame;
        panel.color = new Color(1f, 1f, 1f, Mathf.Lerp(.19f, 1f, Mathf.Clamp01(progress * 2f)));
        noise[index].enabled = progress < 1f;
        if (noise[index].enabled) noise[index].SetSignal(index, progress);
    }

    static Rect PanelBounds(float x, float top, float width, float height) =>
        new Rect(x / BoardWidth, (BoardHeight - top - height) / BoardHeight,
            width / BoardWidth, height / BoardHeight);
}

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class StartupPrologueNoise : MaskableGraphic
{
    int pattern = -1;
    float strength;

    internal void SetSignal(int panel, float progress)
    {
        int nextPattern = panel * 23 + Mathf.FloorToInt(progress * 10f);
        if (pattern == nextPattern) return;
        pattern = nextPattern;
        strength = 1f - progress;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var area = rectTransform.rect;
        for (int i = 0; i < 11; i++)
        {
            float y = Mathf.Lerp(area.yMin, area.yMax, Mathf.Repeat(i * .618f + pattern * .173f, 1f));
            float x = Mathf.Lerp(area.xMin, area.xMax, Mathf.Repeat(i * .385f + pattern * .237f, 1f));
            float width = area.width * (i % 4 == 0 ? .55f : .23f);
            var color = i % 3 == 0 ? Gold : Teal;
            color.a = strength * (i % 4 == 0 ? .22f : .36f);
            StartupRain.Quad(mesh, new Vector2(x, y),
                new Vector2(Mathf.Min(x + width, area.xMax), Mathf.Min(y + 1f + i % 3, area.yMax)), color);
        }
    }
}
