using UnityEngine;

internal sealed class CasinoPauseMenu
{
    enum Page { Closed, Main, Audio, Rules, Operation, Leave, Save }

    Page page;
    string gameId;
    string customRules;
    Vector2 rulesScroll;
    GUIStyle text;
    GUIStyle button, heading;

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

    internal void OpenAudio()
    {
        Open(null);
        directAudio = true;
        page = Page.Audio;
    }

    bool directAudio;

    internal void Open(string tableId, string rules = null)
    {
        directRules = false;
        directAudio = false;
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
        page = page == Page.Main || directAudio ? Page.Closed : Page.Main;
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
            text.normal.textColor = PixelCasinoSkin.Paper;
            heading = new GUIStyle(text) { fontSize = 24 };
            button = CasinoControls.Button(24);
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
            PixelCasinoSkin.Frame(new Rect(0, 0, 640, 530), PixelCasinoSkin.Slate);

            switch (page)
            {
                case Page.Main:
                    DrawMain(network, leavePractice);
                    break;
                case Page.Audio:
                    GUI.Label(new Rect(42, 28, 556, 43), Localize("Audio settings", "音效设置"), heading);
                    CasinoAudioSettings.Effects = Slider(86, Localize("Sound effects", "音效音量"), CasinoAudioSettings.Effects);
                    CasinoAudioSettings.Music = Slider(184, Localize("Background music", "背景音乐音量"), CasinoAudioSettings.Music);
                    DrawBack();
                    break;
                case Page.Rules:
                    DrawText(Localize("How to play", "玩法说明"), customRules ?? Rules(gameId));
                    if (directRules)
                    {
                        if (GUI.Button(new Rect(42, 446, 556, 48), Localize("Continue to table", "进入赌桌"), CasinoControls.Button(24, CasinoControls.Kind.Primary))) Back();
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
        GUI.Label(new Rect(42, 22, 556, 48), title, heading);
        var content = new GUIContent(body);
        float height = Mathf.Max(280, text.CalcHeight(content, 525));
        rulesScroll = GUI.BeginScrollView(new Rect(42, 80, 556, 280), rulesScroll, new Rect(0, 0, 525, height));
        GUI.Label(new Rect(0, 0, 525, height), content, text);
        GUI.EndScrollView();
    }

    void DrawMain(CasinoNetwork network, System.Action leavePractice)
    {
        GUI.Label(new Rect(42, 20, 556, 42), Localize("Paused", "已暂停"), heading);
        if (GUI.Button(new Rect(42, 70, 556, 48), Localize("Continue", "继续游戏"), CasinoControls.Button(24, CasinoControls.Kind.Primary))) Back();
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
        if (GUI.Button(new Rect(328, 308, 270, 45), Localize("Save and return to title", "保存并返回主菜单"), CasinoControls.Button(20))) page = Page.Save;
        GUI.enabled = enabled;
        float noteTop = 370;
        if (network.CanOpenDiceTools)
        {
            if (GUI.Button(new Rect(42, 365, 556, 44), Localize("Dice tools & equipment", "骰桌工具与装备"), button))
                network.OpenDiceTools();
            noteTop = 423;
        }
        GUI.Label(new Rect(42, noteTop, 556, 96), network.ExitNote(false), text);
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
            case "table.poker-practice":
                return CyberCasino.Poker.PokerTableView.SettingsText("TECHNIQUES_HELP") + "\n\n" +
                    CyberCasino.Poker.PokerTableView.SettingsText("HAND_RANKS_HELP");
            case "table.roulette":
                return Localize("Guests bet first. Click the hub to spin. A / D picks a sector. Click Red, Black or Gray to guide within it, or click a colored pocket to set both. Gold dots show eligible pockets. Right-click to clear.\n\nGuidance adds 3 base suspicion at launch. Guide chance is 30%, 55% with a biased ball (Q), 48% with tilt (T), or 78% with both. A miss rolls freely. Use Up / Down to trim speed and Left / Right for one late shift.",
                    "赌客押完后点击轴心开转。A / D 选择区域，点红、黑、灰选择区内颜色。直接点轮盘色格可同时选区和颜色。金点标出目标格，右键取消引导。\n\n引导在开转时增加 3 点基础警觉。普通球引导率 30%，Q 换偏心球后 55%，T 倾斜后 48%，两者叠加 78%。引导失败时自然滚动。↑ ↓ 调速，落点前可用 ← → 拨动一格。");
            case "table.sicbo":
                return Localize("Guests place their own Big or Small wagers. After bets, press Q to select a reserve and a table die. Complete the J/K/L sequence to swap. Drag the cup side to side, then release to reveal and pay out. Press Down to start the next round.",
                    "赌客自行押大或押小。押完后按 Q，选中袖口骰和桌面骰，再完成 J/K/L 快速按键以换骰。左右拖动骰盅，松手开盅并自动结算。按下方向键开启下一轮。");
            case "table.duckrace":
                return Localize("Lock the wagers and start the race. Select a lane to target an intervention. The first duck to cross the finish line determines the payout.",
                    "锁定下注后开始比赛。选中赛道可对对应的鸭子使用干预。第一只越过终点的鸭子决定赔付。");
            case "table.pinball":
                return Localize("Launch the ball and let it fall through the board. The slot where it lands determines the payout. Any available intervention appears beside the board.",
                    "发射弹珠，让它沿球台落下。最终落入的槽位决定赔付。可用干预会显示在球台旁。");
            case NeonShuttleGame.AnchorId:
                return Localize(
                    "Lock the wagers, then start the shuttle. Three guests automatically cash out at their own target gates. Gates pay 1.25×, 1.80×, 3.00× and 5.00×. A closed gate ends the ride and locked returns are kept. Delay Gate works during the three-second countdown. Force Close guarantees a closure during the crossing. Each skill can be used once per round, on different gates. An inspection pauses the shuttle. Purge to resume or confirm tampering to void the round.",
                    "锁定下注后发车。三位赌客各自到达目标关时自动兑现。四关倍率为 1.25×、1.80×、3.00×、5.00×。闸门关闭会结束行程，已锁定的返还仍有效。发车倒计时可延迟闸机，行驶时可强制落闸。两种技能各限一次，须用在不同关卡。核查会暂停车辆，清痕后继续，确认作弊则整局作废。");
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
