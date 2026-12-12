using UnityEngine;
using static CasinoLanguage;

internal sealed class RouletteWheelDisplay
{
    const float Arc = 360f / RouletteGame.PocketCount;
    static readonly Color Rim = PixelCasinoSkin.Gold;
    static readonly Color Ivory = PixelCasinoSkin.Paper;
    static readonly Color Link = PixelCasinoSkin.Mint;

    static readonly int Rotation = Shader.PropertyToID("_Rotation");
    Texture2D wheel, housing, sphere;
    RenderTexture rotorFrame;
    Material rotorMaterial;
    float renderedAngle = float.NaN;
    GUIStyle number;

    internal Texture RotorFrame => rotorFrame && rotorFrame.IsCreated() ? (Texture)rotorFrame : wheel;

    internal void UpdateRotor(float angle)
    {
        EnsureTextures();
        if (!rotorMaterial || !wheel) return;

        if (!rotorFrame)
        {
            rotorFrame = new RenderTexture(wheel.width, wheel.height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Centered roulette rotor",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
        }
        if (rotorFrame.IsCreated())
        {
            if (renderedAngle == angle) return;
        }
        else if (!rotorFrame.Create()) return;

        // Spin the UVs around the texture midpoint. Both layers keep the same UI rectangle.
        float radians = angle * Mathf.Deg2Rad;
        rotorMaterial.SetVector(Rotation, new Vector4(Mathf.Cos(radians), Mathf.Sin(radians), 0f, 0f));
        var previousTarget = RenderTexture.active;
        bool previousSrgbWrite = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear && rotorFrame.sRGB;
            Graphics.Blit(wheel, rotorFrame, rotorMaterial);
            renderedAngle = angle;
        }
        finally
        {
            GL.sRGBWrite = previousSrgbWrite;
            RenderTexture.active = previousTarget;
        }
    }

    internal int? Draw(Rect area, RouletteWheelMotion motion, int? result, bool choosing)
    {
        EnsureTextures();
        if (number == null)
        {
            number = new GUIStyle(GUI.skin.label)
            {
                font = UiFont, fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
            };
        }
        Vector2 center = area.center;
        Vector2 delta = Event.current.mousePosition - center;
        float radius = area.width * .5f;
        bool overTrack = delta.sqrMagnitude >= radius * radius * .34f &&
            delta.sqrMagnitude <= radius * radius;
        int highlight = overTrack
            ? RouletteWheelMotion.PocketAt(RouletteWheelMotion.AngleOf(new Vector2(delta.x, -delta.y)), motion.WheelAngle)
            : -1;

        if (Event.current.type == EventType.Repaint)
        {
            GUI.DrawTexture(area, housing, ScaleMode.StretchToFill, true);
            GUI.DrawTexture(area, RotorFrame, ScaleMode.StretchToFill, true);

            for (int i = 0; i < RouletteGame.PocketCount; i++)
            {
                Vector2 at = ScreenPoint(center, i * Arc + motion.WheelAngle, radius * .663f);
                number.normal.textColor = i == result ? Link : Ivory;
                GUI.Label(new Rect(at.x - 12f, at.y - 8f, 24f, 16f), i.ToString(), number);
            }

            if (result.HasValue) Marker(center, result.Value, motion.WheelAngle, radius, Link);
            else if (motion.Target.HasValue) Marker(center, motion.Target.Value, motion.WheelAngle, radius, Link);
            else if (choosing && overTrack) Marker(center, highlight, motion.WheelAngle, radius, Rim);

            if (motion.BallVisible)
            {
                Vector2 ball = motion.BallPosition;
                Vector2 point = center + new Vector2(ball.x, -ball.y) * (radius * .90f);
                DrawDisk(point + new Vector2(1.2f, 2.8f), 20f, new Color(0, 0, 0, .75f));
                GUI.DrawTexture(new Rect(point.x - 9f, point.y - 9f, 18f, 18f), sphere, ScaleMode.StretchToFill, true);
            }
        }

        if (choosing && overTrack && Event.current.type == EventType.MouseUp && Event.current.button == 0)
        {
            Event.current.Use();
            return highlight;
        }
        return null;
    }

    void Marker(Vector2 center, int pocket, float turn, float radius, Color color)
    {
        var marker = ScreenPoint(center, pocket * Arc + turn, radius * .825f);
        DrawDisk(marker, 9f, color);
    }

    static void DrawDisk(Vector2 center, float size, Color color)
    {
        float half = size / 2;
        CasinoFeedOverlay.Fill(new Rect(center.x - half + 2, center.y - half, size - 4, size), color);
        CasinoFeedOverlay.Fill(new Rect(center.x - half, center.y - half + 2, size, size - 4), color);
    }

    static Vector2 ScreenPoint(Vector2 center, float angle, float radius)
    {
        var world = RouletteWheelMotion.FromAngle(angle, radius);
        return center + new Vector2(world.x, -world.y);
    }

    internal static Color SectorColor(string pocketColor)
    {
        switch (pocketColor)
        {
            case RouletteGame.Red: return new Color32(184, 55, 63, 255);
            case RouletteGame.Black: return new Color32(37, 40, 48, 255);
            case RouletteGame.Gray: return new Color32(101, 125, 141, 255);
            default: return new Color32(32, 146, 105, 255);
        }
    }

    void EnsureTextures()
    {
        if (wheel) return;
        wheel = PixelCasinoSkin.ImguiTexture("RouletteRotor");
        housing = PixelCasinoSkin.ImguiTexture("RouletteCase");
        sphere = PixelCasinoSkin.ImguiTexture("RouletteBall");
        var shader = Resources.Load<Shader>("RouletteRotor");
        if (shader && shader.isSupported) rotorMaterial = new Material(shader);
    }

    static void Free(Object value){if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}
    internal void Dispose()
    {
        if (rotorMaterial) Free(rotorMaterial);
        if (rotorFrame)
        {
            rotorFrame.Release();
            Free(rotorFrame);
        }
    }
}
