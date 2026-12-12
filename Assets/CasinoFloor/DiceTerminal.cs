using UnityEngine;
using DealerPrototype;

internal sealed partial class DiceTerminal
{
    internal const string AnchorId = "table.sicbo";
    internal bool HighAlert => game != null && game.alert >= 75;
    internal const string PanelId = "dice";
    static readonly Rect MiniatureArea = new Rect(250, 285, 760, 318);
    GUIStyle button;
    static readonly string[] Names = {"普通骰", "重复面骰 345345", "配重骰（偏向 6）", "机械骰", "数码骰"};
    readonly CasinoSession ledger;
    readonly System.Action back;
    readonly DiceTableGame game;
    readonly Sprite felt;
    readonly Sprite[] people;
    internal System.Action RulesRequested;
    internal System.Action SettingsRequested;
    bool open, shop;
    int slot;
    DiceTableVisual visual;
    bool dragging, moving, help, menu;
    float lastMoveTime, resultVisibleUntil, revealWait;
    Vector2 dragOrigin, cupOffset;
    readonly DiceCupGesture gesture = new DiceCupGesture();
    bool shakeTriggered;
    bool replacing;
    int selectedReserve = -1;
    readonly DealerQte qte = new DealerQte();
    string L(string zh,string en) => CasinoLanguage.Chinese ? zh : en;
    string notice = "";
    internal bool IsPaused => open && (menu || shop);
    internal bool IsShowingResult => open && Time.unscaledTime < resultVisibleUntil;
    bool CanInteract => !menu && !shop && !ledger.Run.HasOffer;

    internal void ToggleMenu()
    {
        menu = !menu;
        shop = help = false;
        notice = "";
        CancelDrag();
    }

    internal bool CloseShop()
    {
        if (!shop) return false;
        shop = false;
        notice = "";
        return true;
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
    internal void CheckpointForMenu() => Save();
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
        qte.Reset();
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
        if (CanInteract && !game.settled)
        {
            game.SkillExposureMultiplier = ledger.Run.ExposureMultiplier(skill: true);
            bool wasRolled = game.rolled;
            game.Tick(dt);
            if (!wasRolled && game.rolled) CasinoSfx.Play(CasinoCue.DiceRoll, .7f);
            if(game.rolled&&!game.settled){revealWait+=dt;if(revealWait>=1f)game.Settle();}
            if (game.settled) { qte.Interrupt(); replacing = false; Commit(); }
        }

        if (CanInteract) qte.Tick(dt);
        UpdateGuestFeedback(dt);
        visual.Update(game, dt, dragging && moving, cupOffset);
        visual.UpdateSleeve(game.sleeve, replacing && !menu && !shop);
    }

    void Commit()
    {
        CancelDrag();
        notice = "";
        if (game.failed) ledger.NoteInspection();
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
        if (button == null) button = PixelCasinoSkin.Button(20);
        return GUI.Button(r, DiceText.T(text), button);
    }

    void Text(Rect r, string text, int size = 20)
    {
        var style = new GUIStyle(GUI.skin.label)
        {font = CasinoLanguage.UiFont, fontSize = size, wordWrap = true, normal = { textColor = PixelCasinoSkin.Paper }};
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
        Fill(new Rect(0, 0, 1280, 76), new Color32(21, 21, 27, 176));
        Fill(new Rect(58, 76, 1164, 1), PixelCasinoSkin.Rule);
        if (!shop && !menu && Button(new Rect(996, 26, 116, 34), L("规则  F1", "Rules  F1")))
            RulesRequested?.Invoke();
        if (CasinoGear.Button(new Rect(1178, 18, 44, 44)))
        {
            if (menu || shop || SettingsRequested == null) ToggleMenu();
            else SettingsRequested.Invoke();
        }
        if (shop)
        {
            DrawShop();
            if (Button(new Rect(823, 18, 176, 44), "返回赌桌")) CloseShop();
            Text(new Rect(80, 635, 1090, 45), notice, 17);
            return;
        }

        bool tableEnabled = GUI.enabled;
        GUI.enabled = tableEnabled && !menu;
        DrawTable();
        if (replacing && !menu) DrawReplacement();
        if (!menu)
        {
            DrawDiceController();
            DrawActionGuide();
            DealerQteArt.Draw(new Rect(445, 455, 390, 145), qte);
            if (game.ReceptionEnded && Time.unscaledTime >= payoutUntil && !ledger.Run.HasOffer) DrawReceptionEnd();
        }
        GUI.enabled = tableEnabled;
        if (menu) DrawMenu();
    }

