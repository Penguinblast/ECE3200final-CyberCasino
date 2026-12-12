using UnityEngine;

// IMGUI terminals share the lobby palette. Nine-slicing keeps the corner pixels crisp at any width.
internal static class CasinoControls
{
    internal enum Kind { Normal, Primary, Danger, Back }
    static readonly Color32 Ink = new Color32(14, 25, 33, 255);
    static readonly Color32 Paper = new Color32(235, 239, 225, 255);
    static readonly Color32[] accents = {
        new Color32(100, 150, 151, 255), new Color32(112, 225, 193, 255),
        new Color32(248, 149, 139, 255), new Color32(174, 185, 184, 255)
    };
    static readonly GUIStyle[,] styles = new GUIStyle[4, 40];
    static readonly Texture2D[,] backgrounds = new Texture2D[4, 3];

    internal static GUIStyle Button(int size, Kind kind = Kind.Normal)
    {
        size = Mathf.Clamp(size, 1, 39);
        int k = (int)kind;
        if (styles[k, size] != null && backgrounds[k, 0]) return styles[k, size];
        var style = new GUIStyle(GUI.skin.button) {
            font = CasinoLanguage.UiFont, fontSize = size, alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(5, 5, 5, 5), wordWrap = true
        };
        style.normal.background = Background(kind, 0);
        style.hover.background = style.focused.background = Background(kind, 1);
        style.active.background = Background(kind, 2);
        style.normal.textColor = kind == Kind.Primary ? Ink : kind == Kind.Danger ? accents[k] : Paper;
        style.hover.textColor = style.focused.textColor = style.active.textColor = Ink;
        return styles[k, size] = style;
    }

    static Texture2D Background(Kind kind, int state)
    {
        int k = (int)kind;
        if (backgrounds[k, state]) return backgrounds[k, state];
        Color32 edge = accents[k];
        Color fill = state == 2 ? Color.Lerp(edge, Paper, .5f) :
            state == 1 || kind == Kind.Primary ? (Color)edge : Color.Lerp(Ink, edge, .13f);
        var tex = new Texture2D(12, 12, TextureFormat.RGBA32, false) {
            hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[144];
        for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
            {
                int cut = Mathf.Min(x + y, 22 - x - y);
                pixels[y * 12 + x] = cut < 3 ? new Color32(0, 0, 0, 0) :
                    cut == 3 || x == 0 || x == 11 || y == 0 || y == 11 ? edge : (Color32)fill;
            }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return backgrounds[k, state] = tex;
    }
}
