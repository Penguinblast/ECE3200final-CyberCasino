using UnityEngine;

internal sealed partial class DiceTerminal
{
    internal enum GuideStep { Hidden, Betting, Ready, ChooseReserve, ChooseTarget, Technique, Shake, Release, Reveal, Payout, NextRound }
    internal GuideStep CurrentGuideStep {
        get {
            if(!open || menu || shop)return GuideStep.Hidden;
            if(Time.unscaledTime<payoutUntil)return GuideStep.Payout;
            if(ledger.Run.HasOffer || game.ReceptionEnded)return GuideStep.Hidden;
            if(game.settled)return GuideStep.NextRound;
            if(game.betting)return GuideStep.Betting;
            if(game.rolled)return GuideStep.Reveal;
            if(qte.Active)return GuideStep.Technique;
            if(replacing)return selectedReserve<0?GuideStep.ChooseReserve:GuideStep.ChooseTarget;
            if(dragging)return shakeTriggered?GuideStep.Release:GuideStep.Shake;
            return GuideStep.Ready;
        }
    }
    internal string CurrentActionHint {
        get {
            switch(CurrentGuideStep){
                case GuideStep.Betting:return L("顾客正在下注，稍等片刻 · 可双击顾客劝注", "Guests are betting — wait a moment · Double-click to encourage");
                case GuideStep.Ready:return CanSwap ? L("拖住骰盅左右摇动 · Q 可换骰", "Drag the cup left and right · Q to swap dice (optional)") : L("拖住骰盅左右摇动", "Drag the cup left and right");
                case GuideStep.ChooseReserve:return L("点击一颗袖口骰子 · Q 收手", "Click a sleeve die · Q to retract");
                case GuideStep.ChooseTarget:return L("点击桌上要替换的骰子，也可以拖过去 · Q 收手", "Click a table die to replace, or drag onto it · Q to retract");
                case GuideStep.Technique:return L("在圆环烧完前按下亮起的键", "Press each highlighted key before its ring runs out");
                case GuideStep.Shake:return L("按住鼠标，带着骰盅左右摇动  ← →", "Keep holding the mouse and shake the cup  ← →");
                case GuideStep.Release:return L("摇好了，松开鼠标开盅", "Ready — release the mouse to reveal");
                case GuideStep.Reveal:return L("正在开盅，即将自动派彩", "Revealing — payout follows automatically");
                case GuideStep.Payout:return L("筹码结算中，稍等片刻", "Paying out chips — wait a moment");
                case GuideStep.NextRound:return L("下拉骰盅，继续下一轮 · 或按 ↓", "Pull the cup down for the next roll · Or press ↓");
                default:return "";
            }
        }
    }
    void DrawActionGuide(){
        GuideStep step=CurrentGuideStep;
        if(step==GuideStep.Hidden)return;
        float pulse=.55f+.3f*Mathf.Sin(Time.unscaledTime*4f);
        var gold=new Color(.94f,.77f,.4f,pulse);
        if(step==GuideStep.Betting){
            for(int i=0;i<game.visitors;i++)if(!game.left[i]&&game.cash[i]>0&&game.stakes[i]==0){GuideCorners(new Rect(GuestCenter(i)-55,90,110,173),gold);break;}
        }else if(step==GuideStep.ChooseReserve){
            for(int i=0;i<3;i++)GuideCorners(ReserveRect(i),gold);
        }else if(step==GuideStep.ChooseTarget){
            GuideCorners(ReserveRect(selectedReserve),gold);
            for(int i=0;i<3;i++)GuideCorners(visual.DieRect(i,MiniatureArea),gold);

        }else if(step==GuideStep.Ready||step==GuideStep.Shake||step==GuideStep.Release||step==GuideStep.NextRound){
            GuideCorners(visual.CupRect(MiniatureArea),gold);
            if(step==GuideStep.Ready||step==GuideStep.Shake){
                var r=visual.CupRect(MiniatureArea);
                var style=new GUIStyle(GUI.skin.label){fontSize=26,alignment=TextAnchor.MiddleCenter};
                var prior=GUI.color;GUI.color=gold;
                GUI.Label(new Rect(r.center.x-65+Mathf.Sin(Time.unscaledTime*3f)*9,r.yMax+5,130,30),"←   →",style);GUI.color=prior;
            }
        }
        // One contextual line. It never captures clicks or changes input state.
        PixelCasinoSkin.Frame(new Rect(226, 670, 828, 40), PixelCasinoSkin.Slate);
        var label = new GUIStyle(GUI.skin.label)
        {
            fontSize = 21, alignment = TextAnchor.MiddleCenter, wordWrap = false,
            normal = { textColor = PixelCasinoSkin.Paper }
        };
        GUI.Label(new Rect(236, 672, 808, 35), CurrentActionHint, label);
    }
    static void GuideCorners(Rect rect,Color color){
        const float gap=5,size=12,line=2;
        rect=new Rect(rect.x-gap,rect.y-gap,rect.width+2*gap,rect.height+2*gap);
        foreach(float x in new[]{rect.x,rect.xMax-size})foreach(float y in new[]{rect.y,rect.yMax-size}){
            Fill(new Rect(x,y==rect.y?y:y+size-line,size,line),color);
            Fill(new Rect(x==rect.x?x:x+size-line,y,line,size),color);
        }
    }
}
