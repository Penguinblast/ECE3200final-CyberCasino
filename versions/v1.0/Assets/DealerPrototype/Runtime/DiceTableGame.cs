using System;
namespace DealerPrototype {
// Fictional equipment effects; every result is sampled from actual six-face arrays.
[Serializable] public sealed class DiceTableGame {
 public int[] dice={1,1,1},equipment={0,0,0},cash={200,200,200},stakes={0,0,0};
 public bool[] big={false,true,false};public int house=10000,round,net,allyWins,visitors=2;
 public bool rolled,settled=true,failed,allySignal;public float seconds=20,alert;
 public int shakes,digitalChanges;
 public bool betting;public int cupStyle;
 public bool BeginBetting(){if(!Next())return false;for(int i=0;i<3;i++){cash[i]+=stakes[i];house-=stakes[i];stakes[i]=0;}betting=true;return true;}
 public bool PlaceBet(int guest,bool onBig){if(!betting||guest<0||guest>=visitors||cash[guest]<=0||stakes[guest]>0)return false;stakes[guest]=Math.Min(cash[guest],guest==0?10:30);big[guest]=onBig;cash[guest]-=stakes[guest];house+=stakes[guest];bool done=true;for(int i=0;i<visitors;i++)if(cash[i]>0&&stakes[i]==0)done=false;if(done)betting=false;return true;}
 public int nudges;public string roundId="",message="";
 readonly Random random;public DiceTableGame():this(Environment.TickCount){}public DiceTableGame(int seed){random=new Random(seed);}
 public static readonly int[][] Faces={new[]{1,2,3,4,5,6},new[]{3,4,5,3,4,5},new[]{1,2,3,4,5,6},new[]{1,2,3,4,5,6},new[]{1,2,3,4,5,6}};
 // 0 normal; 1 repeated faces; 2 weighted; 3 mechanical; 4 digital telemetry.
 public bool Equip(int slot,int type){if(!settled||slot<0||slot>2||type<0||type>4)return false;equipment[slot]=type;return true;}
 public bool Next(){if(!settled||house<240)return false;bool funded=false;for(int i=0;i<visitors;i++)if(cash[i]>0)funded=true;if(!funded)return false;round++;roundId=Guid.NewGuid().ToString("N");settled=rolled=failed=allySignal=betting=false;seconds=20;nudges=0;shakes=digitalChanges=0;net=0;alert=Math.Max(0,alert-8);
  for(int i=0;i<3;i++){stakes[i]=0;if(i>=visitors||cash[i]<=0)continue;stakes[i]=Math.Min(cash[i],i==0?10:20+random.Next(3)*10);big[i]=random.Next(2)==0;cash[i]-=stakes[i];house+=stakes[i];}
  for(int i=0;i<3;i++){int type=equipment[i];int face=Faces[type][random.Next(6)];if(type==2&&random.NextDouble()<.5)face=6;dice[i]=face;}
  message="";return true;}
 public bool Signal(){if(settled||rolled||allySignal||stakes[0]==0)return false;allySignal=true;big[0]=Total>=11;alert+=4;seconds=Math.Max(0,seconds-1);return true;}
 public int Total{get{return dice[0]+dice[1]+dice[2];}}public bool Triple{get{return dice[0]==dice[1]&&dice[1]==dice[2];}}
 public bool Shake(){if(betting||settled||rolled||seconds<1)return false;for(int i=0;i<3;i++){int type=equipment[i];dice[i]=Faces[type][random.Next(6)];if(type==2&&random.NextDouble()<.5) dice[i]=6;}shakes++;seconds-=1;alert+=2;return true;}
 public bool SetDigital(int slot,int value){if(settled||rolled||slot<0||slot>2||equipment[slot]!=4||value<1||value>6||seconds<3||digitalChanges>=1)return false;dice[slot]=value;seconds-=3;alert+=10;digitalChanges++;return true;}
 public bool Roll(){if(betting||settled||rolled)return false;rolled=true;seconds=Math.Max(0,seconds-1);return true;}
 public bool Nudge(int slot,int direction){if(!rolled||settled||slot<0||slot>2||equipment[slot]!=3||nudges>=1||seconds<2)return false;int next=Math.Max(1,Math.Min(6,dice[slot]+Math.Sign(direction)));dice[slot]=next;nudges++;seconds-=2;alert+=14;return true;}
 public void Tick(float dt){if(dt<0||float.IsNaN(dt)||float.IsInfinity(dt))throw new ArgumentException();if(settled||betting)return;seconds=Math.Max(0,seconds-dt);if(seconds==0){if(!rolled)Roll();Settle();}}
 public int PreviewNet{get{int n=0;for(int i=0;i<3;i++)n+=stakes[i]-(!Triple&&(big[i]?Total>=11:Total<=10)?stakes[i]*2:0);return n;}}
 public bool Settle(){if(settled||!rolled)return false;net=0;bool allyWon=false;
  for(int i=0;i<3;i++){bool won=!Triple&&(big[i]?Total>=11:Total<=10);int payout=won?stakes[i]*2:0;cash[i]+=payout;house-=payout;net+=stakes[i]-payout;if(i==0)allyWon=won;}
  if(allyWon&&allySignal){allyWins++;if(allyWins>=2)visitors=3;}else allyWins=0;
  failed=alert>=80;if(failed){alert=40;message="INSPECTION";}settled=true;return true;}
 public int Funds{get{return house+cash[0]+cash[1]+cash[2];}}
}
}
