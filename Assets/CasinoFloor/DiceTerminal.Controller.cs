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
    void DrawDiceController(){
        if(!ControllerVisible)return;
        Fill(ControllerArea,new Color(.025f,.055f,.065f,.96f));
        Fill(new Rect(938,501,306,2),new Color(.65f,.54f,.3f));
        Text(new Rect(950,506,285,23),L("桌下控制器 · 已知信息","Controller · Known information"),15);
        for(int i=0;i<3;i++){
            var r=ControllerDieRect(i);
            Fill(r,i==slot?new Color(.28f,.25f,.15f):new Color(.09f,.14f,.16f));
            if(i==slot)GuideCorners(r,new Color(.94f,.77f,.4f,.95f));
            string type=CasinoLanguage.Chinese?DieLabels[game.equipment[i]]:DieLabelsEn[game.equipment[i]];
            var small=new GUIStyle(GUI.skin.label){fontSize=12,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(r.x,r.y+2,r.width,19),(i+1)+" · "+type,small);
            var number=new GUIStyle(GUI.skin.label){fontSize=29,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
            var point=ControllerPoint(i);GUI.Label(new Rect(r.x,r.y+19,r.width,40),point.HasValue?point.Value.ToString():"?",number);
        }
        Text(new Rect(950,599,285,22),L("← → 选骰位 · 点击小窗也可选择","← → choose die · Or click its readout"),13);
        Text(new Rect(950,622,285,23),ControllerStatus,13);
        if(Time.unscaledTime<controlFeedbackUntil){
            var old=GUI.color;GUI.color=new Color(.98f,.75f,.35f);
            Text(new Rect(950,646,285,22),controlFeedback,13);GUI.color=old;
        }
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
