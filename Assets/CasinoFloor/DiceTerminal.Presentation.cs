using System.Collections.Generic;
using UnityEngine;
using DealerPrototype;

internal sealed partial class DiceTerminal
{
    AudioClip wagerSound,payoutSound; AudioSource feedbackAudio;
    internal void SetSounds(AudioClip wager,AudioClip payout){wagerSound=wager;payoutSound=payout;}
    void OpenFeedbackAudio(){if(!Application.isPlaying)return;feedbackAudio=new GameObject("Table feedback audio").AddComponent<AudioSource>();feedbackAudio.spatialBlend=0;feedbackAudio.volume=.5f;}
    void PlayFeedback(AudioClip clip){if(feedbackAudio&&clip)feedbackAudio.PlayOneShot(clip, CasinoAudioSettings.Effects);}
    void CloseFeedbackAudio(){if(feedbackAudio)Object.Destroy(feedbackAudio.gameObject);feedbackAudio=null;}
    readonly float[] displayedCash = new float[3], displayedAlert = new float[3], reactionUntil = new float[3];
    readonly int[] lastStake = new int[3], payoutStartCash = new int[3];
    readonly string[] speech = new string[3];
    readonly List<ChipFlight> flights = new List<ChipFlight>();
    float payoutUntil; int rulesPage;
    sealed class ChipFlight { internal Vector2 From,To; internal float Started,Delay; }
    static Vector2 GuestMoney(int i) => new Vector2(355+i*360,245);
    static Vector2 Wager(int i) => new Vector2(255+i*360,315);
    static readonly Vector2 HouseMoney = new Vector2(1130,465);
    bool CanSwap => game.seconds > 0 && !game.betting && !game.settled && !game.rolled && game.shakes==0 && !game.replacementUsed;

