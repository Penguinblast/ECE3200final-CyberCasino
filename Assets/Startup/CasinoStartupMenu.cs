using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class CasinoStartupMenu : MonoBehaviour
{
    internal const string MenuScene = "Assets/Startup/CasinoStartup.unity";
    const string LobbyScene = "Assets/CasinoFloor/CasinoLobby.unity";
    const string PracticeScene = "Assets/PokerTable/PokerTablePreview.unity";

    [SerializeField] Texture2D exterior;
    [SerializeField] Texture2D titleWordmark;
    [SerializeField] Vector4 wordmarkUvs = new Vector4(0f, 0f, 1f, 1f);

    internal static readonly Color Ivory = new Color32(249, 239, 221, 255);
    internal static readonly Color Gold = new Color32(255, 189, 102, 255);
    internal static readonly Color Teal = new Color32(158, 200, 198, 255);
    readonly List<Button> buttons = new List<Button>(4);
    readonly List<Text> captions = new List<Text>(4);
    RectTransform root, backdrop, mainPage;
    StartupLuckScreen luckScreen;
    StartupSavePicker savePicker;
    StartupPrologue prologue;
    int pendingSlot;
    bool loading;
    readonly CasinoPauseMenu audioMenu = new CasinoPauseMenu();
    CanvasGroup startupControls;
    float audioOpenedAt;

    static bool luckScreenShown;
    internal static bool PracticeOpenedFromMenu { get; private set; }
    internal static bool ShowCompletedSlots;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLuckScreen() => luckScreenShown = false;

    void Awake()
    {
        var cameraObject = new GameObject("Startup camera", typeof(Camera), typeof(AudioListener));
        cameraObject.transform.SetParent(transform, false);
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(21, 19, 31, 255);
        camera.cullingMask = 0;
        CasinoAudioSettings.StartMusic(gameObject, "CasinoStartupMusic");

        var screen = new GameObject("Startup canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        screen.transform.SetParent(transform, false);
        screen.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;
        root = (RectTransform)screen.transform;
        startupControls = screen.AddComponent<CanvasGroup>();
        backdrop = Place(root, "Startup backdrop", 0, 0, 1, 1);

        var background = Place(backdrop, "Casino exterior", 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
        background.texture = exterior;
        background.color = exterior ? Color.white : (Color)new Color32(21, 19, 31, 255);
        background.raycastTarget = false;
        if (exterior)
        {
            var fit = background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)exterior.width / exterior.height;
        }

        var rain = Place(backdrop, "Falling rain", 0, 0, 1, 1).gameObject.AddComponent<StartupRain>();
        rain.raycastTarget = false;
        mainPage = Place(root, "Startup main page", 0, 0, 1, 1);
        BuildTitle(Place(mainPage, "CyberCasino title", .617f, .684f, .956f, .897f));

        var menu = Place(mainPage, "Main menu", .620f, .195f, .837f, .545f);
        AddButton(menu, "Enter casino", .758f, .966f, true, () => ShowSavePicker());
        AddButton(menu, "Poker practice", .501f, .709f, false, () => Open(PracticeScene));
        AddButton(menu, "Quit game", .244f, .452f, false, Application.Quit);
        AddButton(menu, "Change language", .013f, .177f, false, ChangeLanguage);
        SetVerticalNavigation(buttons);
        RefreshLanguage();
        savePicker = new StartupSavePicker(root, SelectSlot, ShowMainPage);

        if (!luckScreenShown && !ShowCompletedSlots)
        {
            luckScreenShown = true;
            mainPage.gameObject.SetActive(false);
            backdrop.gameObject.SetActive(false);
            luckScreen = new StartupLuckScreen(this, root, exterior, FinishLuckScreen);
        }
    }

    void Start()
    {
        var input = EventSystem.current;
        if (!input || input.gameObject.scene != gameObject.scene)
        {
            var inputObject = new GameObject("Startup input", typeof(EventSystem), typeof(StandaloneInputModule));
            inputObject.transform.SetParent(transform, false);
            input = inputObject.GetComponent<EventSystem>();
        }
        if (ShowCompletedSlots)
        {
            luckScreenShown = true;
            ShowCompletedSlots = false;
            ShowSavePicker();
        }
        else SelectButton(luckScreen == null ? buttons[0] : luckScreen.SkipButton);
    }

    void FinishLuckScreen(bool heads)
    {
        luckScreen.Close();
        luckScreen = null;
        ShowMainPage();
        if (heads) StartCoroutine(ShowLuckyMessage());
    }

    IEnumerator ShowLuckyMessage()
    {
        var toast = Place(mainPage, "Luck success", .20f, .065f, .80f, .155f);
        var panel = toast.gameObject.AddComponent<Image>();
        panel.color = new Color32(24, 20, 31, 246);
        panel.raycastTarget = false;

        var border = Place(toast, "Amber rule", 0f, .96f, 1f, 1f).gameObject.AddComponent<Image>();
        border.color = Gold;
        border.raycastTarget = false;

        var message = Label(Place(toast, "Message", .04f, 0f, .96f, 1f), 28, Gold, TextAnchor.MiddleCenter);
        message.text = CasinoLanguage.Chinese ? "真幸运，你可以玩游戏了" : "Lucky you! You get to play.";
        yield return new WaitForSecondsRealtime(2.5f);
        Destroy(toast.gameObject);
    }

    void Update()
    {
        if (loading || luckScreen != null) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (audioMenu.IsOpen)
            {
                audioMenu.Back();
                ResumeStartup();
            }
            else if (!savePicker.CancelIfConfirming())
            {
                audioOpenedAt = Time.unscaledTime;
                startupControls.interactable = startupControls.blocksRaycasts = false;
                audioMenu.OpenAudio();
            }
            return;
        }
        if (!audioMenu.IsOpen && prologue != null && prologue.Visible)
            prologue.Tick(Time.unscaledTime);
    }

    void OnGUI()
    {
        if (!audioMenu.IsOpen) return;
        audioMenu.Draw();
        if (!audioMenu.IsOpen) ResumeStartup();
    }

    void ResumeStartup()
    {
        startupControls.interactable = startupControls.blocksRaycasts = true;
        if (prologue != null && prologue.Visible)
            prologue.DelayPlayback(Time.unscaledTime - audioOpenedAt);
    }

    void ShowMainPage()
    {
        savePicker.Hide();
        backdrop.gameObject.SetActive(true);
        mainPage.gameObject.SetActive(true);
        SelectButton(buttons[0]);
    }

    void ShowSavePicker(string warning = "")
    {
        if (loading) return;
        prologue?.Hide();
        pendingSlot = 0;
        backdrop.gameObject.SetActive(true);
        mainPage.gameObject.SetActive(false);
        SelectButton(savePicker.Show(warning));
    }

    void SelectSlot(int slot)
    {
        if (loading || !savePicker.Visible) return;
        var info = CasinoSession.InspectSlot(slot);
        if (info.State == CasinoSession.SlotState.Saved)
        {
            if (CasinoSession.TryOpenSlot(slot, createIfEmpty: false)) Open(LobbyScene);
            else ShowSavePicker("The save could not be opened.");
            return;
        }
        if (info.State != CasinoSession.SlotState.Empty)
        {
            ShowSavePicker("The save could not be opened.");
            return;
        }

        prologue = prologue ?? new StartupPrologue(root, CompletePrologue);
        if (!prologue.Show(CasinoLanguage.Chinese, Time.unscaledTime))
        {
            ShowSavePicker("The prologue could not be loaded.");
            return;
        }
        pendingSlot = slot;
        savePicker.Hide();
        backdrop.gameObject.SetActive(false);
        SelectButton(prologue.AdvanceButton);
    }

    void CompletePrologue()
    {
        if (pendingSlot == 0 || loading) return;
        if (CasinoSession.TryOpenSlot(pendingSlot, createIfEmpty: true)) Open(LobbyScene);
        else ShowSavePicker("Progress could not be saved.");
    }

    static void SelectButton(Button button)
    {
        var input = EventSystem.current;
        if (!input) return;
        input.firstSelectedGameObject = button.gameObject;
        input.SetSelectedGameObject(button.gameObject);
    }

    void BuildTitle(RectTransform group)
    {
        if (titleWordmark)
        {
            var logo = Place(group, "CyberCasino2027 bilingual wordmark", 0, 0, 1, 1)
                .gameObject.AddComponent<RawImage>();
            logo.texture = titleWordmark;
            logo.uvRect = new Rect(wordmarkUvs.x, wordmarkUvs.y, wordmarkUvs.z, wordmarkUvs.w);
            logo.raycastTarget = false;
            var fit = logo.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (titleWordmark.width * wordmarkUvs.z) / (titleWordmark.height * wordmarkUvs.w);
            return;
        }

        var header = Label(Place(group, "Chinese title", 0, .414f, 1, .915f), 57, Ivory,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        header.supportRichText = true;
        header.text = "赛博荷官<color=#FFBD66>2027</color>";
        AddShadow(header);

        var english = Label(Place(group, "English title", .004f, .091f, 1, .425f), 35, Teal,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        english.text = "CyberCasino2027";
        AddShadow(english);

        var mark = Place(group, "Amber title rule", .006f, .965f, .163f, .987f).gameObject.AddComponent<Image>();
        mark.raycastTarget = false;
        mark.color = Gold;
    }

    void AddButton(RectTransform menu, string id, float bottom, float top, bool primary, Action action)
    {
        var rect = Place(menu, id, 0, bottom, 1, top);
        var button = CreateButton(rect, primary, action);
        var caption = Label(Place(rect, "Caption", .082f, .05f, .83f, .95f),
            top - bottom < .18f ? 17 : 24, primary ? Gold : Ivory, TextAnchor.MiddleLeft, FontStyle.Bold);
        buttons.Add(button);
        captions.Add(caption);
    }

    internal static Button CreateButton(RectTransform rect, bool primary, Action action)
    {
        var shape = rect.gameObject.AddComponent<StartupButtonShape>();
        shape.Primary = primary;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = shape;
        var colors = button.colors;
        colors.normalColor = new Color(.88f, .90f, .94f, .96f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.78f, .83f, .85f, 1f);
        colors.fadeDuration = .12f;
        button.colors = colors;
        button.onClick.AddListener(() => action());
        return button;
    }

    internal static void SetVerticalNavigation(IReadOnlyList<Button> buttons)
    {
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Count - 1) % buttons.Count],
                selectOnDown = buttons[(i + 1) % buttons.Count],
            };
    }

    void ChangeLanguage()
    {
        CasinoLanguage.Toggle();
        RefreshLanguage();
    }

    void RefreshLanguage()
    {
        bool zh = CasinoLanguage.Chinese;
        captions[0].text = zh ? "进入赌场" : "Enter Casino";
        captions[1].text = zh ? "扑克练习" : "Poker Practice";
        captions[2].text = zh ? "退出游戏" : "Quit Game";
        captions[3].text = CasinoLanguage.SwitchLabel;
    }

    void Open(string path)
    {
        if (loading) return;
        loading = true;
        PracticeOpenedFromMenu = path == PracticeScene;
        SceneManager.LoadScene(path);
    }

    internal static void ClearPracticeEntry() => PracticeOpenedFromMenu = false;

    static void AddShadow(Text text)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(.035f, .028f, .06f, .85f);
        shadow.effectDistance = new Vector2(2, -2);
    }

    internal static Text Label(RectTransform rect, int size, Color color, TextAnchor alignment, FontStyle style = FontStyle.Normal)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = CasinoLanguage.UiFont;
        text.fontStyle = style;
        text.fontSize = size;
        text.resizeTextMaxSize = size;
        text.resizeTextMinSize = Mathf.Min(14, size);
        text.resizeTextForBestFit = true;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    internal static RectTransform Place(RectTransform parent, string name, float left, float bottom, float right, float top)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class StartupButtonShape : MaskableGraphic
{
    internal bool Primary { get; set; }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var bounds = rectTransform.rect;
        var border = Primary ? new Color32(223, 143, 70, 255) : new Color32(103, 147, 150, 255);
        var fill = Primary ? new Color32(49, 33, 37, 244) : new Color32(23, 30, 43, 237);
        Polygon(mesh, bounds, 10, border);
        bounds = Rect.MinMaxRect(bounds.xMin + 1.5f, bounds.yMin + 1.5f, bounds.xMax - 1.5f, bounds.yMax - 1.5f);
        Polygon(mesh, bounds, 9, fill);

        var accent = Primary ? new Color32(248, 178, 94, 255) : new Color32(143, 187, 186, 255);
        if (Primary)
            StartupRain.Quad(mesh, new Vector2(bounds.xMin + 2, bounds.yMin + 8),
                new Vector2(bounds.xMin + 5, bounds.yMax - 8), accent);

        float x = bounds.xMax - 20f;
        float y = bounds.center.y;
        int first = mesh.currentVertCount;
        mesh.AddVert(new Vector2(x - 4f, y - 7f), accent, Vector2.zero);
        mesh.AddVert(new Vector2(x + 4f, y), accent, Vector2.zero);
        mesh.AddVert(new Vector2(x - 4f, y + 7f), accent, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
    }

    static void Polygon(VertexHelper mesh, Rect r, float cut, Color32 col)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(new Vector2(r.xMin, r.yMin), col, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax - cut, r.yMin), col, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin + cut), col, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMax), col, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin + cut, r.yMax), col, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax - cut), col, Vector2.zero);
        for (int i = 1; i < 5; i++) mesh.AddTriangle(start, start + i, start + i + 1);
    }
}
