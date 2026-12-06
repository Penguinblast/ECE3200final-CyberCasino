using UnityEngine;
using DealerPrototype;

internal sealed class DiceTerminal
{
    internal const string AnchorId = "table.sicbo";
    internal const string PanelId = "dice";
    static readonly Rect MiniatureArea = new Rect(140, 255, 1000, 360);
    static readonly Color Background = new Color(.047f, .09f, .106f);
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
    bool replacing; int replacementType; float replacementTime;
    float ReplacementMarker => Mathf.PingPong(replacementTime * .85f, 1f);
    string L(string zh,string en) => CasinoLanguage.Chinese ? zh : en;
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
        shop = menu = help = replacing = false;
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
        if (CanInteract && replacing) replacementTime += dt;
        if (CanInteract && !game.settled)
        {
            game.SkillExposureMultiplier = ledger.Run.ExposureMultiplier(skill: true);
            game.Tick(dt);
            if (game.settled) { replacing = false; Commit(); }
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
        return GUI.Button(r, DiceText.T(text));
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
        Fill(new Rect(0, 81, 1280, 271), new Color(.078f, .14f, .16f));
        Text(new Rect(40, 22, 600, 40), (game.betting ? L("顾客正在下注", "Guests are betting") : game.settled ? "本轮结束" : game.seconds.ToString("F1") + " 秒") + "   警觉 " + game.alert.ToString("F0"), 22);
        if (CasinoGear.Button(new Rect(1185, 18, 44, 44)))
            ToggleMenu();
        if (shop)
            DrawShop();
        else
            DrawTable();
        if (replacing && !menu && !shop) DrawReplacement();
        if (menu)
            DrawMenu();
        Text(new Rect(40, 680, 1200, 30), notice, 15);
    }

