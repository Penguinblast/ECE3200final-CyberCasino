using UnityEngine;

internal static class SlotSecret
{
    internal const float Duration = 3, Burst = .4f, Title = .8f, Reward = 1.2f, Flight = 1.5f, Exit = 2.3f;
    internal const int Sparks = 18;
    internal static readonly Color Gold = new Color32(255,209,102,255);
    internal static readonly Color Cream = new Color32(255,241,184,255);
    internal static readonly Color[] Palette = { Gold, Cream, new Color32(230,90,78,255),
        new Color32(86,201,166,255), new Color32(244,154,69,255) };
    internal static readonly (float start,int x,int y)[] Bursts = {
        (Burst,211,88), (.57f,78,171), (.76f,368,159), (Flight,129,105), (1.72f,310,95), (1.94f,61,273)
    };
    internal static float Fade(float t) => Mathf.InverseLerp(Duration, Exit, t);
    internal static float Bounce(float t) => Mathf.Max(0, 1 - Mathf.Abs(t - 2.39f) / .13f);
    internal static float Lamp(float t, int i)
    {
        if (t < Burst) return -.38f;
        if (t < 1.2f) return (int)((t - Burst) * 10) % 4 == i ? .88f : .09f;
        if (t < 1.8f) return ((int)((t - 1.2f) / .15f) % 2 == 0) == (i == 0 || i == 3) ? .86f : .16f;
        if (t < Exit) return .36f + .42f * Mathf.Sin((t - 1.8f) * Mathf.PI * 2);
        float u = 1 - Fade(t);
        return ((int)(4 * u * (2 - u)) == i ? .76f : .12f) * Fade(t);
    }
}

