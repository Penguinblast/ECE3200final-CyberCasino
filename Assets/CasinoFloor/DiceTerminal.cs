using UnityEngine;
using DealerPrototype;

internal sealed partial class DiceTerminal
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
    float lastMoveTime, resultVisibleUntil, revealWait;
    Vector2 dragOrigin, cupOffset;
    readonly DiceCupGesture gesture = new DiceCupGesture();
    bool shakeTriggered;
    bool replacing, timingSwap; int selectedReserve=-1; float replacementTime;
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

    internal void ContinueAfterReward(){if(game.ReceptionEnded){game.NewReception();BeginBetting();}}
    void Save() => ledger.CheckpointDice(game);
    internal void Open()
    {
        if (open)
            return;
        visual = new DiceTableVisual();
        OpenFeedbackAudio();
        open = true;
        shop = menu = help = replacing = false;
        notice = "";
        resultVisibleUntil = 0;
        ResetGuestFeedback();
        visual.Update(game,1f,false,Vector2.zero);
        if(game.ReceptionEnded){game.NewReception();BeginBetting();}
        else if (game.round == 0)
            BeginBetting();
    }

    internal void Close()
    {
        if (!open)
            return;
        open = false;
        CancelDrag();
        CloseFeedbackAudio();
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
        if (CanInteract && timingSwap) replacementTime += dt;
        if (CanInteract && !game.settled)
        {
            game.SkillExposureMultiplier = ledger.Run.ExposureMultiplier(skill: true);
            game.Tick(dt);
            if(game.rolled&&!game.settled){revealWait+=dt;if(revealWait>=1f)game.Settle();}
            if (game.settled) { replacing = false; Commit(); }
        }

        UpdateGuestFeedback(dt);
        visual.Update(game, dt, dragging && moving, cupOffset);
    }

    void Commit()
    {
        CancelDrag();
        notice = "";
        if (ledger.RecordDiceRound(game)) { StartPayout(); resultVisibleUntil = Time.unscaledTime + 3.5f; }
    }

    void BeginBetting()
    {
        if (game.BeginBetting())
        {
            notice = "";
            revealWait=0;ResetGuestFeedback(); Save();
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

        if (CasinoGear.Button(new Rect(1185, 18, 44, 44)))
            ToggleMenu();
        if (shop)
            DrawShop();
        else
            DrawTable();
        if (replacing && !menu && !shop) DrawReplacement();
        DrawActionGuide();
        if(game.ReceptionEnded && Time.unscaledTime>=payoutUntil && !ledger.Run.HasOffer && !menu && !shop)DrawReceptionEnd();
        if (menu)
            DrawMenu();
        if(menu || shop) Text(new Rect(40, 680, 1200, 30), notice, 15);
    }

    void DrawMenu()
    {
        Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, .85f));
        if(help){DrawRules();return;}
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

        if (Button(new Rect(405, 370, 470, 45), L("玩法介绍", "How to play")))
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
        int unit=amount>2000?100:5;
        int count=amount<=0?0:Mathf.CeilToInt(amount/(float)unit);
        int columns=Mathf.Max(1,Mathf.CeilToInt(count/12f));
        float width=Mathf.Clamp(70f/columns,4f,18f);
        for(int i=0;i<count;i++){
            int column=i/12,row=i%12;
            Fill(new Rect(x+column*width,y-row*3,width-1,4),i%2==0?new Color(.75f,.3f,.18f):new Color(.9f,.7f,.3f));
        }
        if(new Rect(x-8,y-45,85,60).Contains(Event.current.mousePosition))Text(new Rect(x-15,y-68,140,25),amount.ToString(),16);
    }

    void DrawShop()
    {
        Text(new Rect(80, 95, 1050, 45), (ledger.DiceTestKit?L("测试骰子套装｜", "Test dice kit | "):"黑市｜")+"个人资金 " + ledger.Credits + "｜装备位置 " + (slot + 1), 23);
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
            Text(new Rect(85, y, 530, 45), Names[t] + "  " + (ledger.DiceTestKit ? (t==0?L("普通骰不限量", "Standard dice unlimited"):L("可用库存 ", "Available stock ")+game.reserveStock[t]) : DiceTableGame.Price[t]+" 筹码"));
            if (Button(new Rect(710, y, 330, 42), ledger.OwnsDice(t) ? L("放入袖口位置 ", "Reserve slot ") + (slot + 1) : "购买"))
            {
                if (ledger.OwnsDice(t))
                {
                    notice=game.SelectReserve(slot,t)?L("已放入袖口", "Added to sleeve"):L("这一颗已在桌上或其他袖口，先换回库存", "This die is already on the table or in another sleeve slot");
                    Save();
                }
                else {bool bought=ledger.BuyDice(t);if(bought){game.reserveStock[t]++;Save();}notice=bought?"已购买，点击装备":"资金不足";}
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
        DrawGuests();
        if (visual != null)
        {
            if (Event.current.type == EventType.Repaint)
                visual.Render();
            GUI.DrawTexture(MiniatureArea, visual.Texture, ScaleMode.ScaleToFit, true);
        }

        var input = Event.current;
        if (CanInteract && HandleTableInput(input.type, input.mousePosition, input.button, input.keyCode))
            input.Use();
        DrawChipFlights();
    }

    bool HandleTableInput(EventType type, Vector2 pointer, int button, KeyCode key)
    {
        if(Time.unscaledTime<payoutUntil)return false;
        if (HandleSleeveInput(type,pointer,button,key)) return true;
        if (replacing) return false;
        if (type == EventType.MouseDown && button == 0 && !game.betting && visual.CupRect(MiniatureArea).Contains(pointer))
        {
            if (Time.unscaledTime < payoutUntil) return false;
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

}
