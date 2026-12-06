using UnityEngine;
// Shared presentation rules used by both poker and dice tables.
internal static class CasinoGuestFeedback {
 internal static float PortraitY(bool winner,bool loser,bool celebrating) => winner&&celebrating?Mathf.Sin(Time.unscaledTime*8f)*4:loser?-5:0;
 internal static string Emotion(bool winner,bool loser,bool celebrating) => winner&&celebrating?CasinoLanguage.T("Ha ha!"):loser?"...":"";
 internal static Color Tint(bool folded,bool loser) => folded?new Color(.4f,.4f,.4f,1):loser?new Color(.65f,.65f,.72f,1):Color.white;
 internal static Vector2 Flight(Vector2 from,Vector2 to,float progress) => Vector2.Lerp(from,to,Mathf.Clamp01(progress))+new Vector2(0,Mathf.Sin(Mathf.Clamp01(progress)*Mathf.PI)*35);
 internal static float Blend(float dt) => 1f-Mathf.Exp(-9f*dt);
}