public sealed partial class CasinoConsole
{
    // Draw after EndGroup so cabinet and header use the same scaled viewport.
    void DrawSecret(Vector2 origin, float width)
    {
        float t = SlotLights.SecretAge;
        Color gold = SlotSecret.Gold;
        for (int i = 0; i < 3; i++)
        {
            float on = t - .15f - i * .075f;
            if (on < 0) continue;
            Rect r = SlotCabinetAnimation.Area(31 + 25 * i, 54, 18, 18);
            r.position += origin;
            gold.a = SlotSecret.Fade(t);
            Fill(new Rect(r.x-3,r.y-3,r.width+6,3),gold);
            Fill(new Rect(r.x-3,r.yMax,r.width+6,3),gold);
            Fill(new Rect(r.x-3,r.y,3,r.height),gold);
            Fill(new Rect(r.xMax,r.y,3,r.height),gold);
            gold.a *= .28f * Mathf.Max(0, Mathf.Max(1-on*9, 1-Mathf.Abs(t-.41f)*9));
            Fill(r,gold);
        }
        int seed = 0;
        foreach (var b in SlotSecret.Bursts)
            Firework(origin + new Vector2(b.x,b.y), t-b.start, seed++);

        for (int i = 0; i < 78; i++)
        {
            float age = t - (i % 13) * .065f;
            if (age < 0) continue;
            float x = 207 + (i % 2 == 0 ? -1 : 1) * (89 + (i * 37 % 125) * Mathf.Min(1, age * 2))
                + 9 * Mathf.Sin(6 * age + i);
            float y = 155 - (140 + i * 31 % 165) * age + 205 * age * age;
            if (y > 354 || y < 42) continue;
            bool flip = Mathf.Sin(14 * age + i) > 0;
            Fill(new Rect(origin.x + Mathf.Round(x), origin.y + Mathf.Round(y), flip ? 3 : 7, flip ? 7 : 3), SlotSecret.Palette[i % SlotSecret.Palette.Length]);
        }
        bool sevens = SlotLights.Animation.FinalSymbol(0) == SlotCabinetAnimation.Symbol.Seven;
        string title = CasinoLanguage.Chinese ? (sevens ? "777  中奖了！" : "中奖了！") : (sevens ? "777 JACKPOT!" : "YOU WIN!");
        float close = Mathf.Clamp01((t-SlotSecret.Exit)*3);
        float pop = t-SlotSecret.Title;
        if (pop >= 0 && close < 1)
        {
            float y = origin.y + 150 + Mathf.Round(12*Mathf.Max(0,1-pop*8) - 3*Mathf.Max(0,1-Mathf.Abs(pop-.13f)*12) - 10*close);
            var banner = new Rect(origin.x+77,y,276,35);
            Color edge = SlotSecret.Gold;
            edge.a = 1-close;
            Fill(banner,edge);
            Fill(new Rect(banner.x+2,y+2,272,31),new Color(.18f,.035f,.065f,edge.a));
            Color outline = new Color(.04f,.01f,.03f,edge.a);
            for (int i = 0; i < 4; i++)
            {
                Rect shadow = banner;
                shadow.position += new Vector2(i < 2 ? 2*i-1 : 0, i >= 2 ? 2*i-5 : 0);
                Text(shadow,title,24,outline,true,TextAnchor.MiddleCenter);
            }
            Text(banner,title,24,edge,true,TextAnchor.MiddleCenter);
            if (t >= SlotSecret.Reward)
            {
                var prize = new Rect(origin.x+123,origin.y+254,184,32);
                Fill(prize,new Color(.09f,.035f,.055f,edge.a));
                string label = SlotLights.Awarded ? "+" + CasinoSession.Slot777Reward + (CasinoLanguage.Chinese ? " 筹码" : " CHIPS") : sevens ? "777!" : "×3";
                Text(prize,label,23,edge,true,TextAnchor.MiddleCenter);
            }
        }
        if (!SlotLights.Awarded) return;
        for (int i=0; i<10; i++)
        {
            float u = (t-SlotSecret.Flight-i*.033f)/.52f;
            if (u < 0 || u >= 1) continue;
            Vector2 start = origin + new Vector2(215,270);
            Vector2 scatter = start + new Vector2(Mathf.Cos(i*2.4f),Mathf.Sin(i*2.4f))*36;
            Vector2 control = origin + new Vector2(260+27*i, -30+12*(i%4));
            Vector2 target = new Vector2(width-282,30);
            float v = Mathf.Clamp01((u-.16f)/.84f);
            Vector2 p = u < .16f ? Vector2.Lerp(start,scatter,u/.16f) :
                Vector2.Lerp(Vector2.Lerp(scatter,control,v),Vector2.Lerp(control,target,v),v);
            float x = Mathf.Round(p.x), y = Mathf.Round(p.y);
            Fill(new Rect(x-6,y-3,12,8),Ink);
            Fill(new Rect(x-5,y-3,10,6),SlotSecret.Gold);
            Fill(new Rect(x-3,y-5,6,10),SlotSecret.Gold);
            Fill(new Rect(x-2,y-2,4,4),SlotSecret.Palette[4]);
            Fill(new Rect(x-3,y-4,4,2),SlotSecret.Cream);
        }
    }

    static void Firework(Vector2 center, float t, int seed)
    {
        if (t < 0 || t > .79f) return;
        for (int i=0; i<SlotSecret.Sparks; i++)
        {
            int n = i + seed*7;
            float life = .55f + n%5*.06f;
            if (t >= life || (t > life*.74f && ((int)(t*15)+n)%2 == 0)) continue;
            float angle = i*2*Mathf.PI/SlotSecret.Sparks + seed;
            Vector2 dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            float distance = (35+n*17%34)*(1-Mathf.Exp(-3*t));
            Vector2 p = center + dir*distance + Vector2.up*(49*t*t);
            float x = Mathf.Round(p.x), y = Mathf.Round(p.y);
            Color color = SlotSecret.Palette[n%5];
            color.a = t < life*.55f ? 1 : .55f;
            int size = 2+n%3;
            Fill(new Rect(x,y,size,size),color);
            if (n%6 == 0)
            {
                Fill(new Rect(x-2,y,size+4,size),color);
                Fill(new Rect(x,y-2,size,size+4),color);
            }
            else if (n%4 == 0)
            {
                color.a *= .5f;
                Fill(new Rect(x-Mathf.Round(dir.x*5),y-Mathf.Round(dir.y*5),2,2),color);
            }
        }
    }
}
