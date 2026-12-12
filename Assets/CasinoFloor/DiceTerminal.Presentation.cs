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
    static Rect GuestPortrait(int seat)
    {
        var portrait = CasinoTableLayout.Portrait;
        portrait.position += CasinoTableLayout.SeatOrigin(seat);
        return portrait;
    }
    static Vector2 GuestMoney(int seat) => CasinoTableLayout.SeatOrigin(seat) +
        new Vector2(CasinoTableLayout.MoneyX, CasinoTableLayout.MoneyY + CasinoChipStack.ChipRect(0).y);
    static Vector2 Wager(int seat) => new Vector2(GuestPortrait(seat).center.x - 11, 324);
    static readonly Vector2 HouseMoney = new Vector2(984,448);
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
        for(int i=0;i<DiceTableGame.SeatCount;i++) {
            bool waiting = i >= game.visitors;
            var portrait = GuestPortrait(i);
            float x=portrait.center.x;bool win=game.settled&&game.rolled&&Won(i),lose=game.settled&&game.rolled&&game.stakes[i]>0&&!win;
            float y=CasinoGuestFeedback.PortraitY(win,lose,Time.unscaledTime<payoutUntil);
            float leaving=game.left[i]&&game.settled?Mathf.Clamp01((Time.unscaledTime-(payoutUntil-3.5f)-2f)/1.5f):0;
            portrait.position += new Vector2(leaving * 65, -y);
            var previous=GUI.color;GUI.color=CasinoGuestFeedback.Tint(false,lose);var faded=GUI.color;faded.a*=1-leaving;GUI.color=faded;
            string patron = i == 0 ? ledger.SeatName(AnchorId) : null;
            var guest = patron != null ? CasinoCharacterArt.SpriteFor(ledger.SeatLook) :
                people != null && i < people.Length ? people[i] : null;
            CasinoCharacterArt.DrawPortrait(portrait, guest);
            GUI.color=previous;
            if (waiting)
            {
                if (portrait.Contains(Event.current.mousePosition))
                    Text(new Rect(x - 92, 69, 184, 23), L("下一轮入桌", "Joins next round"), 16);
                continue;
            }
            if (i == 0 && ledger.Tracks(AnchorId) && portrait.Contains(Event.current.mousePosition))
                Text(new Rect(x - 120, 68, 240, 26), ledger.TrackedLabel, 18);
            if(win) Fill(new Rect(x-34,233,68,3),PixelCasinoSkin.Gold);
            var alert = CasinoTableLayout.Alertness;
            alert.position += CasinoTableLayout.SeatOrigin(i);
            Fill(alert, PixelCasinoSkin.Rule);
            float height=(alert.height-2)*Mathf.Clamp01(displayedAlert[i]/100f);
            Fill(new Rect(alert.x+1,alert.yMax-height-1,alert.width-2,height),PixelCasinoSkin.Alert);
            var money = GuestMoney(i);
            Chips(money.x,money.y,Mathf.RoundToInt(displayedCash[i]), wallet: true);
            if(!game.settled) {
                var wager = Wager(i);
                Chips(wager.x,wager.y,game.stakes[i]);
                if(game.stakes[i]>0)Text(new Rect(x-37,277,74,24),game.big[i]?L("大","Big"):L("小","Small"),16);
            }
            if(game.left[i]&&leaving>0){speech[i]=L("我先走了。","I am leaving.");reactionUntil[i]=payoutUntil;}
            if(Time.unscaledTime<reactionUntil[i])Text(new Rect(x-115,65,230,24),speech[i],17);
            if(i==0) Text(new Rect(x-120,146,64,23),L("内应","Ally"),15);
            if(portrait.Contains(Event.current.mousePosition)) {
                Text(new Rect(x-115,241,230,24),i==0?L("内应 · 同伴","Ally · Partner"):i==1?L("富翁 · 大胆 · 贪婪","Wealthy · Bold · Greedy"):L("新赌客 · 谨慎 · 守财","New guest · Cautious · Miser"),15);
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
                            CasinoSfx.Play(CasinoCue.ChipTap, .5f);
                            GuestSpeech(0, L("我来吸引他们注意。", "I'll distract them."));
                            return true;
                        }))
                    {
                        ev.Use();
                    }
                }
            }
        }
        Chips(HouseMoney.x,HouseMoney.y,game.house, wallet: true);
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
            CasinoChipStack.DrawChip(new Rect(point.x, point.y, 23, 14), 10);
        }
        flights.RemoveAll(c=>Time.unscaledTime-c.Started-c.Delay>1.3f);
    }
    void DrawRules()
    {
        PixelCasinoSkin.Frame(new Rect(230, 85, 820, 570), PixelCasinoSkin.Slate);
        Text(new Rect(265,100,750,40),L("玩法介绍","How to play"),26);
        string[] titles={L("基本玩法","Basics"),L("袖口换骰","Sleeve swap"),L("手法与风险","Tricks & risk")};
        for(int i=0;i<3;i++)if(Button(new Rect(265+i*240,150,225,35),titles[i]))rulesPage=i;
        string[] pages={
            L("顾客自行下注。双击尚未下注的顾客可劝注。\n\n三骰合计 4–10 为小，11–17 为大，豹子通杀大小。押中派两倍筹码，包含本金。\n\n押完后，抓住骰盅左右摇，松手开盅并自动派彩。派彩结束后，下拉骰盅或按 ↓ 开始下一轮。\n\n悬停筹码可看金额，人物旁边的条代表警觉。\n\n赌场累计净赚 200、顾客离场或手法暴露时，本次接待结束。", "Guests place their own bets. Double-click a guest before they bet to encourage them.\n\n4–10 is Small and 11–17 is Big. Triples beat both. Wins pay twice the stake, including principal.\n\nAfter bets, grab the cup and shake sideways. Release to reveal and pay out. Then pull the cup down or press Down for another round.\n\nHover over chips for the amount. Bars beside guests show suspicion.\n\nThe session ends at 200 net house profit, a guest departure or exposure."),
            L("桌上开始摆着三颗骰子。等顾客全部押完、尚未开摇时，按 Q 展开袖口的三颗备用骰。\n\n① 点击一颗备用骰。\n② 点击桌上要替换的骰子，也可以按住备用骰拖到目标上松手。\n③ 依次按亮起的 J、K、L。每个键的圆环烧完前要按下。\n\n按错或超时会增加警觉，骰子保持原样。每轮可尝试一次，成功后桌上骰与袖口骰真正交换。\n\n再次按 Q 收手。右键备用骰可以轮换已购买类型，悬停可看名称；黑市装备会放进袖口。", "Three dice start on the table. After every guest has bet, but before shaking, press Q to extend three reserve dice.\n\n1. Click a reserve die.\n2. Click the table die to replace, or drag the reserve onto it and release.\n3. Press J, K and L in order before each ring burns out.\n\nA wrong key or timeout raises suspicion and leaves the dice in place. One attempt per round.\n\nThe dice exchange places on success. Q retracts the sleeve. Right-click a reserve to cycle owned types; hover for its name. Black-market equipment goes into the sleeve."),
            L("普通骰：正常六面。\n重复面骰：只有 3、4、5 三种点数。\n配重骰：更容易投出 6。\n机械骰：开盅前可多次微调，每次微调需完成两键操作，并增加警觉。\n数码骰：可传回点数；开盅前可多次设定，每次微调需完成两键操作，并增加警觉。\n普通、配重等暗骰显示「?」；机械骰不带传感器，起点未知时是盲调。\n\n← → 选择桌上骰位，↑ ↓ 操作机械／数码骰。开盅后所有点数固定，不可再改。\n\n押完后双击内应，通过两键操作可降低警觉；内应不能替别人改下注。\n\nEsc 或右上角齿轮暂停，语言、黑市和返回大厅都在设置里。", "Normal: standard six faces.\nRepeated faces: only 3, 4 and 5.\nWeighted: favors 6.\nMechanical: repeat adjustments before reveal; each requires a two-key sequence and raises suspicion.\nDigital: transmits readings; each adjustment requires a two-key sequence and raises suspicion.\nHidden non-telemetry dice show ?. Mechanical adjustments are blind unless their setting is known.\n\nLeft / Right selects a table die; Up / Down controls mechanical / digital dice. All values lock after reveal.\n\nAfter bets, double-click the ally and complete the two-key sequence to lower suspicion. The ally cannot rewrite guest bets.\n\nEsc or the top-right gear pauses. Language, black market and returning to the lobby are in settings.")};
        Text(new Rect(265,205,750,365),pages[rulesPage],19);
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
