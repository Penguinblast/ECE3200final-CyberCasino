using UnityEngine;
using DealerPrototype;

internal sealed partial class DiceTerminal
{
    static readonly Rect ControllerArea=new Rect(938,501,306,168);
    static Rect ControllerDieRect(int i)=>new Rect(950+i*96,530,88,63);
    static readonly string[] DieLabels={"普通","重复面","配重","机械","数码"};
    static readonly string[] DieLabelsEn={"Normal","Repeated","Weighted","Mechanical","Digital"};
    string controlFeedback="";float controlFeedbackUntil;
    bool ControllerVisible => open&&!menu&&!shop&&!replacing&&!(game.ReceptionEnded&&Time.unscaledTime>=payoutUntil)&&!(ledger.Run.HasOffer&&Time.unscaledTime>=payoutUntil);
    internal int? ControllerPoint(int index){
        return game.KnownPoint(index);
    }
    internal string ControllerStatus {
        get {
            if(game.rolled||game.settled)return L("开盅已锁定 · 只能查看","Revealed — values locked");
            if(game.betting)return L("等待顾客下注 · 暂不可调点","Wait for bets — controls locked");
            int type=game.equipment[slot];
            if(type==3)return (ControllerPoint(slot).HasValue?L("↑ ↓ 调点 · 警觉 +","↑ ↓ adjust · suspicion +"):L("↑ ↓ 盲调 · 警觉 +","↑ ↓ blind adjust · suspicion +"))+(DiceTableGame.MechanicalAdjustExposure*game.SkillExposureMultiplier).ToString("0.#");
            if(type==4)return L("↑ ↓ 调点 · 每次警觉 +","↑ ↓ program · suspicion +")+(DiceTableGame.DigitalAdjustExposure*game.SkillExposureMultiplier).ToString("0.#");
            if(type==2)return ControllerPoint(slot).HasValue?L("偏向 6，不保证 · 不能调点","Favors 6, not guaranteed — read-only"):L("偏向 6，不保证 · 当前点数未知","Favors 6, not guaranteed — unknown");
            if(type==1)return L("只有 3 / 4 / 5 · 不能直接调点","Faces 3 / 4 / 5 — read-only");
            return L("普通骰 · 不能直接调点","Normal die — read-only");
        }
    }
    static void DieCaption(Rect area, string value, Color color, int size)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            font = CasinoLanguage.UiFont, alignment = TextAnchor.MiddleCenter,
            wordWrap = false, fontSize = size, normal = { textColor = color }
        };
        var content = new GUIContent(value);
        float width = style.CalcSize(content).x;
        if (width > area.width) style.fontSize = Mathf.Max(10, Mathf.FloorToInt(size * area.width / width));
        GUI.Label(area, content, style);
    }

    void DrawDiceController(){
        if(!ControllerVisible)return;
        PixelCasinoSkin.Frame(ControllerArea, PixelCasinoSkin.Slate);
        var brass = PixelCasinoSkin.Gold;
        for (int i = 0; i < 2; i++)
        {
            float x = ControllerArea.x + 12 + i * 276;
            Fill(new Rect(x,513,6,6), brass);
            Fill(new Rect(x,515,6,2), PixelCasinoSkin.Rule);
        }
        DieCaption(new Rect(958,505,266,23),L("骰  盅  读  数","DICE  REGISTER"),brass,15);
        for(int i=0;i<3;i++){
            var r=ControllerDieRect(i);
            int type = game.equipment[i];
            bool active = i == slot;
            Fill(r, active ? brass : PixelCasinoSkin.Rule);
            Fill(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),PixelCasinoSkin.Ink);
            var point = ControllerPoint(i);
            if (point.HasValue)
                PixelCasinoSkin.DrawDie(new Rect(r.center.x-17,r.y+5,34,35),point.Value,type);
            else
                DieCaption(new Rect(r.x,r.y+2,r.width,40),"?",PixelCasinoSkin.Muted,25);
            var strip = new Rect(r.x+2,r.yMax-21,r.width-4,19);
            Fill(strip,active ? brass : PixelCasinoSkin.Slate);
            DieCaption(strip, CasinoLanguage.Chinese ? DieLabels[type] : DieLabelsEn[type],
                active ? PixelCasinoSkin.TicketInk : PixelCasinoSkin.Muted,12);
        }
        DieCaption(new Rect(948,597,286,22),L("←  选骰  →","←  SELECT  →"), PixelCasinoSkin.Muted,13);
        Fill(new Rect(951,621,280,1),PixelCasinoSkin.Rule);
        bool feedback = Time.unscaledTime < controlFeedbackUntil;
        DieCaption(new Rect(947,625,288,34), feedback ? controlFeedback : ControllerStatus,
            feedback ? brass : PixelCasinoSkin.Paper,14);
        if(!game.rolled&&!game.settled&&!game.cupCovered){
            GuideCorners(visual.DieRect(slot,MiniatureArea),new Color(.94f,.77f,.4f,.7f));
        }
    }
    bool HandleControllerInput(EventType type,Vector2 pointer,int button,KeyCode key){
        if(!ControllerVisible)return false;
        if(type==EventType.MouseDown&&button==0&&ControllerArea.Contains(pointer)){
            for(int i=0;i<3;i++)if(ControllerDieRect(i).Contains(pointer))slot=i;
            return true; // This small panel is selectable; it never starts a cup drag underneath.
        }
        if(type!=EventType.KeyDown)return false;
        if(key==KeyCode.LeftArrow||key==KeyCode.RightArrow||key==KeyCode.Tab){slot=(slot+(key==KeyCode.LeftArrow?2:1))%3;controlFeedbackUntil=0;return true;}
        if((key!=KeyCode.UpArrow&&key!=KeyCode.DownArrow)||game.rolled||game.settled)return false;
        int direction = key == KeyCode.UpArrow ? 1 : -1;
        int die = slot, typeId = game.equipment[die];
        int? known = ControllerPoint(die);
        if (game.betting) controlFeedback = L("顾客押完后才能调整", "Controls unlock after all bets");
        else if (typeId < 3) controlFeedback = ControllerStatus;
        else if (known.HasValue && (known.Value + direction < 1 || known.Value + direction > 6))
            controlFeedback = L("已到点数边界", "At the face limit");
        else if (game.seconds <= 0)
            controlFeedback = L("本轮剩余时间不足", "Not enough round time");
        else
        {
            controlFeedbackUntil = 0;
            StartDiceSleight(typeId == 3 ? L("机械骰微调", "Mechanical adjustment") : L("数码骰调点", "Digital adjustment"),
                QtePattern.Tap, false, () => ApplyControllerAdjustment(die, typeId, direction));
            return true;
        }
        controlFeedbackUntil = Time.unscaledTime + 1.6f;
        return true;
    }
    bool ApplyControllerAdjustment(int die, int type, int direction)
    {
        if (game.equipment[die] != type) return false;
        float beforeAlert = game.alert;
        bool applied = type == 3 ? game.Nudge(die, direction, true) :
            game.SetDigital(die, ControllerPoint(die).GetValueOrDefault() + direction, true);
        if (!applied) return false;

        CasinoSfx.Play(type == 3 ? CasinoCue.Switch : CasinoCue.Mechanism, .6f);
        int? known = ControllerPoint(die);
        controlFeedback = (known.HasValue ? L("已调至 ", "Set to ") + known.Value + L(" 点", " face") :
            L("已执行盲调", "Blind adjustment applied")) +
            L(" · 警觉 +", " · Suspicion +") + (game.alert - beforeAlert).ToString("0.#");
        controlFeedbackUntil = Time.unscaledTime + 1.6f;
        return true;
    }
}