    void ResetGuestFeedback()
    {
        flights.Clear(); payoutUntil=0; replacing=false; selectedReserve=-1; qte.Reset();
        if(game.sleeve==null || game.sleeve.Length!=3)game.sleeve=new int[3];
        for(int i=0;i<3;i++){displayedCash[i]=game.cash[i];displayedAlert[i]=game.alert;lastStake[i]=game.stakes[i];speech[i]="";reactionUntil[i]=0;}
    }
    void Fly(Vector2 from,Vector2 to,int amount)
    {
        int count=Mathf.Clamp(Mathf.CeilToInt(amount/10f),3,10);
        for(int j=0;j<count;j++)flights.Add(new ChipFlight{From=from,To=to,Started=Time.unscaledTime,Delay=j*.035f});
    }
    void StartPayout()
    {
        payoutUntil=Time.unscaledTime+3.5f; PlayFeedback(payoutSound);
        for(int i=0;i<3;i++) {
            bool win=Won(i);payoutStartCash[i]=Mathf.RoundToInt(displayedCash[i]);
            if(game.left[i]){speech[i]=L("我先走了。","I am leaving.");reactionUntil[i]=payoutUntil;}
            if(game.failed){speech[i]=L("你袖子里是什么？","What is in your sleeve?");reactionUntil[i]=payoutUntil;}
            if(game.stakes[i]>0) {
                Fly(Wager(i),win?GuestMoney(i):HouseMoney,game.stakes[i]);
                if(win)Fly(HouseMoney,GuestMoney(i),game.stakes[i]);
                speech[i]=game.failed?L("怎么回事？","What's going on?"):CasinoGuestFeedback.Emotion(win,!win,true);
                reactionUntil[i]=payoutUntil;
            }
        }
    }
    bool Won(int i) => game.rolled && game.stakes[i]>0 && !game.Triple && game.big[i]==(game.Total>=11);
    void UpdateGuestFeedback(float dt)
    {
        if(menu||shop||ledger.Run.HasOffer)return;
        float blend=CasinoGuestFeedback.Blend(dt);
        for(int i=0;i<3;i++) {
            if(!game.settled&&lastStake[i]!=game.stakes[i]) {
                if(game.stakes[i]>lastStake[i]) {PlayFeedback(wagerSound);Fly(GuestMoney(i),Wager(i),game.stakes[i]);speech[i]=game.big[i]?L("这把押大！","Big this time!"):L("我押小。","I'll take Small.");reactionUntil[i]=Time.unscaledTime+1.5f;}
                lastStake[i]=game.stakes[i];
            }
            float target=game.cash[i];
            if(Time.unscaledTime<payoutUntil)target=Mathf.Lerp(payoutStartCash[i],game.cash[i],Mathf.Clamp01((Time.unscaledTime-(payoutUntil-3.5f)-.3f)/2.5f));
            displayedCash[i]=Mathf.Lerp(displayedCash[i],target,blend);
            displayedAlert[i]=Mathf.Lerp(displayedAlert[i],game.alert,blend);
        }
    }
    void DrawGuests()
    {
        for(int i=0;i<game.visitors;i++) {
            float x=270+i*360;bool win=game.settled&&game.rolled&&Won(i),lose=game.settled&&game.rolled&&game.stakes[i]>0&&!win;
            float y=CasinoGuestFeedback.PortraitY(win,lose,Time.unscaledTime<payoutUntil);
            float leaving=game.left[i]&&game.settled?Mathf.Clamp01((Time.unscaledTime-(payoutUntil-3.5f)-2f)/1.5f):0;
            var portrait=new Rect(x-55+leaving*65,90-y,110,173);
            var previous=GUI.color;GUI.color=CasinoGuestFeedback.Tint(false,lose);var faded=GUI.color;faded.a*=1-leaving;GUI.color=faded;
            if(people!=null&&i<people.Length)SpriteAt(people[i],portrait);
            GUI.color=previous;
            if(win) {Fill(new Rect(x-35,263,70,3),new Color(.9f,.72f,.3f));}
            Fill(new Rect(x+65,110,7,85),new Color(.12f,.16f,.18f));
            float height=85*Mathf.Clamp01(displayedAlert[i]/100f);
            Fill(new Rect(x+65,195-height,7,height),new Color(.8f,.3f,.18f));
            bool hoverMoney=new Rect(x+75,190,100,65).Contains(Event.current.mousePosition);
            Chips(x+85,hoverMoney?239:245,Mathf.RoundToInt(displayedCash[i]));
            if(!game.settled) {
                Chips(x-15,315,game.stakes[i]);
                if(game.stakes[i]>0)Text(new Rect(x-35,275,100,26),game.big[i]?"大":"小",17);
            }
            if(game.left[i]&&leaving>0){speech[i]=L("我先走了。","I am leaving.");reactionUntil[i]=payoutUntil;}
            if(Time.unscaledTime<reactionUntil[i])Text(new Rect(x-85,55,230,32),speech[i],18);
            if(portrait.Contains(Event.current.mousePosition)) {
                Text(new Rect(x-60,30,220,25),i==0?L("内应 · 同伴","Ally · Partner"):i==1?L("富翁 · 大胆 · 贪婪","Wealthy · Bold · Greedy"):L("新赌客 · 谨慎 · 守财","New guest · Cautious · Miser"),16);
                var ev=Event.current;
                if(ev.type==EventType.MouseDown&&ev.button==0&&ev.clickCount==2&&GUI.enabled&&CanInteract&&!replacing&&!qte.Active) {
                    if (game.betting && game.Encourage(i))
                    {
                        GuestSpeech(i, L("再多押一点！", "A little more!"));
                        Save();
                        ev.Use();
                    }
                    else if (i == 0 && game.CanSignal && StartDiceSleight(L("内应掩护", "Ally cover"),
                        QtePattern.Quick, false, () => {
                            if (!game.Signal(true)) return false;
                            GuestSpeech(0, L("我来吸引他们注意。", "I'll distract them."));
                            return true;
                        }))
                    {
                        ev.Use();
                    }
                }
            }
        }
        Chips(HouseMoney.x,HouseMoney.y,game.house);
    }
    void GuestSpeech(int guest, string line)
    {
        speech[guest] = line;
        reactionUntil[guest] = Time.unscaledTime + 1.5f;
    }

