using UnityEngine;

public sealed partial class CasinoConsole
{
    static void DrawTaskRoomFrame(Rect area, bool mirror, Color accent)
    {
        var casing = mirror ? new Color32(34, 67, 66, 255) : new Color32(77, 55, 48, 255);
        var lining = mirror ? new Color32(23, 38, 40, 255) : new Color32(45, 34, 37, 255);
        var surface = mirror ? new Color32(21, 29, 33, 255) : new Color32(33, 28, 32, 255);

        CutPlate(Offset(area, 4, 5), 16, new Color32(9, 10, 14, 208));
        CutPlate(area, 16, casing);
        CutPlate(Inset(area, 2), 14, Ink);
        CutPlate(Inset(area, 6), 10, lining);
        CutPlate(Inset(area, 9), 8, surface);
        CutPlate(new Rect(10, 10, area.width - 20, 81), 7, lining);

        Color rim = Color.Lerp(casing, accent, .6f);
        Fill(new Rect(23, 1, 114, 2), rim);
        Fill(new Rect(141, 1, area.width - 282, 1), casing);
        Fill(new Rect(area.xMax - 137, 1, 114, 2), rim);
        Fill(new Rect(24, area.yMax - 3, 94, 2), casing);
        Fill(new Rect(area.xMax - 118, area.yMax - 3, 94, 2), casing);

        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? 12 : area.xMax - 17;
            DrawMount(x, 12, rim, mirror);
            DrawMount(x, area.yMax - 17, rim, mirror);
            for (int i = 0; i < 3; i++)
                Fill(new Rect(side == 0 ? 3 : area.xMax - 5, 108 + i * 7, 2, 4), rim);
        }

        CutPlate(new Rect(19, 105, 301, 396), 9, lining);
        DrawTaskRecess(new Rect(26, 116, 282, 146), accent);
        Fill(new Rect(28, 345, 280, 1), casing);
        Fill(new Rect(28, 345, 22, 2), rim);

        Fill(new Rect(22, 91, area.width - 44, 1), casing);
        Fill(new Rect(22, 91, 86, 2), rim);
        Fill(new Rect(335, 96, 1, 393), casing);
        Fill(new Rect(335, 96, 3, 13), rim);
        Fill(new Rect(335, 480, 3, 9), rim);
    }

    static void DrawMount(float x, float y, Color color, bool mirror)
    {
        Fill(new Rect(x, y, 5, 5), color);
        Fill(new Rect(x + 1, y + 1, 3, 3), Ink);
        Fill(mirror ? new Rect(x + 2, y + 1, 1, 3) : new Rect(x + 1, y + 2, 3, 1), color);
    }

    static void DrawTaskRecess(Rect area, Color accent)
    {
        CutPlate(area, 7, Color.Lerp(Slate, accent, .23f));
        CutPlate(Inset(area, 2), 5, Ink);
        Fill(new Rect(area.x + 13, area.y + 3, 43, 1), Color.Lerp(Slate, accent, .42f));
        Fill(new Rect(area.xMax - 56, area.yMax - 4, 43, 1), Color.Lerp(Slate, accent, .42f));
    }

    static void DrawTaskMetrics(Rect area, Color accent, float firstDivider, float secondDivider = 0)
    {
        DrawTaskRecess(area, accent);
        Fill(new Rect(firstDivider, area.y + 12, 1, area.height - 24), Color.Lerp(Slate, accent, .22f));
        if (secondDivider > 0)
            Fill(new Rect(secondDivider, area.y + 12, 1, area.height - 24), Color.Lerp(Slate, accent, .22f));
    }

    bool TaskButton(Rect rect, string label, Color accent, bool primary = false, bool selected = false)
    {
        bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        Color edge = Color.Lerp(Rule, accent, primary || hovered || selected ? .82f : .36f);
        Color face = primary ? (hovered ? Paper : accent) :
            hovered || selected ? Color.Lerp(Slate, accent, .19f) : Slate;
        CutPlate(Offset(rect, 2, 2), 6, Ink);
        CutPlate(rect, 6, edge);
        CutPlate(Inset(rect, 2), 4, face);
        Fill(new Rect(rect.x + 9, rect.y + 2, Mathf.Min(rect.width - 18, 27), 1),
            primary ? Paper : edge);
        if (selected)
            Fill(new Rect(rect.center.x - 15, rect.yMax - 2, 30, 2), accent);
        Text(Inset(rect, 6), label, primary ? 18 : 16, primary ? Ink : Paper, true, TextAnchor.MiddleCenter);
        return GUI.Button(rect, GUIContent.none, hitArea);
    }

    static void CutPlate(Rect area, int corner, Color color)
    {
        // Three pixel steps give the face a bevel without stretching corner art.
        int step = Mathf.Max(1, corner / 3);
        Fill(new Rect(area.x, area.y + corner, area.width, area.height - 2 * corner), color);
        for (int i = 0; i < corner; i += step)
        {
            int height = Mathf.Min(step, corner - i);
            int inset = corner - i;
            Fill(new Rect(area.x + inset, area.y + i, area.width - 2 * inset, height), color);
            Fill(new Rect(area.x + inset, area.yMax - i - height, area.width - 2 * inset, height), color);
        }
    }

    static Rect Inset(Rect rect, float margin) =>
        new Rect(rect.x + margin, rect.y + margin, rect.width - margin * 2, rect.height - margin * 2);

    static Rect Offset(Rect rect, float x, float y) => new Rect(rect.x + x, rect.y + y, rect.width, rect.height);
}
