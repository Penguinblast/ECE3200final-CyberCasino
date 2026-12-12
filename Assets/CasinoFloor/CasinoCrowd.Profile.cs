using System.Collections.Generic;
using UnityEngine;
using static CasinoLanguage;
using Look = CasinoCharacterArt.Look;

internal sealed partial class CasinoCrowd
{
    static Vector2[] Lane(float left, float right, float y) =>
        new[] { new Vector2(left, y), new Vector2(right, y) };

    static readonly Vector2[][] aisles = {
        Lane(9, 18, -5.7f), Lane(21, 31, -5.7f), Lane(9, 15, -16.85f),
        Lane(20, 31, -16.85f), Lane(11, 29, -21.3f)
    };
    static readonly Look[] extraLooks = { Look.OfficeClerk, Look.PinkPunk, Look.CyberMechanic,
        Look.RedJacket, Look.CorporateAide };
    static readonly string[] extraNames = { "林森|Lin", "小桃|Peach", "阿铁|Rivet", "红隼|Kestrel", "米娜|Mina" };
    static readonly string[] traits = { "精打细算|Thrifty", "爱凑热闹|Social", "机械迷|Tinkerer",
        "冒险家|Daredevil", "观察入微|Observant" };
    static readonly string[] games = { "table.blackjack", "table.duckrace", "table.pinball", "table.neonshuttle", "table.poker" };
    // First six rows follow the saved patron order.
    static readonly string[] lines = {
        "回家的车钱，得单独放。|Cab fare goes in the other pocket.",
        "再摇一次，六六六！|One more roll. Triple sixes!",
        "今晚谁赢了，谁请客。算我的！|Winner buys dinner. Put it on my tab!",
        "十七号，今晚就靠你了。|Seventeen, don't let me down.",
        "还差一手皇家同花顺……|Just a royal flush left…",
        "给我留张大桌，零钱我懒得数。|Save me a big table. I hate counting change.",
        "加班两小时，够玩几把？|How many hands is two hours of overtime?",
        "那只小黄鸭刚才冲我眨眼了！|That duck just winked at me!",
        "听这声儿，左边的弹簧松了。|Hear that? Loose spring on the left.",
        "上次三倍就走了，今天再晚一秒。|Cashed out at 3× last time. One more second today.",
        "他每次虚张声势都会摸领带。|He touches his tie every time he bluffs."
    };

    readonly List<SpriteRenderer> extras = new List<SpriteRenderer>();
    SpriteRenderer candidate, selected;
    int candidateId, selectedId;
    float expires;
    static string LocalLine(string pair) => pair.Split('|')[Chinese ? 0 : 1];

    internal void Consider(SpriteRenderer actor, int id, Vector2 point)
    {
        if (!actor.enabled || (candidate && actor.sortingOrder <= candidate.sortingOrder)) return;
        var bounds = actor.bounds;
        if (Mathf.Abs(point.x - bounds.center.x) > Mathf.Min(.5f, bounds.extents.x)
            || point.y < bounds.min.y || point.y > bounds.max.y) return;
        candidate = actor;
        candidateId = id;
    }

    internal bool Point(bool active, Vector2 point, bool pressed)
    {
        candidate = null;
        if (!active) return false;
        visits.Inspect(this, point);
        for (int i = 0; i < extras.Count; i++)
            Consider(extras[i], CasinoSession.PatronCount + i, point);
        if (pressed)
        {
            selected = candidate;
            selectedId = candidateId;
            expires = Time.unscaledTime + 5f;
        }
        return candidate != null;
    }

    internal bool Dismiss()
    {
        bool open = selected != null;
        selected = null;
        return open;
    }

    internal void DrawProfile(Camera camera, CasinoSession session)
    {
        if (selected && (!selected.enabled || Time.unscaledTime >= expires)) Dismiss();
        var actor = selected ? selected : candidate;
        if (!actor || !actor.enabled) return;
        var pos = camera.WorldToScreenPoint(actor.bounds.center + Vector3.up * actor.bounds.extents.y);
        float scale = Mathf.Clamp(Screen.height / 850f, .75f, 2f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        var old = GUI.matrix;
        GUI.matrix = old * Matrix4x4.Scale(new Vector3(scale, scale, 1));
        var color = GUI.color;
        try
        {
            float x = pos.x / scale, y = height - pos.y / scale;
            GUI.color = new Color32(94, 238, 219, 255);
            GUI.DrawTexture(new Rect(x - 8, y - 7, 16, 3), Texture2D.whiteTexture);
            if (!selected) return;
            int i = selectedId - CasinoSession.PatronCount;
            string name = i < 0 ? T(CasinoSession.PatronName(selectedId)) : LocalLine(extraNames[i]);
            string trait = i < 0 ? T(CasinoSession.PatronTrait(selectedId)) : LocalLine(traits[i]);
            string game = i < 0 ? session.FavouriteTable(selectedId) : games[i];
            var look = i < 0 ? CasinoCharacterArt.PatronLook(selectedId) : extraLooks[i];
            float left = Mathf.Clamp(x - 180, 6, width - 366);
            float top = Mathf.Clamp(y < 136 ? y + 90 : y - 131, 6, height - 124);
            GUI.DrawTexture(new Rect(left, top, 360, 118), Texture2D.whiteTexture);
            GUI.color = new Color32(17, 20, 34, 250);
            GUI.DrawTexture(new Rect(left + 2, top + 2, 356, 114), Texture2D.whiteTexture);
            GUI.color = Color.white;
            CasinoCharacterArt.DrawPortrait(new Rect(left + 10, top + 7, 55, 58), CasinoCharacterArt.SpriteFor(look), true);
            var style = new GUIStyle(GUI.skin.label) { font = NameFont, fontSize = 18, alignment = TextAnchor.MiddleLeft };
            style.normal.textColor = new Color32(255, 204, 100, 255);
            GUI.Label(new Rect(left + 75, top + 6, 280, 28), name + "   /   " + trait, style);
            style.fontSize = 15;
            style.normal.textColor = new Color32(106, 224, 211, 255);
            GUI.Label(new Rect(left + 75, top + 34, 280, 28), (Chinese ? "偏好  " : "Favorite  ") + T(session.TableName(game)), style);
            style.normal.textColor = Color.white;
            style.wordWrap = true;
            GUI.Label(new Rect(left + 12, top + 64, 336, 48), "“" + LocalLine(lines[selectedId]) + "”", style);
        }
        finally { GUI.color = color; GUI.matrix = old; }
    }
}
