using UnityEngine;

internal static class CasinoGear
{
    static Sprite icon;internal static Sprite Icon=>icon?icon:icon=Sprite.Create(Texture,new Rect(0,0,64,64),new Vector2(.5f,.5f));
    static Texture2D texture;
    static Texture2D Texture
    {
        get
        {
            if (texture)
                return texture;
            const int n = 64;
            texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var colors = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - 31.5f, dy = y - 31.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float edge = 24 + (Mathf.Cos(a * 10) > .25f ? 6 : 0);
                    colors[y * n + x] = r < edge && r > 11 ? new Color(.9f, .85f, .7f, 1) : Color.clear;
                }

            texture.SetPixels(colors);
            texture.Apply();
            return texture;
        }
    }

    internal static bool Button(Rect rect)
    {
        bool pressed = GUI.Button(rect, GUIContent.none);
        GUI.DrawTexture(new Rect(rect.x + 6, rect.y + 6, rect.width - 12, rect.height - 12), Texture, ScaleMode.ScaleToFit, true);
        return pressed;
    }
}
