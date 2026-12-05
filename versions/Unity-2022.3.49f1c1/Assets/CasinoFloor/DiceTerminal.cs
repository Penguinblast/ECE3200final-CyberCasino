using UnityEngine;
using DealerPrototype;
// Standalone prototype view: all amounts come from DiceTableGame, never a chosen winner.
internal sealed class DiceTerminal {
 readonly CasinoSession ledger;readonly System.Action back;DiceTableGame game;bool open,shop;int slot;DiceTableVisual visual;bool dragging,moving,help,menu;float lastMoveTime;Sprite felt;Sprite[] people;Vector2 dragOrigin,cupOffset;readonly DiceCupGesture gesture=new DiceCupGesture();bool shakeTriggered;string receipt="",notice="";
 static readonly string[] Names={"普通骰","重复面骰 345345","配重骰（偏向 6）","机械骰","数码骰"};
 static readonly int[] Prices={0,6,10,15,12};
 internal bool IsOpen=>open;internal bool IsPaused=>open&&(menu||shop);
 internal void SetArt(Sprite table,Sprite[] guests){felt=table;people=guests;}
 internal void ToggleMenu(){menu=!menu;shop=false;help=false;dragging=false;}
 internal DiceTerminal(CasinoSession session,System.Action exit){ledger=session;back=exit;game=new DiceTableGame();if(!string.IsNullOrEmpty(ledger.DiceState))JsonUtility.FromJsonOverwrite(ledger.DiceState,game);}
 void Save(){ledger.CheckpointDice(JsonUtility.ToJson(game));}
 internal void Open(){if(visual==null)visual=new DiceTableVisual();open=true;shop=menu=false;if(game.round==0)game.BeginBetting();Save();}
 internal void Close(){open=false;dragging=false;if(visual!=null){visual.Dispose();visual=null;}Save();}
 internal void Tick(float dt){if(!open||shop||menu)return;if(visual!=null)visual.Update(game,dt,dragging&&moving,cupOffset,shakeTriggered);if(Time.unscaledTime-lastMoveTime>.08f)moving=false;bool before=game.settled;game.Tick(dt);if(!before&&game.settled)Commit();}
 void Commit(){if(ledger.SettleDice(game.roundId,JsonUtility.ToJson(game),game.net,game.failed))receipt="本轮赌场净收入 "+game.net.ToString("+0;-0;0")+(game.failed?"｜核查：本轮无工资，警觉已降至 40":"｜工资／分成已入账");}
 bool Button(Rect r,string text){return GUI.Button(r,DiceText.T(text));}
 void Text(Rect r,string text,int size=20){var style=new GUIStyle(GUI.skin.label){fontSize=size,wordWrap=true};GUI.Label(r,DiceText.T(text),style);}
 internal void Draw(){if(!open)return;var old=GUI.matrix;GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1280f,Screen.height/720f,1));var oldFont=GUI.skin.font;GUI.skin.font=Resources.Load<Font>("CasinoUI");
  Fill(new Rect(0,0,1280,720),new Color(.047f,.09f,.106f));
  Fill(new Rect(0,81,1280,271),new Color(.078f,.14f,.16f));
  Text(new Rect(40,22,600,40),(game.betting?"请先押大／押小":game.settled?"本轮结束":game.seconds.ToString("F1")+" 秒")+"   警觉 "+game.alert.ToString("F0"),22);
  if(CasinoGear.Button(new Rect(1185,18,44,44)))ToggleMenu();
  if(shop)DrawShop();else DrawTable();
  if(menu){Fill(new Rect(0,0,1280,720),new Color(0,0,0,.85f));GUI.Box(new Rect(350,130,580,500),"");Text(new Rect(390,185,500,40),"已暂停",26);
   if(Button(new Rect(405,250,470,45),"继续"))ToggleMenu();
   if(Button(new Rect(405,310,470,45),"黑市 / 装备")){if(game.settled){shop=true;menu=false;}else notice="结算后才可换装";}
   if(Button(new Rect(405,370,470,45),"操作说明"))help=!help;
   if(Button(new Rect(405,490,470,45),"更换骰盅："+(game.cupStyle==0?"皮革盅":"铜色盅"))){if(game.settled||game.betting){game.cupStyle=1-game.cupStyle;Save();}else notice="请在押注前或结算后换盅";}
   if(Button(new Rect(405,430,470,45),"返回大厅")){back();GUI.skin.font=oldFont;GUI.matrix=old;return;}
   if(Button(new Rect(405,550,470,45),CasinoLanguage.SwitchLabel))CasinoLanguage.Toggle();
   if(help)Text(new Rect(365,600,550,125),"拖骰盅来回摇，松手开盅。鼠标指向骰子，用左右选骰位，上下调整机械／数码骰。开盅后上推骰盅区域结算，再下拉开始下一局。双击内应配合。Esc 暂停。",17);
  }
  Text(new Rect(40,680,1200,30),notice,15);GUI.skin.font=oldFont;GUI.matrix=old;
 }
 static void Fill(Rect rect,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
 void SpriteAt(Sprite sprite,Rect rect){if(!sprite)return;var uv=sprite.textureRect;uv=new Rect(uv.x/sprite.texture.width,uv.y/sprite.texture.height,uv.width/sprite.texture.width,uv.height/sprite.texture.height);GUI.DrawTextureWithTexCoords(rect,sprite.texture,uv,true);}
 void Chips(float x,float y,int amount){int count=Mathf.Clamp(Mathf.CeilToInt(amount/10f),0,12);for(int i=0;i<count;i++){Fill(new Rect(x+(i/6)*23,y-(i%6)*5,20,5),i%2==0?new Color(.75f,.3f,.18f):new Color(.9f,.7f,.3f));}if(new Rect(x-5,y-40,60,55).Contains(Event.current.mousePosition))Text(new Rect(x-15,y-65,120,25),amount.ToString(),16);}

 void DrawShop(){
  Text(new Rect(80,95,1050,45),"黑市｜个人资金 "+ledger.Credits+"｜装备位置 "+(slot+1),23);
  if(Event.current.type==EventType.KeyDown){if(Event.current.keyCode==KeyCode.LeftArrow)slot=(slot+2)%3;if(Event.current.keyCode==KeyCode.RightArrow)slot=(slot+1)%3;}
  for(int t=0;t<5;t++){int y=180+t*75;Text(new Rect(85,y,530,45),Names[t]+"  "+Prices[t]+" 筹码");if(Button(new Rect(710,y,330,42),ledger.OwnsDice(t)?"装备到位置 "+(slot+1):"购买")){if(ledger.OwnsDice(t)){game.Equip(slot,t);Save();}else notice=ledger.BuyDice(t)?"已购买，点击装备":"资金不足";}}
  Text(new Rect(85,580,1100,60),"左右键选择装备位置。Esc 返回赌桌。",18);
 }
 Vector2 hoverPointer;
 void DrawTable(){
  if(felt)SpriteAt(felt,new Rect(35,220,1210,420));else Fill(new Rect(35,220,1210,420),new Color(.04f,.22f,.18f));
  for(int i=0;i<3;i++){float x=270+i*360;bool present=i<game.visitors;var portrait=new Rect(x-55,90,110,173);if(present&&people!=null&&i<people.Length)SpriteAt(people[i],portrait);
   if(present){Fill(new Rect(x+65,110,7,85),new Color(.12f,.16f,.18f));Fill(new Rect(x+65,195-85*Mathf.Clamp01(game.alert/100),7,85*Mathf.Clamp01(game.alert/100)),new Color(.8f,.3f,.18f));Chips(x+85,245,game.cash[i]);Chips(x-15,315,game.stakes[i]);Text(new Rect(x-55,275,120,28),game.big[i]?"大":"小",19);}
   if(game.betting&&present&&game.stakes[i]==0&&game.cash[i]>0){var small=new Rect(x-65,270,60,44);var big=new Rect(x+5,270,60,44);Fill(small,new Color(.12f,.28f,.24f));Fill(big,new Color(.3f,.18f,.13f));Text(small,"小",22);Text(big,"大",22);if(!menu&&Event.current.type==EventType.MouseDown&&(small.Contains(Event.current.mousePosition)||big.Contains(Event.current.mousePosition))){game.PlaceBet(i,big.Contains(Event.current.mousePosition));Save();Event.current.Use();}}
   if(portrait.Contains(Event.current.mousePosition)){Text(new Rect(x-100,65,210,28),i==0?"内应":i==1?"赌客":"新赌客",18);var ev=Event.current;if(i==0&&ev.type==EventType.MouseDown&&ev.clickCount==2&&!menu&&!shop){if(game.Signal())Save();ev.Use();}}
  }
  if(visual!=null){if(Event.current.type==EventType.Repaint)visual.Render();GUI.DrawTexture(new Rect(140,255,1000,360),visual.Texture,ScaleMode.ScaleToFit,true);}
  if(menu||shop)return;
  var e=Event.current;var cupArea=visual!=null?visual.CupRect(new Rect(140,255,1000,360)):new Rect(500,350,220,220);
  if(e.type==EventType.MouseDown&&e.button==0&&cupArea.Contains(e.mousePosition)&&!game.betting){dragging=true;moving=false;dragOrigin=e.mousePosition;gesture.Begin(e.mousePosition.x);shakeTriggered=false;e.Use();}
  if(e.type==EventType.MouseDrag&&dragging){moving=(e.mousePosition-dragOrigin).sqrMagnitude>16;lastMoveTime=Time.unscaledTime;cupOffset=Vector2.ClampMagnitude(e.mousePosition-dragOrigin,120);bool shaken=gesture.Move(e.mousePosition.x);
   if(!game.rolled&&!game.settled&&!shakeTriggered&&shaken){shakeTriggered=game.Shake();if(shakeTriggered){Save();notice="松手开盅";}}e.Use();}
  if(e.type==EventType.MouseUp&&dragging){dragging=moving=false;cupOffset=Vector2.zero;float dy=e.mousePosition.y-dragOrigin.y;if(game.settled&&dy>45){if(game.BeginBetting()){receipt=notice="";Save();}else notice="接待结束，资金不足";}else if(game.rolled&&!game.settled&&dy < -45){game.Settle();Commit();}else if(shakeTriggered){game.Roll();Save();}e.Use();}
  if(e.type==EventType.KeyDown){if(e.keyCode==KeyCode.LeftArrow){slot=(slot+2)%3;e.Use();}else if(e.keyCode==KeyCode.RightArrow||e.keyCode==KeyCode.Tab){slot=(slot+1)%3;e.Use();}else if(e.keyCode==KeyCode.UpArrow||e.keyCode==KeyCode.DownArrow){int step=e.keyCode==KeyCode.UpArrow?1:-1;if(game.settled&&step<0){if(game.BeginBetting()){receipt=notice="";Save();}}else if(game.equipment[slot]==3){if(game.Nudge(slot,step))Save();}else if(game.equipment[slot]==4){if(game.SetDigital(slot,Mathf.Clamp(game.dice[slot]+step,1,6)))Save();}else if(game.rolled&&step>0){game.Settle();Commit();}e.Use();}else if(e.keyCode==KeyCode.Space&&game.rolled&&!game.settled){game.Settle();Commit();e.Use();}}
  var pointer=e.mousePosition;if((pointer-hoverPointer).sqrMagnitude>4){hoverPointer=pointer;if(pointer.y>350&&pointer.y<550)slot=Mathf.Clamp(Mathf.RoundToInt((pointer.x-540)/100),0,2);}
  if(game.betting)Text(new Rect(450,600,450,35),"点击各位赌客前的大／小区域下注",18);
  if(!game.settled)Text(new Rect(470+slot*100,560,210,30),Names[game.equipment[slot]],16);
  if(game.rolled)Text(new Rect(290,325,850,32),"总点数 "+game.Total+"｜"+(game.Triple?"豹子":game.Total>=11?"大":"小")+"｜净收益 "+game.PreviewNet.ToString("+0;-0;0"),21);
  else{string read="";for(int i=0;i<3;i++)if(game.equipment[i]==4)read+="  "+(i+1)+"号："+game.dice[i];if(read.Length>0)Text(new Rect(380,600,650,30),"桌下接收器"+read,17);}
  Text(new Rect(620,580,60,40),game.settled?"↓":game.rolled?"↑":"↔",30);
  if(game.settled)Text(new Rect(200,620,1000,40),receipt,20);
 }
}
