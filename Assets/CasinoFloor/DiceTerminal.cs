using UnityEngine;
using DealerPrototype;

internal sealed class DiceTerminal
{
    internal const string AnchorId = "table.sicbo";
    internal const string PanelId = "dice";
    static readonly Rect MiniatureArea = new Rect(140, 255, 1000, 360);
    static readonly Color Background = PixelCasinoSkin.Ink;
    GUIStyle button;
    static readonly string[] Names = {"普通骰", "重复面骰 345345", "配重骰（偏向 6）", "机械骰", "数码骰"};
    readonly CasinoSession ledger;
    readonly System.Action back;
    readonly DiceTableGame game;
    readonly Sprite felt;
    readonly Sprite[] people;
    bool open, shop;
    int slot;
    DiceTableVisual visual;
    bool dragging, moving, help, menu;
    float lastMoveTime, resultVisibleUntil;
    Vector2 dragOrigin, cupOffset;
    readonly DiceCupGesture gesture = new DiceCupGesture();
    bool shakeTriggered;
    string notice = "";
    internal bool IsPaused => open && (menu || shop);
    internal bool IsShowingResult => open && Time.unscaledTime < resultVisibleUntil;
    bool CanInteract => !menu && !shop && !ledger.Run.HasOffer;
    internal void ToggleMenu()
    {
        menu = !shop && !menu;
        shop = false;
        help = false;
        notice = "";
        CancelDrag();
    }

    internal DiceTerminal(CasinoSession session, System.Action exit, Sprite table, Sprite[] guests)
    {
        ledger = session;
        back = exit;
        felt = table;
        people = guests;
        game = ledger.LoadDice();
    }

    void Save() => ledger.CheckpointDice(game);
    internal void Open()
    {
        if (open)
            return;
        visual = new DiceTableVisual();
        open = true;
        shop = menu = help = false;
        notice = "";
        resultVisibleUntil = 0;
        if (game.round == 0)
            BeginBetting();
    }

    internal void Close()
    {
        if (!open)
            return;
        open = false;
        CancelDrag();
        visual.Dispose();
        visual = null;
        Save();
    }

    internal void CancelDrag()
    {
        dragging = moving = shakeTriggered = false;
        cupOffset = Vector2.zero;
    }

    internal void Tick(float dt)
    {
        if (!open)
            return;
        if (Time.unscaledTime - lastMoveTime > .08f)
            moving = false;
        if (CanInteract && !game.settled)
        {
            game.SkillExposureMultiplier = ledger.Run.ExposureMultiplier(skill: true);
            game.Tick(dt);
            if (game.settled)
                Commit();
        }

        visual.Update(game, dt, dragging && moving, cupOffset);
    }

    void Commit()
    {
        CancelDrag();
        notice = "";
        if (ledger.RecordDiceRound(game))
            resultVisibleUntil = Time.unscaledTime + 1.25f;
    }

    void BeginBetting()
    {
        if (game.BeginBetting())
        {
            notice = "";
            Save();
        }
        else
            notice = "接待结束，资金不足";
    }

    bool Button(Rect r, string text)
    {
        if (button == null) button = PixelCasinoSkin.Button(17);
        return GUI.Button(r, DiceText.T(text), button);
    }

    void Text(Rect r, string text, int size = 20)
    {
        var style = new GUIStyle(GUI.skin.label)
        {fontSize = size, wordWrap = true};
        GUI.Label(r, DiceText.T(text), style);
    }

    internal void Draw()
    {
        if (!open)
            return;
        var savedMatrix = GUI.matrix;
        bool savedEnabled = GUI.enabled;
        var oldFont = GUI.skin.font;
        try
        {
            GUI.skin.font = CasinoLanguage.UiFont;
            Fill(new Rect(0, 0, Screen.width, Screen.height), Background);
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Vector2 origin = new Vector2(Screen.width - 1280f * scale, Screen.height - 720f * scale) * .5f;
            GUI.matrix = savedMatrix * Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.enabled = savedEnabled && !ledger.Run.HasOffer;
            DrawContent();
        }
        finally
        {
            GUI.skin.font = oldFont;
            GUI.matrix = savedMatrix;
            GUI.enabled = savedEnabled;
        }
    }

