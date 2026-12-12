using UnityEngine;
using static CasinoLanguage;

// Draw in screen pixels so that brackets stay crisp at both camera magnifications.
internal sealed class CasinoFeedOverlay
{
    static readonly Color Mint = PixelCasinoSkin.Mint;
    static readonly Color Amber = PixelCasinoSkin.Gold;
    GUIStyle label;
    GUIStyle exitLabel;

    static float Scale => Mathf.Max(0.5f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
    static Color Accent(CasinoAnchor node) =>
        node && (node.anchorId == "room.office" || node.anchorId == "device.computer" ||
            node.anchorId == "device.merchant") ? Amber : Mint;

    internal static void Fill(Rect area, Color color)
    {
        if (area.width <= 0 || area.height <= 0) return;
        var original = GUI.color;
        GUI.color = PixelCasinoSkin.Tint(color);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = original;
    }

    static Rect ScreenRect(Camera camera, Rect world)
    {
        Vector3 min = camera.WorldToScreenPoint(world.min);
        Vector3 max = camera.WorldToScreenPoint(world.max);
        return Rect.MinMaxRect(min.x, Screen.height - max.y, max.x, Screen.height - min.y);
    }

    internal void DrawRoomShade(Camera camera, CasinoAnchor room, float light)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect area = ScreenRect(camera, room.HitRect);
        Fill(area, new Color(0.015f, 0.028f, 0.045f, Mathf.Lerp(0.57f, 0.02f, light)));
    }

    internal void DrawLobbyReturn(Rect area, bool hover)
    {
        if (Event.current.type != EventType.Repaint) return;
        Fill(area, new Color(.012f, .023f, .033f, hover ? .15f : .52f));
        if (hover) Brackets(area, Amber);
    }

    internal void DrawRoomExit(Rect bounds, string arrow, bool overHall)
    {
        bool hover = overHall || bounds.Contains(Event.current.mousePosition);
        var accent = hover ? Amber : Mint;
        Fill(bounds, new Color32(23, 27, 34, 242));
        Brackets(bounds, accent);
        if (exitLabel == null)
            exitLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        exitLabel.font = UiFont;
        exitLabel.fontSize = Mathf.Max(12, Mathf.RoundToInt(bounds.height * .62f));
        exitLabel.normal.textColor = accent;
        GUI.Label(bounds, arrow, exitLabel);
        if (hover) Caption(bounds, Chinese ? "赌场大厅" : "Casino lobby", accent);
    }

    internal void DrawOutside(Camera camera, Rect room, float opacity)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect r = ScreenRect(camera, room);
        var shade = new Color(0.012f, 0.023f, 0.033f, opacity * 0.22f);
        Fill(new Rect(0, 0, Screen.width, r.yMin), shade);
        Fill(new Rect(0, r.yMax, Screen.width, Screen.height - r.yMax), shade);
        Fill(new Rect(0, r.yMin, r.xMin, r.height), shade);
        Fill(new Rect(r.xMax, r.yMin, Screen.width - r.xMax, r.height), shade);
    }

    void Brackets(Rect r, Color color)
    {
        float thickness = Mathf.Max(2f, Mathf.Round(2 * Scale));
        float arm = Mathf.Min(15f * Scale, Mathf.Min(r.width, r.height) * 0.32f);
        for (int i = 0; i < 4; i++)
        {
            bool right = (i & 1) != 0, bottom = (i & 2) != 0;
            float x = right ? r.xMax : r.xMin, y = bottom ? r.yMax : r.yMin;
            Fill(new Rect(right ? x - arm : x, bottom ? y - thickness : y, arm, thickness), color);
            Fill(new Rect(right ? x - thickness : x, bottom ? y - arm : y, thickness, arm), color);
        }
    }

    internal void DrawBeacon(Camera camera, CasinoAnchor device, string caption = null)
    {
        Rect r = ScreenRect(camera, device.HitRect);
        Color color = Accent(device);
        color.a = 0.38f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
        Brackets(r, color);
        if (!string.IsNullOrEmpty(caption)) Caption(r, caption, Amber);
    }

    internal void DrawSelection(Camera camera, CasinoAnchor node)
    {
        Rect r = ScreenRect(camera, node.HitRect);
        Color color = Accent(node);
        Fill(r, new Color(color.r, color.g, color.b, 0.075f));
        Brackets(r, color);
        Caption(r, T(node.displayName).ToUpperInvariant(), color);
    }

    internal void DrawPatron(Camera camera, SpriteRenderer actor, string name)
    {
        Vector3 pos = camera.WorldToScreenPoint(actor.bounds.center + Vector3.up * actor.bounds.extents.y);
        Caption(new Rect(pos.x - 2, Screen.height - pos.y, 4, 4), name, new Color32(255, 205, 108, 255));
    }

    void Caption(Rect target, string title, Color color)
    {
        float s = Scale;
        if (label == null) label = new GUIStyle(GUI.skin.label) { font = UiFont, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        label.fontSize = Mathf.Max(9, Mathf.RoundToInt(13 * s));
        label.normal.textColor = color;
        float w = label.CalcSize(new GUIContent(title)).x + 20f * s, h = 24f * s;
        float y = target.yMin - h - 5f * s;
        if (y < 60f * s) y = target.yMax + 5 * s;
        var box = new Rect(Mathf.Clamp(target.center.x - w / 2f, 0f, Screen.width - w), y, w, h);
        Fill(box, new Color32(34, 27, 33, 247));
        Fill(new Rect(box.x, box.y, 2f * s, h), color);
        GUI.Label(box, title, label);
    }

    internal void DrawConnection(Camera camera, CasinoAnchor node, float t)
    {
        t = Mathf.Clamp01(t);
        var color = Accent(node);
        Rect viewport = camera.pixelRect;
        viewport.y = Screen.height - viewport.yMax;
        float wave = Mathf.Sin(Mathf.PI * t);
        Fill(viewport, new Color(0.11f, 0.065f, 0.072f, wave * 0.35f));
        float y = viewport.yMin + t * viewport.height;
        Fill(new Rect(viewport.x, y, viewport.width, Mathf.Max(2f, Scale * 3f)),
             new Color(color.r, color.g, color.b, wave * 0.65f));
        Rect target = node ? ScreenRect(camera, node.HitRect) :
            new Rect(viewport.center.x - 72 * Scale, viewport.center.y - 32 * Scale, 144 * Scale, 64 * Scale);
        Brackets(target, color);
        float barY = target.center.y;
        Fill(new Rect(target.xMin, barY, target.width, 4f * Scale), new Color32(36, 27, 34, 224));
        for (int step = 0; step < 12; step++)
        {
            float width = target.width / 12f;
            float fill = Mathf.Clamp01(t * 12 - step) * width;
            Fill(new Rect(target.xMin + step * width, barY, fill - Scale, 4f * Scale), color);
        }
        Caption(target, node ? F("CONNECTING  {0}%", Mathf.FloorToInt(t * 100)) : T("FLOOR FEED"), color);
    }
}
