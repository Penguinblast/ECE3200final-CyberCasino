using UnityEngine;

internal sealed class CasinoPauseMenu
{
    enum Page { Closed, Main, Audio, Rules }

    Page page;
    string gameId;
    string customRules;
    System.Action leaveTable;
    Vector2 rulesScroll;
    GUIStyle text;
    GUIStyle button;

    internal bool IsOpen => page != Page.Closed;

    internal void Open(string tableId, string rules = null, System.Action leaveTable = null)
    {
        gameId = tableId;
        customRules = rules;
        this.leaveTable = leaveTable;
        rulesScroll = Vector2.zero;
        page = Page.Main;
    }

    internal void Back()
    {
        if (!IsOpen) return;
        if (page == Page.Audio) CasinoAudioSettings.Save();
        page = page == Page.Main ? Page.Closed : Page.Main;
        GUIUtility.hotControl = 0;
    }

    internal void Close()
    {
        if (page == Page.Audio) CasinoAudioSettings.Save();
        page = Page.Closed;
    }

    internal void Draw()
    {
        if (!IsOpen) return;
        if (text == null)
        {
            Font font = Resources.Load<Font>("CasinoMenuUI") ?? CasinoLanguage.UiFont;
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, wordWrap = true };
            text.normal.textColor = PixelCasinoSkin.Paper;
            button = PixelCasinoSkin.Button(20);
        }

        var previous = GUI.matrix;
        var color = GUI.color;
        int depth = GUI.depth;
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        try
        {
            GUI.depth = -100;
            GUI.color = new Color(0, 0, 0, .77f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = previous * Matrix4x4.TRS(
                new Vector3((Screen.width - 640 * scale) / 2, (Screen.height - 390 * scale) / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            PixelCasinoSkin.Frame(new Rect(0, 0, 640, 390), PixelCasinoSkin.Slate);

            switch (page)
            {
                case Page.Main:
                    DrawMain();
                    break;
                case Page.Audio:
                    GUI.Label(new Rect(42, 28, 556, 43), Localize("Audio settings", "音效设置"), text);
                    CasinoAudioSettings.Effects = Slider(86, Localize("Sound effects", "音效音量"), CasinoAudioSettings.Effects);
                    CasinoAudioSettings.Music = Slider(184, Localize("Background music", "背景音乐音量"), CasinoAudioSettings.Music);
                    DrawBack();
                    break;
                case Page.Rules:
                    GUI.Label(new Rect(42, 28, 556, 43), Localize("How to play", "玩法介绍"), text);
                    var content = new GUIContent(customRules ?? Rules(gameId));
                    float height = Mathf.Max(205, text.CalcHeight(content, 525));
                    rulesScroll = GUI.BeginScrollView(new Rect(42, 86, 556, 205), rulesScroll,
                        new Rect(0, 0, 525, height));
                    GUI.Label(new Rect(0, 0, 525, height), content, text);
                    GUI.EndScrollView();
                    DrawBack();
                    break;
            }
        }
        finally
        {
            GUI.matrix = previous;
            GUI.color = color;
            GUI.depth = depth;
        }
    }

    void DrawMain()
    {
        GUI.Label(new Rect(42, 28, 556, 43), Localize("Paused", "已暂停"), text);
        if (GUI.Button(new Rect(42, 78, 556, 44), Localize("Resume", "继续"), button))
            Back();
        if (gameId != null && GUI.Button(new Rect(42, 135, 556, 44), Localize("How to play", "玩法介绍"), button))
            page = Page.Rules;
        if (GUI.Button(new Rect(42, 192, 556, 44), Localize("Audio settings", "音效设置"), button))
            page = Page.Audio;
        if (GUI.Button(new Rect(42, 249, 556, 44), CasinoLanguage.SwitchLabel, button))
            CasinoLanguage.Toggle();
        if (leaveTable != null && GUI.Button(new Rect(42, 306, 556, 44), Localize("Return to lobby", "返回大厅"), button))
        {
            var leave = leaveTable;
            Close();
            leave();
        }
    }

    void DrawBack()
    {
        if (GUI.Button(new Rect(42, 306, 556, 48), Localize("Back", "返回"), button))
            Back();
    }

    float Slider(float top, string label, float value)
    {
        GUI.Label(new Rect(42, top, 556, 35), label + "   " + Mathf.RoundToInt(value * 100) + "%", text);
        return GUI.HorizontalSlider(new Rect(42, top + 47, 556, 28), value, 0, 1);
    }

    static string Localize(string english, string chinese) => CasinoLanguage.Chinese ? chinese : english;

    static string Rules(string tableId)
    {
        switch (tableId)
        {
            case "table.poker":
            case "table.vip":
                return Localize("Deal hole cards and community cards in order. Guests bet between streets. At showdown, the best five-card hand wins. Use the dealer controls before the timer expires.",
                    "按顺序发手牌和公共牌。每轮发牌之间由赌客下注，摊牌时最佳五张牌获胜。请在计时结束前使用荷官操作。");
            case "table.poker-practice":
                return Localize("Use the deal controls to reveal hole cards and community cards, then progress to showdown. Practice uses sample hands and does not affect the casino ledger.",
                    "用发牌控件依次翻开手牌和公共牌，练习到摊牌。练习使用示例牌局，不影响赌场账本。");
            case "table.roulette":
                return Localize("Let the guests place their wagers, then spin the wheel. The pocket where the ball lands determines which bets pay out.",
                    "等待赌客下注，然后转动轮盘。小球落入的号码决定各项下注的输赢。");
            case "table.sicbo":
                return Localize("Guests place their own Big or Small wagers. Drag the cup side to side, then release to reveal and settle. Press Down to start the next round. Double-click an ally to distract the other guests.",
                    "赌客自行押大或押小。左右拖动骰盅，松手开盅并自动结算。按下方向键开始下一轮，双击内应可分散注意。");
            case "table.duckrace":
                return Localize("Lock the wagers and start the race. Select a lane to target an intervention. The first duck to cross the finish line determines the payout.",
                    "锁定下注后开始比赛。选中赛道可对对应的鸭子使用干预。第一只越过终点的鸭子决定赔付。");
            case "table.pinball":
                return Localize("Launch the ball and let it fall through the board. The slot where it lands determines the payout. Any available intervention appears beside the board.",
                    "发射弹珠，让它沿球台落下。最终落入的槽位决定赔付。可用干预会显示在球台旁。");
            case "table.slots":
                return Localize("Guests play automatically while the machine is active. Adjust the house edge and use unlocked skills from the machine panel.",
                    "机器营业时，赌客会自动游玩。可在机器面板调节赌场优势，并使用已解锁的技能。");
            case "table.blackjack":
                return Localize("Aim for a hand closer to 21 than the dealer without going over. Follow the available actions shown at the table.",
                    "点数尽量接近 21 且不能超过，胜负取决于与荷官的点数比较。可用操作会显示在桌内。");
            case "table.baccarat":
                return Localize("The side with a total closer to nine wins. Only the last digit of the card total counts. Use the on-table controls to play the round.",
                    "总点数更接近 9 的一方获胜，牌面总和只取个位数。使用桌内控件完成本轮。");
            default:
                return Localize("Follow the controls and round status shown at this table.", "按赌桌上的控件和回合提示操作。");
        }
    }
}
