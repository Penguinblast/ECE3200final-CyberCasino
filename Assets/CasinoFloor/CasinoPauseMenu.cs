using UnityEngine;

internal sealed class CasinoPauseMenu
{
    enum Page { Closed, Main, Audio, Rules, Operation, Leave, Save }

    Page page;
    string gameId;
    string customRules;
    Vector2 rulesScroll;
    GUIStyle text;
    GUIStyle button;

    System.Action dismissRules;
    bool directRules;
    internal bool ShowingRules => page == Page.Rules;

    internal void OpenRules(string tableId, System.Action dismiss = null)
    {
        Open(tableId);
        directRules = true;
        dismissRules = dismiss;
        page = Page.Rules;
    }

    internal bool IsOpen => page != Page.Closed;

    internal void Open(string tableId, string rules = null)
    {
        directRules = false;
        dismissRules = null;
        gameId = tableId;
        customRules = rules;
        rulesScroll = Vector2.zero;
        page = Page.Main;
    }

    internal void Back()
    {
        if (!IsOpen) return;
        if (directRules && ShowingRules)
        {
            var action = dismissRules;
            Close();
            action?.Invoke();
            return;
        }
        if (page == Page.Audio) CasinoAudioSettings.Save();
        page = page == Page.Main ? Page.Closed : Page.Main;
        GUIUtility.hotControl = 0;
    }

    internal void Close()
    {
        if (page == Page.Audio) CasinoAudioSettings.Save();
        page = Page.Closed;
    }