    void DrawMenu()
    {
        Fill(new Rect(0, 0, 1280, 720), new Color(0, 0, 0, .85f));
        if(help){DrawRules();return;}
        PixelCasinoSkin.Frame(new Rect(350, 130, 580, 478), PixelCasinoSkin.Slate);
        var heading = new GUIStyle(PixelCasinoSkin.Button(26)) { alignment = TextAnchor.MiddleLeft };
        heading.normal.background = null;
        GUI.Label(new Rect(390, 177, 500, 46), L("已暂停", "Paused"), heading);
        if (Button(new Rect(405, 250, 470, 45), "继续"))
            ToggleMenu();
        if (Button(new Rect(405, 310, 470, 45), "黑市 / 装备"))
        {
            menu = false;
            shop = true;
            notice = "";
            return;
        }

        if (Button(new Rect(405, 370, 470, 45), L("玩法介绍", "How to play")))
            help = true;
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && (game.settled || game.betting);
        if (Button(new Rect(405, 490, 470, 45), "更换骰盅：" + (game.cupStyle == 0 ? "皮革盅" : "铜色盅")))
        {
            game.cupStyle = 1 - game.cupStyle;
            Save();
        }
        GUI.enabled = previousEnabled;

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

    void Chips(float x, float y, int amount, bool wallet = false)
    {
        bool hovered = new Rect(x - 8, y - 47, 85, 62).Contains(Event.current.mousePosition);
        var position = new Vector2(x, y - (wallet && hovered ? 6 : 0));
        if (wallet) CasinoChipStack.DrawWallet(position, amount);
        else CasinoChipStack.Draw(position, amount, .75f);
        if (hovered) Text(new Rect(x - 15, y - 68, 140, 25), amount.ToString(), 16);
    }

    void DrawShop()
    {
        PixelCasinoSkin.Frame(new Rect(54, 85, 1168, 542), PixelCasinoSkin.Slate);
        Text(new Rect(80, 95, 1050, 45), (ledger.DiceTestKit?L("备用骰｜", "Reserve dice | "):"黑市｜")+"个人资金 " + ledger.Credits + "｜装备位置 " + (slot + 1), 23);
        if (GUI.enabled && Event.current.type == EventType.KeyDown)
        {
            if (Event.current.keyCode == KeyCode.LeftArrow || Event.current.keyCode == KeyCode.RightArrow)
            {
                slot = (slot + (Event.current.keyCode == KeyCode.LeftArrow ? 2 : 1)) % 3;
                Event.current.Use();
            }
        }

        for (int t = 0; t < DiceTableGame.Price.Count; t++)
        {
            int y = 180 + t * 75;
            Fill(new Rect(77, y - 4, 1100, 51), t % 2 == 0 ? (Color)PixelCasinoSkin.Ink : (Color)PixelCasinoSkin.Slate);
            PixelCasinoSkin.DrawDie(new Rect(94, y + 1, 36, 38), 3 + t % 3, t);
            Text(new Rect(148, y, 530, 45), Names[t] + "  " + (ledger.DiceTestKit ? (t==0?L("普通骰不限量", "Standard dice unlimited"):L("可用库存 ", "Available stock ")+game.reserveStock[t]) : DiceTableGame.Price[t]+" 筹码"));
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

    void DrawTable()
    {
        if (!PixelCasinoSkin.DrawTableFelt(CasinoTableLayout.Felt))
        {
            if (felt) SpriteAt(felt, CasinoTableLayout.Felt);
            else Fill(CasinoTableLayout.Felt, new Color(.04f, .22f, .18f));
        }
        DrawGuests();
        if (visual != null)
        {
            if (Event.current.type == EventType.Repaint)
                visual.Render();
            GUI.DrawTexture(MiniatureArea, visual.Texture, ScaleMode.ScaleToFit, true);
        }

        var input = Event.current;
        if (GUI.enabled && CanInteract && HandleTableInput(input.type, input.mousePosition, input.button, input.keyCode))
            input.Use();
        DrawChipFlights();
    }

    bool HandleTableInput(EventType type, Vector2 pointer, int button, KeyCode key)
    {
        if(Time.unscaledTime<payoutUntil)return false;
        if (qte.Active) return false;
        if (HandleSleeveInput(type,pointer,button,key)) return true;
        if (replacing) return false;
        if(HandleControllerInput(type,pointer,button,key))return true;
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
                CasinoSfx.Play(CasinoCue.DiceRoll, .7f);
                notice = "";
                Save();
            }

            return true;
        }

        if (type == EventType.KeyDown)
        {
            if(key==KeyCode.DownArrow&&game.settled){BeginBetting();return true;}
            if(key==KeyCode.UpArrow&&game.rolled&&!game.settled){game.Settle();Commit();return true;}

            if (key == KeyCode.Space && game.rolled && !game.settled)
            {
                game.Settle();
                Commit();
                return true;
            }
        }


        return false;
    }

}