    void DrawChipFlights()
    {
        foreach(var chip in flights) {
            float t=(Time.unscaledTime-chip.Started-chip.Delay)/1.2f;
            if(t<0||t>1)continue;
            var point=CasinoGuestFeedback.Flight(chip.From,chip.To,t);
            Fill(new Rect(point.x,point.y,17,5),new Color(.88f,.65f,.25f));
            Fill(new Rect(point.x,point.y+3,17,3),new Color(.7f,.23f,.12f));
        }
        flights.RemoveAll(c=>Time.unscaledTime-c.Started-c.Delay>1.3f);
    }
    void DrawRules()
    {
        Fill(new Rect(230,85,820,570),new Color(.04f,.08f,.1f));
        Text(new Rect(265,100,750,40),L("玩法介绍","How to play"),26);
        string[] titles={L("基本玩法","Basics"),L("袖口换骰","Sleeve swap"),L("手法与风险","Tricks & risk")};
        for(int i=0;i<3;i++)if(Button(new Rect(265+i*240,150,225,35),titles[i]))rulesPage=i;
        string[] pages={
            L("你是赌场荷官，目标是让赌场获利，同时不暴露手法。\n\n顾客依次自行选择大／小和下注金额。双击尚未下注的顾客可劝注，方向和金额仍由顾客决定。\n\n三骰合计 4–10 为小、11–17 为大；豹子通杀大小。赢的顾客获得两倍下注，包含本金。赚得越多通常越敢下注；谨慎者连输三轮会离场，守财者连赢五轮才明显加码。\n\n顾客押完后，抓住骰盅左右摇，松手开盅。结果锁定并自动结算：筹码流向赢家或赌场，赢家欢呼，输家沮丧。\n\n结算动画结束后，下拉骰盅或按 ↓ 开始下一局。筹码数字只在悬停时显示；人物旁的条代表警觉。\n\n一局接待可包含多轮。赌场累计净赚 200、顾客离场或手法暴露才结束接待；升级奖励只在接待结束发放。", "You are the casino dealer. Earn money for the house without exposing your tricks.\n\nGuests choose their own Big / Small bets and stakes. Double-click a guest before they bet to encourage them.\n\nTotals 4–10 are Small; 11–17 are Big. Triples beat both. Winners receive 2x their stake, including principal.\n\nAfter all bets, grab the cup and shake sideways. Release to reveal. Results lock and settle automatically. Chips move to guests or house, with celebration or disappointment.\n\nAfter payout, pull the cup down or press Down for the next round. Hover over chips for numbers. Bars beside guests show suspicion.\n\nA reception spans multiple rolls. It ends at 200 net house profit, a guest departure or exposure. Upgrade rewards are awarded only at the end."),
            L("桌上开始摆着三颗骰子。等顾客全部押完、尚未开摇时，按 Q 展开袖口的三颗备用骰。\n\n① 点击一颗备用骰。\n② 点击桌上要替换的骰子，也可以按住备用骰拖到目标上松手。\n③ 依次按亮起的 J、K、L。每个键的圆环烧完前要按下。\n\n按错或超时会增加警觉，骰子保持原样。每轮可尝试一次，成功后桌上骰与袖口骰真正交换。\n\n成功后，桌上骰与袖口骰真正交换。再次按 Q 收手。右键备用骰可以轮换已购买类型，悬停可看名称；黑市装备会放进袖口。", "Three dice start on the table. After every guest has bet, but before shaking, press Q to extend three reserve dice.\n\n1. Click a reserve die.\n2. Click the table die to replace, or drag the reserve onto it and release.\n3. Press J, K and L in order before each ring burns out.\n\nA wrong key or timeout raises suspicion and leaves the dice in place. One attempt per round.\n\nThe dice exchange places on success. Q retracts the sleeve. Right-click a reserve to cycle owned types; hover for its name. Black-market equipment goes into the sleeve."),
            L("普通骰：正常六面。\n重复面骰：只有 3、4、5 三种点数。\n配重骰：更容易投出 6。\n机械骰：开盅前可多次微调，每次微调需完成两键操作，并增加警觉。\n数码骰：可传回点数；开盅前可多次设定，每次微调需完成两键操作，并增加警觉。\n普通、配重等暗骰显示「?」；机械骰不带传感器，起点未知时是盲调。测试套装也不会透视。\n\n← → 选择桌上骰位，↑ ↓ 操作机械／数码骰。开盅后所有点数固定，不可再改。\n\n押完后双击内应，通过两键操作可降低警觉；内应不能替别人改下注。\n\nEsc 或右上角齿轮暂停，语言、黑市和返回大厅都在设置里。", "Normal: standard six faces.\nRepeated faces: only 3, 4 and 5.\nWeighted: favors 6.\nMechanical: repeat adjustments before reveal; each requires a two-key sequence and raises suspicion.\nDigital: transmits readings; each adjustment requires a two-key sequence and raises suspicion.\nHidden non-telemetry dice show ?. Mechanical adjustments are blind unless their setting is known. Test kits do not reveal hidden values.\n\nLeft / Right selects a table die; Up / Down controls mechanical / digital dice. All values lock after reveal.\n\nAfter bets, double-click the ally and complete the two-key sequence to lower suspicion. The ally cannot rewrite guest bets.\n\nEsc or the top-right gear pauses. Language, black market and returning to the lobby are in settings.")};
        Text(new Rect(265,205,750,365),pages[rulesPage],17);
        if(Button(new Rect(825,600,180,35),L("返回设置","Back")))help=false;
    }
    void DrawReceptionEnd(){
        Fill(new Rect(410,270,460,155),new Color(.04f,.08f,.1f,.98f));
        Text(new Rect(440,292,400,40),game.failed?L("手法暴露，接待结束","Exposed — reception ended"):game.visitEnd=="departure"?L("顾客离场，接待结束","Guest left — reception ended"):L("目标完成","Goal reached"),22);
        if(Button(new Rect(500,355,280,42),L("返回大厅","Return to lobby")))back();
    }
    void DrawSleeveHand(){
        // Layered tapered cloth, cuff and palm; rounded fingers continue behind the dice.
        Fill(new Rect(0,561,92,122),new Color(.08f,.12f,.19f));
        Fill(new Rect(0,568,105,105),new Color(.14f,.21f,.3f));
        Fill(new Rect(12,570,82,5),new Color(.2f,.29f,.39f));
        Fill(new Rect(98,570,19,100),new Color(.85f,.79f,.65f));
        Fill(new Rect(102,574,5,92),new Color(.98f,.94f,.81f));
        Fill(new Rect(117,575,294,91),new Color(.56f,.36f,.26f));
        Fill(new Rect(120,572,291,87),new Color(.82f,.63f,.48f));
        Fill(new Rect(130,578,274,74),new Color(.91f,.72f,.56f));
        for(int i=0;i<4;i++){
            float y=578+i*20;float length=28-Mathf.Abs(i-1)*4;
            Fill(new Rect(401,y,length,17),new Color(.85f,.65f,.5f));
            Fill(new Rect(405,y+2,length-7,11),new Color(.94f,.76f,.6f));
        }
        Fill(new Rect(138,653,64,19),new Color(.82f,.6f,.44f));
        Fill(new Rect(145,650,53,14),new Color(.94f,.75f,.58f));
    }
    static Rect ReserveRect(int i) => new Rect(125+i*98,575,70,70);
    void DrawDieIcon(Rect r,int type,bool selected)
    {
        if(selected)Fill(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),new Color(.9f,.73f,.3f));
        Fill(r,new Color(.95f,.9f,.75f));
        int value=type==1?3:type==2?6:type==3?4:type==4?5:2;
        for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++) {
            bool pip=value==2?a==b&&a!=0:value==3?a==b:value==4?a!=0&&b!=0:value==5?(a!=0&&b!=0)||(a==0&&b==0):a!=0;
            if(pip)Fill(new Rect(r.center.x+a*r.width*.25f-3,r.center.y+b*r.height*.25f-3,6,6),type==3?new Color(.7f,.08f,.06f):new Color(.08f,.1f,.12f));
        }
    }
    void DrawReplacement()
    {
        // Visible sleeve, cuff, palm and three real selectable reserve dice.
        DrawSleeveHand();
        for(int i=0;i<3;i++){
            var rect=ReserveRect(i);DrawDieIcon(rect,game.sleeve[i],i==selectedReserve);
            if(rect.Contains(Event.current.mousePosition))Text(new Rect(100,530,550,30),Names[game.sleeve[i]],17);
        }
        if(selectedReserve>=0)for(int i=0;i<3;i++){
            var r=visual.DieRect(i,MiniatureArea);Fill(new Rect(r.x-3,r.y-3,r.width+6,3),new Color(.9f,.73f,.3f));
        }
    }

    bool HandleSleeveInput(EventType type, Vector2 pointer, int button, KeyCode key)
    {
        if (type == EventType.KeyDown && key == KeyCode.Q && CanSwap)
        {
            replacing = !replacing;
            selectedReserve = -1;
            CancelDrag();
            return true;
        }
        if (!replacing) return false;
        if(type==EventType.MouseDown || (type==EventType.MouseUp && button==0 && selectedReserve>=0)){
            for(int i=0;i<3;i++)if(ReserveRect(i).Contains(pointer)){
                if(type==EventType.MouseDown && button==1){for(int j=0;j<5;j++){int candidate=(game.sleeve[i]+1+j)%5;if(ledger.OwnsDice(candidate)&&game.SelectReserve(i,candidate))break;}Save();}
                else if(button==0)selectedReserve=i;
                return true;
            }
            if (button == 0 && selectedReserve >= 0)
                for (int i = 0; i < 3; i++)
                    if (visual.DieRect(i, MiniatureArea).Contains(pointer))
                    {
                        TrySwapDice(selectedReserve, i);
                        return true;
                    }
        }
        return false;
    }
}
