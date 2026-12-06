using UnityEngine;
internal sealed partial class RouletteWheelMotion {
 internal int BallKind {get;private set;}
 internal int FavoredSector {get;private set;}
 internal bool Tilted {get;private set;}
 int biasAim,lateOffset;bool shifted;
 internal bool CanShift => Running&&!shifted&&Progress>=.68f&&Progress<=.94f;
 internal bool ShiftUsed=>shifted;
 internal static int SectorStart(int sector)=>sector*RouletteGame.PocketCount/4;
 internal static int SectorEnd(int sector)=>(sector+1)*RouletteGame.PocketCount/4-1;
 internal static int WrapPocket(int pocket)=>(pocket%RouletteGame.PocketCount+RouletteGame.PocketCount)%RouletteGame.PocketCount;
 internal static int SectorOf(int pocket){for(int i=3;i>=0;i--)if(pocket>=SectorStart(i))return i;return 0;}
 internal bool ConfigureBias(int kind,int sector,bool tilt){
  if(Running||kind<0||kind>1||sector<0||sector>3)return false;
  BallKind=kind;FavoredSector=sector;Tilted=tilt;return true;
 }
 void ResetTrickSpin(){shifted=false;lateOffset=0;biasAim=Random.Range(SectorStart(FavoredSector),SectorEnd(FavoredSector)+1);}
 internal bool ShiftOnePocket(int direction){
  if(!CanShift||direction==0)return false;
  lateOffset=direction<0?-1:1;shifted=true;
  if(capturedPocket>=0)capturedPocket=WrapPocket(capturedPocket+lateOffset);
  return true;
 }
 float ApplySectorBias(Vector2 position,float radius,float speed){
  float strength=(BallKind==1?.34f:0)+(Tilted?.3f:0);
  if(strength<=0)return speed;
  float slip=Mathf.DeltaAngle(AngleOf(position),WheelAngle+biasAim*Arc)*Mathf.Deg2Rad;
  float guided=Mathf.Clamp(slip*radius*4.6f+WheelSpeed*Mathf.Deg2Rad*radius,-6.6f,6.6f);
  // Only a tendency: the ordinary collision simulation still determines the captured pocket.
  return Mathf.Lerp(speed,guided,strength*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.78f,Progress)));
 }
}