    void DrawContent()
    {
        Fill(new Rect(0, 0, 1280, 67), PixelCasinoSkin.Slate);
        Fill(new Rect(0, 66, 1280, 2), PixelCasinoSkin.Rule);
        Text(new Rect(40, 22, 600, 40), (game.betting ? "请先押大／押小" : game.settled ? "本轮结束" : game.seconds.ToString("F1") + " 秒") + "   警觉 " + game.alert.ToString("F0"), 22);
        if (CasinoGear.Button(new Rect(1185, 18, 44, 44)))
            ToggleMenu();
        if (shop)
            DrawShop();
        else
            DrawTable();
        if (menu)
            DrawMenu();
        Text(new Rect(40, 680, 1200, 30), notice, 15);
    }

    void DrawMenu()
    {
        Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, .85f));
        PixelCasinoSkin.Frame(new Rect(350, 130, 580, help ? 566 : 478), PixelCasinoSkin.Slate);
        Text(new Rect(390, 185, 500, 40), "已暂停", 26);
        if (Button(new Rect(405, 250, 470, 45), "继续"))
            ToggleMenu();
        if (Button(new Rect(405, 310, 470, 45), "黑市 / 装备"))
        {
            if (game.settled)
            {
                shop = true;
                menu = false;
            }
            else
                notice = "结算后才可换装";
        }

        if (Button(new Rect(405, 370, 470, 45), "操作说明"))
            help = !help;
        if (Button(new Rect(405, 490, 470, 45), "更换骰盅：" + (game.cupStyle == 0 ? "皮革盅" : "铜色盅")))
        {
            if (game.settled || game.betting)
            {
                game.cupStyle = 1 - game.cupStyle;
                Save();
            }
            else
                notice = "请在押注前或结算后换盅";
        }

        if (Button(new Rect(405, 430, 470, 45), "返回大厅"))
            back();
        if (Button(new Rect(405, 550, 470, 45), CasinoLanguage.SwitchLabel))
            CasinoLanguage.Toggle();
        if (help)
            Text(new Rect(383, 596, 518, 91), "拖骰盅来回摇，松手开盅。鼠标指向骰子，用左右选骰位，上下调整机械／数码骰。开盅后上推骰盅区域结算，再下拉开始下一局。双击内应配合。Esc 暂停。", 17);
    }

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = PixelCasinoSkin.Tint(color);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void SpriteAt(Sprite sprite, Rect rect)
    {
        if (!sprite)
            return;
        var uv = sprite.textureRect;
        uv = new Rect(uv.x / sprite.texture.width, uv.y / sprite.texture.height, uv.width / sprite.texture.width, uv.height / sprite.texture.height);
        GUI.DrawTextureWithTexCoords(rect, sprite.texture, uv, true);
    }

    void Chips(float x, float y, int amount)
    {
        int count = Mathf.Clamp(Mathf.CeilToInt(amount / 10f), 0, 12);
        for (int i = 0; i < count; i++)
        {
            Fill(new Rect(x + (i / 6) * 23, y - (i % 6) * 5, 20, 5), i % 2 == 0 ? new Color(.75f, .3f, .18f) : new Color(.9f, .7f, .3f));
        }

        if (new Rect(x - 5, y - 40, 60, 55).Contains(Event.current.mousePosition))
            Text(new Rect(x - 15, y - 65, 120, 25), amount.ToString(), 16);
    }

    void DrawShop()
    {
        PixelCasinoSkin.Frame(new Rect(54, 85, 1168, 542), PixelCasinoSkin.Slate);
        Text(new Rect(80, 95, 1050, 45), "黑市｜个人资金 " + ledger.Credits + "｜装备位置 " + (slot + 1), 23);
        if (Event.current.type == EventType.KeyDown)
        {
            if (Event.current.keyCode == KeyCode.LeftArrow)
                slot = (slot + 2) % 3;
            if (Event.current.keyCode == KeyCode.RightArrow)
                slot = (slot + 1) % 3;
        }

        for (int t = 0; t < DiceTableGame.Price.Count; t++)
        {
            int y = 180 + t * 75;
            Fill(new Rect(77, y - 4, 1100, 51), t % 2 == 0 ? (Color)PixelCasinoSkin.Ink : PixelCasinoSkin.Slate);
            PixelCasinoSkin.DrawDie(new Rect(94, y + 1, 36, 38), 3 + t % 3, t);
            Text(new Rect(148, y, 530, 45), Names[t] + "  " + DiceTableGame.Price[t] + " 筹码");
            if (Button(new Rect(710, y, 330, 42), ledger.OwnsDice(t) ? "装备到位置 " + (slot + 1) : "购买"))
            {
                if (ledger.OwnsDice(t))
                {
                    game.Equip(slot, t);
                    Save();
                }
                else
                    notice = ledger.BuyDice(t) ? "已购买，点击装备" : "资金不足";
            }
        }

        Text(new Rect(85, 580, 1100, 60), "左右键选择装备位置。Esc 返回赌桌。", 18);
    }

    Vector2 hoverPointer;
    void DrawTable()
    {
        var feltArt = PixelCasinoSkin.Art("SicBoFelt") ?? felt;
        if (feltArt)
            SpriteAt(feltArt, new Rect(35, 220, 1210, 420));
        else
            Fill(new Rect(35, 220, 1210, 420), new Color(.04f, .22f, .18f));
        for (int i = 0; i < 3; i++)
        {
            float x = 270 + i * 360;
            bool present = i < game.visitors;
            var portrait = new Rect(x - 55, 90, 110, 173);
            if (present && people != null && i < people.Length)
                CasinoCharacterArt.DrawPortrait(portrait, people[i]);
            if (present)
            {
                Fill(new Rect(x + 65, 110, 7, 85), new Color(.12f, .16f, .18f));
                Fill(new Rect(x + 65, 195 - 85 * Mathf.Clamp01(game.alert / 100), 7, 85 * Mathf.Clamp01(game.alert / 100)), new Color(.8f, .3f, .18f));
                Chips(x + 85, 245, game.cash[i]);
                Chips(x - 15, 315, game.stakes[i]);
                Text(new Rect(x - 55, 275, 120, 28), game.big[i] ? "大" : "小", 19);
            }

            if (game.betting && present && game.stakes[i] == 0 && game.cash[i] > 0)
            {
                var small = new Rect(x - 65, 270, 60, 44);
                var big = new Rect(x + 5, 270, 60, 44);
                Fill(small, new Color32(45, 74, 61, 255));
                Fill(big, new Color32(110, 67, 61, 255));
                Text(small, "小", 22);
                Text(big, "大", 22);
                if (CanInteract && Event.current.type == EventType.MouseDown && Event.current.button == 0 && (small.Contains(Event.current.mousePosition) || big.Contains(Event.current.mousePosition)))
                {
                    game.PlaceBet(i, big.Contains(Event.current.mousePosition));
                    Save();
                    Event.current.Use();
                }
            }

            if (portrait.Contains(Event.current.mousePosition))
            {
                Text(new Rect(x - 100, 65, 210, 28), i == 0 ? "内应" : i == 1 ? "赌客" : "新赌客", 18);
                var ev = Event.current;
                if (i == 0 && ev.type == EventType.MouseDown && ev.button == 0 && ev.clickCount == 2 && CanInteract)
                {
                    if (game.Signal())
                        Save();
                    ev.Use();
                }
            }
        }

        visual?.Draw(MiniatureArea, game, slot);

        var input = Event.current;
        if (CanInteract && HandleTableInput(input.type, input.mousePosition, input.button, input.keyCode))
            input.Use();
        DrawRoundStatus();
    }

    bool HandleTableInput(EventType type, Vector2 pointer, int button, KeyCode key)
    {
        if (type == EventType.MouseDown && button == 0 && !game.betting && visual.CupRect(MiniatureArea).Contains(pointer))
        {
            dragging = true;
            moving = false;
            dragOrigin = pointer;
            gesture.Begin(pointer.x);
            shakeTriggered = false;
            return true;
        }

        if (type == EventType.MouseDrag && dragging)
        {
            moving = (pointer - dragOrigin).sqrMagnitude > 16;
            lastMoveTime = Time.unscaledTime;
            cupOffset = Vector2.ClampMagnitude(pointer - dragOrigin, 120);
            bool shaken = gesture.Move(pointer.x);
            if (!game.rolled && !game.settled && !shakeTriggered && shaken)
            {
                shakeTriggered = game.Shake();
                if (shakeTriggered)
                {
                    Save();
                    notice = "松手开盅";
                }
            }

            return true;
        }

        if (type == EventType.MouseUp && button == 0 && dragging)
        {
            float dy = pointer.y - dragOrigin.y;
            bool reveal = shakeTriggered;
            CancelDrag();
            if (game.settled && dy > 45)
                BeginBetting();
            else if (game.rolled && !game.settled && dy < -45)
            {
                game.Settle();
                Commit();
            }
            else if (reveal && game.Roll())
            {
                notice = "";
                Save();
            }

            return true;
        }

        if (type == EventType.KeyDown)
        {
            if (key == KeyCode.LeftArrow)
            {
                slot = (slot + 2) % 3;
                return true;
            }

            if (key == KeyCode.RightArrow || key == KeyCode.Tab)
            {
                slot = (slot + 1) % 3;
                return true;
            }

            if (key == KeyCode.UpArrow || key == KeyCode.DownArrow)
            {
                int step = key == KeyCode.UpArrow ? 1 : -1;
                if (game.settled && step < 0)
                    BeginBetting();
                else if (game.rolled && game.equipment[slot] == 3)
                {
                    if (game.Nudge(slot, step))
                        Save();
                }
                else if (!game.rolled && game.equipment[slot] == 4)
                {
                    if (game.SetDigital(slot, Mathf.Clamp(game.dice[slot] + step, 1, 6)))
                        Save();
                }
                else if (game.rolled && step > 0)
                {
                    game.Settle();
                    Commit();
                }

                return true;
            }

            if (key == KeyCode.Space && game.rolled && !game.settled)
            {
                game.Settle();
                Commit();
                return true;
            }
        }

        if (type == EventType.MouseMove && !dragging && (pointer - hoverPointer).sqrMagnitude > 4)
        {
            hoverPointer = pointer;
            for (int i = 0; i < game.dice.Length; i++)
                if (DiceTableVisual.DieRect(MiniatureArea, i).Contains(pointer)) slot = i;
        }

        return false;
    }

    void DrawRoundStatus()
    {
        if (game.betting)
            Text(new Rect(450, 600, 450, 35), "点击各位赌客前的大／小区域下注", 18);
        if (!game.settled)
            Text(new Rect(618, 522, 250, 30), Names[game.equipment[slot]], 16);
        if (game.rolled)
            Text(new Rect(290, 325, 850, 32), "总点数 " + game.Total + "｜" + (game.Triple ? "豹子" : game.Total >= 11 ? "大" : "小") + "｜净收益 " + game.PreviewNet.ToString("+0;-0;0"), 21);
        else
        {
            string read = "";
            for (int i = 0; i < 3; i++)
                if (game.equipment[i] == 4)
                    read += "  " + (i + 1) + "号：" + game.dice[i];
            if (read.Length > 0)
                Text(new Rect(380, 600, 650, 30), "桌下接收器" + read, 17);
        }

        Text(new Rect(620, 580, 60, 40), game.settled ? "↓" : game.rolled ? "↑" : "↔", 30);
        if (game.settled && game.round > 0)
            Text(new Rect(200, 620, 1000, 40), "本轮赌场净收入 " + game.net.ToString("+0;-0;0") + (game.failed ? "｜核查：本轮无工资，警觉已降至 40" : "｜工资／分成已入账"), 20);
    }
}