    internal void Draw(CasinoNetwork network = null, System.Action leavePractice = null)
    {
        if (!IsOpen) return;
        if (text == null)
        {
            Font font = CasinoLanguage.UiFont;
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, wordWrap = true };
            button = CasinoControls.Button(20);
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
                new Vector3((Screen.width - 640 * scale) / 2, (Screen.height - 530 * scale) / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            GUI.color = new Color(.07f, .12f, .16f);
            GUI.DrawTexture(new Rect(0, 0, 640, 530), Texture2D.whiteTexture);
            GUI.color = Color.white;

            switch (page)
            {
                case Page.Main:
                    DrawMain(network, leavePractice);
                    break;
                case Page.Audio:
                    GUI.Label(new Rect(42, 28, 556, 43), Localize("Audio settings", "音效设置"), text);
                    CasinoAudioSettings.Effects = Slider(86, Localize("Sound effects", "音效音量"), CasinoAudioSettings.Effects);
                    CasinoAudioSettings.Music = Slider(184, Localize("Background music", "背景音乐音量"), CasinoAudioSettings.Music);
                    DrawBack();
                    break;
                case Page.Rules:
                    DrawText(Localize("How to play", "玩法说明"), customRules ?? Rules(gameId));
                    if (directRules)
                    {
                        if (GUI.Button(new Rect(42, 446, 556, 48), Localize("Continue to table", "进入赌桌"), CasinoControls.Button(20, CasinoControls.Kind.Primary))) Back();
                    }
                    else DrawBack();
                    break;
                case Page.Operation:
                    DrawText(Localize("Current operation", "本次行动"), network.Session.RunOverview + "\n\n" + network.Session.RoundReceipt);
                    DrawBack();
                    break;
                case Page.Leave:
                case Page.Save:
                    bool save = page == Page.Save;
                    DrawText(save ? Localize("Save and return to title?", "保存并返回主菜单？") :
                        Localize("Leave the table?", "离开赌桌？"), network?.ExitNote(save) ?? Localize("The practice hand will end.", "当前练习将结束。"));
                    if (GUI.Button(new Rect(42, 386, 556, 48), Localize("Confirm", "确认"), button))
                    {
                        if (network != null) network.MenuExit(save);
                        else { Close(); leavePractice?.Invoke(); }
                    }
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

    void DrawText(string title, string body)
    {
        GUI.Label(new Rect(42, 22, 556, 48), title, text);
        var content = new GUIContent(body);
        float height = Mathf.Max(280, text.CalcHeight(content, 525));
        rulesScroll = GUI.BeginScrollView(new Rect(42, 80, 556, 280), rulesScroll, new Rect(0, 0, 525, height));
        GUI.Label(new Rect(0, 0, 525, height), content, text);
        GUI.EndScrollView();
    }

    void DrawMain(CasinoNetwork network, System.Action leavePractice)
    {
        GUI.Label(new Rect(42, 20, 556, 42), Localize("Paused", "已暂停"), text);
        if (GUI.Button(new Rect(42, 70, 556, 48), Localize("Continue", "继续游戏"), CasinoControls.Button(20, CasinoControls.Kind.Primary))) Back();
        if (GUI.Button(new Rect(42, 134, 270, 45), Localize("How to play", "玩法说明"), button)) page = Page.Rules;
        if (GUI.Button(new Rect(328, 134, 270, 45), CasinoLanguage.SwitchLabel, button)) CasinoLanguage.Toggle();
        if (GUI.Button(new Rect(42, 191, 270, 45), Localize("Audio settings", "音量设置"), button)) page = Page.Audio;
        if (network == null)
        {
            if (leavePractice != null && GUI.Button(new Rect(328, 191, 270, 45), Localize("Leave practice", "离开练习"), button)) page = Page.Leave;
            return;
        }
        if (GUI.Button(new Rect(328, 191, 270, 45), Localize("Current operation", "本次行动"), button)) page = Page.Operation;
        if (GUI.Button(new Rect(42, 249, 556, 45), Localize("Replay first-round guide", "重看首局引导"), button))
        {
            network.Session.SetTutorialStage(CasinoSession.TutorialTable);
            Back();
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && network.CanMenuExit(false);
        if (GUI.Button(new Rect(42, 308, 270, 45), Localize("Return to lobby", "返回大厅"), button)) page = Page.Leave;
        GUI.enabled = enabled && network.CanMenuExit(true);
        if (GUI.Button(new Rect(328, 308, 270, 45), Localize("Save and return to title", "保存并返回主菜单"), button)) page = Page.Save;
        GUI.enabled = enabled;
        GUI.Label(new Rect(42, 370, 556, 132), network.ExitNote(false), text);
    }

    void DrawBack()
    {
        if (GUI.Button(new Rect(42, 446, 556, 48), Localize("Back", "返回"), button))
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
                return Localize("Pick Big or Small for each guest. Drag the cup side to side twice, then release to reveal the dice. Press Space or drag up to settle. Press Down to start the next round. Double-click your ally to signal them.",
                    "为每位赌客选大或小。左右拖动骰盅两次，松手开盅。按空格或上拖结算，按下方向键开始下一局，双击内应发送暗号。");
            case "table.duckrace":
                return Localize("Lock the wagers and start the race. Select a lane to target an intervention. The first duck to cross the finish line determines the payout.",
                    "锁定下注后开始比赛。选中赛道可对对应的鸭子使用干预。第一只越过终点的鸭子决定赔付。");
            case "table.pinball":
                return Localize("Launch the ball and let it fall through the board. The slot where it lands determines the payout. Any available intervention appears beside the board.",
                    "发射弹珠，让它沿球台落下。最终落入的槽位决定赔付。可用干预会显示在球台旁。");
            case "table.slots":
                return Localize("Guests play automatically while the machine is active. Adjust the house edge and use unlocked skills from the machine panel.",
                    "机器营业时，赌客会自动游玩。可在机器面板调节赌场优势，并使用已解锁的技能。");
            case "table.baccarat":
                return Localize("Choose Player, Banker or Tie and lock the wager. The side closest to 9 wins. You can swap the next two cards once before revealing. Deal any third cards required by the rules, then settle.",
                    "选择闲、庄或和并锁定下注。点数只取个位，更接近九点的一方获胜。开牌前可交换牌靴顶端的两张牌一次。按规则补牌后结算。");
            case "table.blackjack":
                return Localize("Aim for a hand closer to 21 than the dealer without going over. Follow the available actions shown at the table.",
                    "点数尽量接近 21 且不能超过，胜负取决于与荷官的点数比较。可用操作会显示在桌内。");
            default:
                return Localize("Follow the controls and round status shown at this table.", "按赌桌上的控件和回合提示操作。");
        }
    }
}