    void DrawMenu()
    {
        Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, .85f));
        GUI.Box(new Rect(350, 130, 580, 500), "");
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
            Text(new Rect(365, 600, 550, 125), "拖骰盅来回摇，松手开盅。Q 打开袖口换骰，方向键选择，点击停针。双击顾客劝注。开盅前用方向键调整机械／数码骰。开盅后上推骰盅区域结算，再下拉开始下一局。双击内应配合。Esc 暂停。", 17);
    }

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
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
            Text(new Rect(85, y, 530, 45), Names[t] + "  " + DiceTableGame.Price[t] + " 筹码");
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
        if (felt)
            SpriteAt(felt, new Rect(35, 220, 1210, 420));
        else
            Fill(new Rect(35, 220, 1210, 420), new Color(.04f, .22f, .18f));
        for (int i = 0; i < 3; i++)
        {
            float x = 270 + i * 360;
            bool present = i < game.visitors;
            var portrait = new Rect(x - 55, 90, 110, 173);
            if (present && people != null && i < people.Length)
                SpriteAt(people[i], portrait);
            if (present)
            {
                Fill(new Rect(x + 65, 110, 7, 85), new Color(.12f, .16f, .18f));
                Fill(new Rect(x + 65, 195 - 85 * Mathf.Clamp01(game.alert / 100), 7, 85 * Mathf.Clamp01(game.alert / 100)), new Color(.8f, .3f, .18f));
                Chips(x + 85, 245, game.cash[i]);
                Chips(x - 15, 315, game.stakes[i]);
                Text(new Rect(x - 55, 275, 120, 28), game.stakes[i] > 0 ? (game.big[i] ? "大" : "小") : game.betting ? L("考虑中", "Thinking") : "", 19);
            }

            if (portrait.Contains(Event.current.mousePosition))
            {
                Text(new Rect(x - 100, 65, 210, 28), i == 0 ? "内应" : i == 1 ? "赌客" : "新赌客", 18);
                var ev = Event.current;
                if (ev.type == EventType.MouseDown && ev.button == 0 && ev.clickCount == 2 && CanInteract && !replacing)
                {
                    if (game.betting ? game.Encourage(i) : i == 0 && game.Signal())
                        Save();
                    ev.Use();
                }
            }
        }

        if (visual != null)
        {
            if (Event.current.type == EventType.Repaint)
                visual.Render();
            GUI.DrawTexture(MiniatureArea, visual.Texture, ScaleMode.ScaleToFit, true);
        }

        var input = Event.current;
        if (CanInteract && HandleTableInput(input.type, input.mousePosition, input.button, input.keyCode))
            input.Use();
        DrawRoundStatus();
    }

    bool HandleTableInput(EventType type, Vector2 pointer, int button, KeyCode key)
    {
        if (type == EventType.KeyDown && key == KeyCode.Q && !game.settled && !game.rolled && game.shakes == 0 && !game.replacementUsed) {
            replacing = !replacing; replacementTime = 0; replacementType = game.equipment[slot]; CancelDrag(); return true;
        }
        if (replacing) {
            if (type == EventType.KeyDown && (key == KeyCode.LeftArrow || key == KeyCode.RightArrow)) { slot = (slot + (key == KeyCode.LeftArrow ? 2 : 1)) % 3; return true; }
            if (type == EventType.KeyDown && (key == KeyCode.UpArrow || key == KeyCode.DownArrow)) {
                int step = key == KeyCode.UpArrow ? 1 : 4;
                for(int i=0;i<5;i++){replacementType=(replacementType+step)%5;if(ledger.OwnsDice(replacementType))break;} return true;
            }
            if ((type == EventType.MouseDown && button == 0) || (type == EventType.KeyDown && key == KeyCode.Space)) {
                if (ledger.OwnsDice(replacementType) && game.ReplaceDie(slot,replacementType,ReplacementMarker)) {
                    notice = game.failed ? L("换骰暴露，本轮核查，下注已退回", "Swap exposed: inspection, bets refunded") : L("换骰完成", "Die replaced");
                    if(game.settled) { Commit(); notice=L("换骰暴露，本轮核查，下注已退回", "Swap exposed: inspection, bets refunded"); } else Save();
                }
                replacing=false; return true;
            }
            return type == EventType.MouseDrag || type == EventType.MouseUp;
        }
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
            moving = !game.rolled && !game.settled && (pointer - dragOrigin).sqrMagnitude > 16;
            lastMoveTime = Time.unscaledTime;
            cupOffset = game.rolled || game.settled ? Vector2.zero : Vector2.ClampMagnitude(pointer - dragOrigin, 120);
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
                else if (!game.rolled && game.equipment[slot] == 3)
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
            if (pointer.y > 350 && pointer.y < 550)
                slot = Mathf.Clamp(Mathf.RoundToInt((pointer.x - 540) / 100), 0, 2);
        }

        return false;
    }

    void DrawReplacement()
    {
        Fill(new Rect(310,390,660,190),new Color(.02f,.04f,.05f,.98f));
        Text(new Rect(330,402,620,40),L("袖口换骰 · 位置 ","Sleeve swap · Slot ")+(slot+1)+"  "+Names[replacementType],20);
        var bar=new Rect(350,470,580,24);
        Fill(bar,new Color(.7f,.12f,.1f));
        Fill(new Rect(bar.x+bar.width*.18f,bar.y,bar.width*.64f,24),new Color(.9f,.5f,.1f));
        Fill(new Rect(bar.x+bar.width*.36f,bar.y,bar.width*.28f,24),new Color(.15f,.7f,.32f));
        Fill(new Rect(bar.x+ReplacementMarker*bar.width-3,bar.y-7,6,38),Color.white);
        Text(new Rect(330,520,620,50),L("← → 选位置   ↑ ↓ 选已购骰子   点击 / 空格停针\n绿：轻微风险  橙：警觉上升  红：立即暴露", "← → slot   ↑ ↓ owned die   Click / Space to stop\nGreen: low risk   Orange: alert   Red: exposed"),16);
    }

    void DrawRoundStatus()
    {
        if (game.betting)
            Text(new Rect(310, 600, 800, 35), L("顾客自主下注 · 双击顾客劝注 · Q 换骰", "Guests choose bets · Double-click to encourage · Q swap dice"), 18);
        if (!game.settled)
            Text(new Rect(470 + slot * 100, 560, 210, 30), Names[game.equipment[slot]], 16);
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
