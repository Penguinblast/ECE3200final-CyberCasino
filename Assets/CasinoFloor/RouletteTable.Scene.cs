using static CasinoLanguage;
using System;using System.Linq;using System.Collections.Generic;using CyberCasino.GuestBehavior;using UnityEngine;
internal sealed partial class RouletteTable {
 readonly RouletteWheelDisplay tableDial=new RouletteWheelDisplay();
 Sprite tableFelt;Sprite[] portraits;AudioClip wagerClip,payoutClip;AudioSource tableAudio;
 bool menu,showRules,showGuestDetails,ballSleeve,ballChanged,tiltChanged,receptionEnded;int ballKind,sector;bool tilted;
 float betWait=1.8f,payoutUntil,pauseStarted;int rulePage;long tableBank=10000;
 readonly float[] cashShown=new float[2],alertShown=new float[2],speechUntil=new float[2];
 readonly int[] betAmounts=new int[2];readonly string[] betOptions=new string[2],speech=new string[2];
 readonly List<WheelChipFlight> chipFlights=new List<WheelChipFlight>();
 sealed class WheelChipFlight {internal Vector2 From,To;internal float Started,Delay;}
 string L(string zh,string en)=>Chinese?zh:en;
 internal bool IsPaused=>game!=null&&menu;
 internal void SetSceneAssets(Sprite felt,Sprite[] people,AudioClip wager,AudioClip payout){tableFelt=felt;portraits=people;wagerClip=wager;payoutClip=payout;}
 internal void ToggleMenu(){if(game==null)return;if(!menu)pauseStarted=Time.unscaledTime;else{float pause=Time.unscaledTime-pauseStarted;if(payoutUntil>0)payoutUntil+=pause;if(resultVisibleUntil>0)resultVisibleUntil+=pause;for(int i=0;i<2;i++)speechUntil[i]+=pause;foreach(var chip in chipFlights)chip.Started+=pause;}menu=!menu;showRules=false;CancelSpinPress();}
 void ResetTablePresentation(){
  CloseTableAudio();menu=showRules=showGuestDetails=ballSleeve=false;ballKind=sector=0;tilted=receptionEnded=false;tableBank=10000;
  if(Application.isPlaying){tableAudio=new GameObject("Roulette table feedback").AddComponent<AudioSource>();tableAudio.spatialBlend=0;tableAudio.volume=.5f;}
  ResetSpinPresentation();
 }
 void ResetSpinPresentation(){
  trimUsed=false;
  betWait=1.8f;payoutUntil=0;ballChanged=tiltChanged=false;ballSleeve=false;chipFlights.Clear();Array.Clear(betAmounts,0,2);
  for(int i=0;i<2;i++){betOptions[i]=speech[i]="";speechUntil[i]=0;if(game!=null){cashShown[i]=game.Snapshot.Guests[i].Chips;alertShown[i]=(float)game.Snapshot.Guests[i].Alertness;}}
 }
 void CloseTableAudio(){if(tableAudio)UnityEngine.Object.Destroy(tableAudio.gameObject);tableAudio=null;}
 void TableSound(AudioClip clip){if(tableAudio&&clip)tableAudio.PlayOneShot(clip);}
 static Vector2 GuestCoins(int i)=>new Vector2(665+i*232,245);
 static readonly Vector2 HouseCoins=new Vector2(915,377);
 static Vector2 BetPlace(string option,int seat){int zone=option==RouletteGame.Red?0:option==RouletteGame.Black?1:option==RouletteGame.Gray?2:option==RouletteGame.Zero?3:4;return new Vector2(550+zone*85+seat*24,439);}
 void FlyChips(Vector2 from,Vector2 to,int amount){for(int j=0;j<Mathf.Clamp(Mathf.CeilToInt(amount/10f),3,10);j++)chipFlights.Add(new WheelChipFlight{From=from,To=to,Started=Time.unscaledTime,Delay=j*.035f});}
 void TickTablePresentation(float dt){
  if(game==null||menu||HasInspection)return;
  if(game.CanConfirmBet&&!session.Run.HasOffer){betWait-=dt;if(betWait<=0){game.ConfirmNextBet();betWait=1.4f;}}
  foreach(var bet in game.ConfirmedBets){int i=game.Snapshot.Guests.ToList().FindIndex(g=>g.Id==bet.Guest.Id);if(i<0||i>1||betAmounts[i]==bet.Amount)continue;
   betAmounts[i]=bet.Amount;betOptions[i]=bet.OptionId;FlyChips(GuestCoins(i),BetPlace(bet.OptionId,i),bet.Amount);TableSound(wagerClip);
   speech[i]=L("我押", "I bet ")+OptionName(bet.OptionId);speechUntil[i]=Time.unscaledTime+1.5f;
  }
  float blend=CasinoGuestFeedback.Blend(dt);
  for(int i=0;i<2;i++){
   var guest=game.Snapshot.Guests[i];float target=guest.Chips-(game.BetweenSpins?0:betAmounts[i]);
   cashShown[i]=Mathf.Lerp(cashShown[i],target,blend);alertShown[i]=Mathf.Lerp(alertShown[i],(float)guest.Alertness,blend);
  }
 }
 void BeginTablePayout(int houseNet){
  receptionEnded=game.Snapshot.Guests.Any(g=>g.HasLeft)||session.Run.HasOffer;
  payoutUntil=Time.unscaledTime+3.5f;tableBank+=houseNet;TableSound(payoutClip);
  foreach(var result in game.LastSettlements){int i=game.Snapshot.Guests.ToList().FindIndex(g=>g.Id==result.GuestId);if(i<0||i>1)continue;bool win=result.ChipDelta>=0;
   FlyChips(BetPlace(betOptions[i],i),win?GuestCoins(i):HouseCoins,betAmounts[i]);
   if(win&&result.ChipDelta>0)FlyChips(HouseCoins,GuestCoins(i),result.ChipDelta);
   speech[i]=CasinoGuestFeedback.Emotion(win,!win,true);speechUntil[i]=payoutUntil;
  }
 }
 void DrawSprite(Sprite sprite,Rect rect){if(!sprite)return;var uv=sprite.textureRect;GUI.DrawTextureWithTexCoords(rect,sprite.texture,new Rect(uv.x/sprite.texture.width,uv.y/sprite.texture.height,uv.width/sprite.texture.width,uv.height/sprite.texture.height),true);}
 void TableText(Rect rect,string text,int size=15){var style=new GUIStyle(body){fontSize=size,alignment=TextAnchor.MiddleCenter};GUI.Label(rect,text,style);}
 void TableChips(Vector2 at,int amount){
  int unit=amount>2000?100:5,count=amount<=0?0:Mathf.CeilToInt(amount/(float)unit);float width=Mathf.Clamp(68f/Mathf.Max(1,Mathf.CeilToInt(count/12f)),3,16);
  for(int j=0;j<count;j++)CasinoFeedOverlay.Fill(new Rect(at.x+j/12*width,at.y-j%12*3,width-1,4),j%2==0?new Color(.75f,.3f,.18f):new Color(.9f,.7f,.3f));
  if(new Rect(at.x-5,at.y-43,80,55).Contains(Event.current.mousePosition))TableText(new Rect(at.x-15,at.y-70,120,24),amount.ToString(),15);
 }
 void DrawTableScene(float height){
  if(tableFelt)DrawSprite(tableFelt,new Rect(523,190,457,312));else CasinoFeedOverlay.Fill(new Rect(523,190,457,312),new Color(.04f,.22f,.18f));
  var details = new Rect(730, 8, 245, 30);
  if (GUI.Button(details, showGuestDetails ? L("收起赌客资料", "Hide guest details") : L("查看赌客资料", "Guest details"), button))
   showGuestDetails = !showGuestDetails;
  for(int i=0;i<2;i++){
   var guest=game.Snapshot.Guests[i];var result=game.LastSettlements.FirstOrDefault(r=>r.GuestId==guest.Id);bool winner=result!=null&&result.ChipDelta>=0,loser=result!=null&&result.ChipDelta<0;
   float y=CasinoGuestFeedback.PortraitY(winner,loser,Time.unscaledTime<payoutUntil);float departing=guest.HasLeft?Mathf.Clamp01((Time.unscaledTime-(payoutUntil-3.5f)-2)/1.5f):0;
   var rect=new Rect(585+i*232+departing*45,82-y,80,149);var color=GUI.color;var tint=CasinoGuestFeedback.Tint(false,loser);tint.a*=1-departing;GUI.color=tint;
   bool reserved = guest.Name == session.SeatName(RouletteGame.AnchorId);
   if (reserved) DrawSprite(CasinoCharacterArt.SpriteFor(session.SeatLook), rect);
   else if (portraits != null && i < portraits.Length) DrawSprite(portraits[i], rect);
   GUI.color = color;
   CasinoFeedOverlay.Fill(new Rect(677+i*232,105,6,75),new Color(.12f,.16f,.18f));float h=Mathf.Clamp01(alertShown[i]/100)*75;CasinoFeedOverlay.Fill(new Rect(677+i*232,180-h,6,h),new Color(.8f,.3f,.18f));
   TableChips(GuestCoins(i),Mathf.RoundToInt(cashShown[i]));
   if(Time.unscaledTime<speechUntil[i])TableText(new Rect(545+i*232,50,190,30),speech[i],16);
   bool guestHovered = rect.Contains(Event.current.mousePosition);
   if (showGuestDetails || guestHovered) {
    TableText(new Rect(533+i*232,40,215,43),(reserved && session.Tracks(RouletteGame.AnchorId) ? session.TrackedLabel : T(guest.Name))+" · "+GuestIdentity(guest.Identity)+"\n"+GuestTraits(guest.Personality),12);
    if(guestHovered&&GUI.enabled&&Event.current.type==EventType.MouseDown&&Event.current.button==0&&Event.current.clickCount==2&&!menu&&game.EncourageGuest(i)){speech[i]=L("好，再多押一点。","All right, a little more.");speechUntil[i]=Time.unscaledTime+1.5f;Event.current.Use();}
   }
  }
  // A small, horizontally seated roulette plate mirrors the same wheel and ball, never a second outcome.
  var matrix=GUI.matrix;
  try{GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(655,275,0),Quaternion.Euler(0,0,tilted?(sector<2?4:-4):0),new Vector3(1,.55f,1));tableDial.Draw(new Rect(0,0,190,190),motion,game.LastNumber,false);}finally{GUI.matrix=matrix;}
  string[] zones={RouletteGame.Red,RouletteGame.Black,RouletteGame.Gray,RouletteGame.Zero,"number"};
  for(int i=0;i<5;i++){var rect=new Rect(540+i*85,402,78,49);CasinoFeedOverlay.Fill(rect,i==4?new Color(.2f,.23f,.2f):RouletteWheelDisplay.SectorColor(zones[i])*.65f);TableText(new Rect(rect.x,rect.y-2,rect.width,22),i==4?L("号码","Number"):OptionName(zones[i]),13);}
  for(int i=0;i<2;i++)if(!game.BetweenSpins&&betAmounts[i]>0){TableChips(BetPlace(betOptions[i],i),betAmounts[i]);if(RouletteGame.TryGetNumber(betOptions[i],out int wagerNumber))TableText(new Rect(BetPlace(betOptions[i],i).x-10,452,75,20),wagerNumber.ToString(),13);}
  TableChips(HouseCoins,(int)Math.Max(0,Math.Min(int.MaxValue,tableBank)));
  foreach(var chip in chipFlights){float t=(Time.unscaledTime-chip.Started-chip.Delay)/1.2f;if(t<0||t>1)continue;Vector2 pos=CasinoGuestFeedback.Flight(chip.From,chip.To,t);CasinoFeedOverlay.Fill(new Rect(pos.x,pos.y,14,5),new Color(.9f,.7f,.3f));}
  chipFlights.RemoveAll(c=>Time.unscaledTime-c.Started-c.Delay>1.3f);
 }
 bool HandleTableGesture(EventType type,Vector2 pointer,int buttonIndex,KeyCode key,Rect wheel){
  if(game==null||game.Snapshot.Failure!=null||receptionEnded||Time.unscaledTime<payoutUntil)return false;
  if(type==EventType.KeyDown){
   if ((key == KeyCode.UpArrow || key == KeyCode.DownArrow) && IsSpinning && !trimUsed && motion.SecondsRemaining > 3f)
   {
    float multiplier = key == KeyCode.UpArrow ? 1.18f : .82f;
    trimUsed = technique.Start(L("轮盘调速", "Wheel speed trim"), QtePattern.Balance, session.Run.WorkMultiplier,
     (result, _) =>
     {
      if (result != QteResult.Success || !motion.TrimSpeed(multiplier)) return false;
      ApplyTrickRisk(7);
      return true;
     });
    return trimUsed;
   }
   if(key==KeyCode.Q&&!IsSpinning&&!game.BetweenSpins){ballSleeve=!ballSleeve;CancelSpinPress();return true;}
   if((key==KeyCode.A||key==KeyCode.D)&&!IsSpinning&&!game.BetweenSpins){CancelSpinPress();sector=(sector+(key==KeyCode.A?3:1))%4;motion.ConfigureBias(ballKind,sector,tilted);return true;}
   if(key==KeyCode.T&&!IsSpinning&&!game.BetweenSpins&&!tiltChanged){CancelSpinPress();tilted=!tilted;tiltChanged=true;motion.ConfigureBias(ballKind,sector,tilted);ApplyTrickRisk(7);return true;}
   if((key==KeyCode.LeftArrow||key==KeyCode.RightArrow)&&motion.ShiftOnePocket(key==KeyCode.LeftArrow?-1:1)){ApplyTrickRisk(9);return true;}
   if(key==KeyCode.Space&&game.BetweenSpins){OpenBetting();return true;}
  }
  if(motion.CanShift&&type==EventType.MouseDown&&buttonIndex==0){for(int direction=-1;direction<=1;direction+=2)if(ShiftPad(wheel,direction).Contains(pointer)&&motion.ShiftOnePocket(direction)){ApplyTrickRisk(9);return true;}}
  if(ballSleeve){if(type==EventType.MouseDown&&buttonIndex==0){for(int i=0;i<2;i++)if(BallChoice(i).Contains(pointer)){if(!ballChanged&&ballKind!=i){ballKind=i;ballChanged=true;motion.ConfigureBias(ballKind,sector,tilted);ApplyTrickRisk(6);}ballSleeve=false;return true;}}return false;}
  Vector2 delta=pointer-wheel.center;
  bool hub=delta.magnitude<wheel.width*.19f;
  bool plate=new Rect(655,275,190,105).Contains(pointer);
  if(game.BetweenSpins&&type==EventType.MouseUp&&buttonIndex==0&&plate){OpenBetting();return true;}
  if(type==EventType.MouseDown&&buttonIndex==0&&!IsSpinning&&!game.BetweenSpins&&delta.magnitude>wheel.width*.3f&&delta.magnitude<wheel.width*.5f){int pocket=RouletteWheelMotion.PocketAt(RouletteWheelMotion.AngleOf(new Vector2(delta.x,-delta.y)),motion.WheelAngle);sector=RouletteWheelMotion.SectorOf(pocket);motion.ConfigureBias(ballKind,sector,tilted);return true;}
  if(buttonIndex==0&&(type==EventType.MouseDown||type==EventType.MouseUp))return HandleSpinPointer(type,hub||plate);
  return false;
 }
 static Rect ShiftPad(Rect wheel,int direction)=>new Rect(wheel.center.x+(direction<0?-85:35),wheel.center.y+40,50,40);
 void DrawWheelCues(Rect wheel){
  if(!IsSpinning||ballKind==1||tilted){
   int start=RouletteWheelMotion.SectorStart(sector),end=RouletteWheelMotion.SectorEnd(sector);
   for(int pocket=start;pocket<=end;pocket++){var world=RouletteWheelMotion.FromAngle(pocket*360f/RouletteGame.PocketCount+motion.WheelAngle,wheel.width*.49f);var p=wheel.center+new Vector2(world.x,-world.y);CasinoFeedOverlay.Fill(new Rect(p.x-2,p.y-2,4,4),new Color(.95f,.75f,.3f,.8f));}
  }
  if(!motion.CanShift||HasInspection||menu)return;
  var old=GUI.color;GUI.color=new Color(1,.75f,.3f,.65f+.35f*Mathf.Sin(Time.unscaledTime*7));var style=new GUIStyle(accent){fontSize=34,alignment=TextAnchor.MiddleCenter};
  GUI.Label(ShiftPad(wheel,-1),"←",style);GUI.Label(ShiftPad(wheel,1),"→",style);GUI.color=old;
 }
 void ApplyTrickRisk(int exposure)
 {
  game.ObserveAction(true, false, Mathf.RoundToInt(exposure * session.Run.ExposureMultiplier(true)));
  if (HasInspection) session.NoteInspection();
 }
 static Rect BallChoice(int kind)=>new Rect(550+kind*145,350,135,90);
 void DrawTrickPanel(float height){
  int first=RouletteWheelMotion.SectorStart(sector),last=RouletteWheelMotion.SectorEnd(sector);
  TableText(new Rect(530,height-98,445,24),(ballKind==0?L("普通球","Normal ball"):L("偏心球","Biased ball"))+" · "+L("区域 ","Sector ")+(sector+1)+" ("+first+"–"+last+") · "+(tilted?L("已倾斜","Tilted"):L("水平","Level")),14);
  TableText(new Rect(530,height-73,445,22),L("Q 换球   A / D 选区域   T 倾斜","Q change ball   A / D sector   T tilt"),13);
  if(!ballSleeve)return;
  CasinoFeedOverlay.Fill(new Rect(535,335,310,115),new Color(.04f,.08f,.1f,.98f));
  for(int i=0;i<2;i++){var r=BallChoice(i);CasinoFeedOverlay.Fill(r,ballKind==i?new Color(.3f,.27f,.17f):new Color(.13f,.18f,.2f));TableText(new Rect(r.x,r.y+2,r.width,45),i==0?"●":"◉",31);TableText(new Rect(r.x,r.y+49,r.width,30),i==0?L("普通球","Normal ball"):L("偏心球","Biased ball"),16);}
 }
 string TableHint(){
  if(HasInspection)return L("赌客要求核查，轮盘已暂停","Inspection requested — wheel paused");
  if(game.Snapshot.Failure!=null)return L("接待结束，请返回大厅","Reception ended — return to lobby");
  if(Time.unscaledTime<payoutUntil)return L("筹码结算中，稍等片刻","Paying out chips — wait a moment");
  if(receptionEnded)return L("本次接待结束，可接待新顾客或返回大厅","Reception ended — seat new guests or return to lobby");
  if(game.BetweenSpins)return L("点击桌上转盘，继续下一轮 · 空格也可","Click the table wheel for the next spin · Or Space");
  if(ballSleeve)return L("点击要换入的小球 · 换球会增加警觉","Choose a ball · Changing balls raises suspicion");
  if(motion.CanShift)return L("落点窗口：现在按 ← / →，偏移一格","Landing window: press ← / → to shift one pocket");
  if (IsSpinning && !trimUsed && motion.SecondsRemaining > 3f)
   return L("↑ 加速 / ↓ 减速：进入控速判定", "↑ Faster / ↓ Slower: start speed control");
  if(IsSpinning)return motion.ShiftUsed?L("偏移已执行，等待落点","Shift used — waiting for the result"):L("小球旋转中，减速时可用 ← / →","Ball spinning — use ← / → as it slows");
  return game.CanSpin?L("点击轮盘中心开转 · 机关只改变倾向，不保证命中","Click the wheel hub to spin · Bias never guarantees a hit"):L("顾客正在自主下注 · 可双击劝注","Guests are placing bets · Double-click to encourage");
 }
 void DrawReceptionPrompt(Action leave){
  GUI.Box(new Rect(260,150,480,190),"");GUI.Label(new Rect(290,175,420,45),L("顾客离场，本次接待结束","Guest departed — reception ended"),title);
  if(GUI.Button(new Rect(320,235,360,38),L("接待新顾客","Seat new guests"),button)){game.NewReception();ResetTablePresentation();motion.ParkBall();}
  if(GUI.Button(new Rect(320,285,360,38),T("Return to lobby"),button))leave();
 }
 void RefundInspectionBets(){
  for(int i=0;i<2;i++){if(betAmounts[i]>0)FlyChips(BetPlace(betOptions[i],i),GuestCoins(i),betAmounts[i]);betAmounts[i]=0;}
  ballSleeve=false;receptionEnded=true;
 }
 void DrawInspectionPrompt(Action leave){GUI.Box(new Rect(260,150,480,160),"");GUI.Label(new Rect(290,170,420,45),L("赌客要求核查刚才的动作","Guests request an inspection"),title);if(GUI.Button(new Rect(325,235,350,40),L("核查手法","Review the action"),button))ResolveInspection();}
 void DrawTableMenu(Action leave){
  CasinoFeedOverlay.Fill(new Rect(0,0,1000,650),new Color(0,0,0,.9f));
  if(showRules){
   GUI.Label(new Rect(150,55,700,45),L("轮盘玩法与机关","Roulette & tricks"),title);
   if(GUI.Button(new Rect(150,110,330,32),L("玩法","Rules"),button))rulePage=0;
   if(GUI.Button(new Rect(510,110,330,32),L("机关","Tricks"),button))rulePage=1;
   string rules=L("顾客自主选择颜色或号码下注，金额受性格和盈亏影响。双击尚未下注的顾客可以劝注；悬停筹码查看金额。\n\n点击左侧轮盘中心或桌上小转盘开转。两处展示同一颗球、同一个结果，不是两场赌博。\n\n颜色区域及号码区摆放公开下注。红／黑净赢 5:3、灰 3:1、绿零／单号 31:1，返还本金另计。球停下后自动派彩，赢家欢呼，输家沮丧。3.5 秒后点击桌上转盘或按空格继续。\n\n累计净赚 200、顾客离场或被抓才结束接待。齿轮或 Esc 暂停。", "Guests choose colors or numbers and affordable stakes based on personality and profit. Double-click before they bet to encourage. Hover over chips for amounts.\n\nClick either wheel hub to launch. Both views show the same ball and outcome.\n\nWagers sit on color / number zones. Settlement is automatic, with celebration or disappointment. After the 3.5-second payout, click the table wheel or Space to continue.\n\nReception ends at 200 net profit, a guest departure or exposure. Gear / Esc pauses.");
   string tricks=L("Q：开转前换普通球／偏心球，每轮一次，基础警觉 +6。\n\nA / D：选偏向区域，也可点击左侧轮盘对应区域。普通球且水平时，选区域不影响结果。\n\nT：开转前切换倾斜，每轮一次，基础警觉 +7。\n\n← / →：落点前短窗口偏移相邻一格，每轮一次，基础警觉 +9；窗口出现时底部会提示。\n\n偏心球与倾斜只改变运动倾向，可能落在别处；它们不会提前告诉你号码。警觉达到阈值会暂停并核查。", "Q: swap normal / biased ball before launch, once per spin; base suspicion +6.\n\nA / D: select a favored sector, or click the left wheel. Selecting a sector has no effect with a normal ball on a level wheel.\n\nT: toggle tilt before launch, once per spin; base suspicion +7.\n\nLeft / Right: shift to an adjacent pocket during the late landing window, once per spin; base suspicion +9. Watch the prompt.\n\nBias and tilt influence motion but can miss. They never reveal a future number. Suspicion can trigger an inspection.");
   GUI.Label(new Rect(150,165,700,275),rulePage==0?rules:tricks,body);
   if(GUI.Button(new Rect(320,455,360,38),L("返回设置","Back"),button))showRules=false;return;
  }
  GUI.Label(new Rect(350,90,300,50),T("PAUSED"),title);
  if(GUI.Button(new Rect(320,165,360,38),T("Resume"),button))ToggleMenu();
  if(GUI.Button(new Rect(320,220,360,38),L("玩法与机关","Rules & tricks"),button))showRules=true;
  if(GUI.Button(new Rect(320,275,360,38),SwitchLabel,button))Toggle();
  bool enabled=GUI.enabled;int fee=session.RouletteExitFee;
  GUI.enabled=enabled&&!IsSpinning&&!HasInspection&&session.Credits>=fee;
  string exitLabel=HasInspection?L("先继续并完成核查","Resume and resolve inspection first"):IsSpinning?L("先继续，等待小球落定","Resume and wait for the ball"):fee>0?F("Pay {0} cr and leave",fee):T("Return to lobby");
  if(GUI.Button(new Rect(320,330,360,38),exitLabel,button)&&TryLeave(true))leave();
  GUI.enabled=enabled;
 }
}
