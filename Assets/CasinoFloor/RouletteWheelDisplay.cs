using UnityEngine;
using static CasinoLanguage;

internal sealed class RouletteWheelDisplay
{
    const float Arc = 360f / RouletteGame.PocketCount;
    static readonly Color Rim = new Color32(207, 151, 79, 255);
    static readonly Color Ivory = new Color32(247, 233, 193, 255);
    static readonly Color Link = new Color32(107, 252, 226, 255);

    static readonly int Rotation = Shader.PropertyToID("_Rotation");
    Texture2D wheel, housing, sphere, disk;
    RenderTexture rotorFrame;
    Material rotorMaterial;
    float renderedAngle = float.NaN;
    GUIStyle number;

    internal Texture RotorFrame => rotorFrame && rotorFrame.IsCreated() ? (Texture)rotorFrame : wheel;

    internal void UpdateRotor(float angle)
    {
        EnsureTextures();
        if (!rotorMaterial) return;

        if (!rotorFrame)
        {
            rotorFrame = new RenderTexture(wheel.width, wheel.height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Centered roulette rotor",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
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
                Vector2 at = ScreenPoint(center, i * Arc + motion.WheelAngle, radius * .842f);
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
        var marker = ScreenPoint(center, pocket * Arc + turn, radius * .94f);
        DrawDisk(marker, 9f, color);
    }

    void DrawDisk(Vector2 center, float size, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size / 2f, center.y - size / 2f, size, size), disk);
        GUI.color = previous;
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
        wheel = DialTexture();
        var shader = Resources.Load<Shader>("RouletteRotor");
        if (shader && shader.isSupported) rotorMaterial = new Material(shader);
        housing = BuildDialTexture(housingOnly: true);
        sphere = BallTexture(illuminated: true);
        disk = BallTexture(illuminated: false);
    }

    static Texture2D DialTexture() => BuildDialTexture(housingOnly: false);

    static Texture2D BuildDialTexture(bool housingOnly)
    {
        const int size = 640;
        const float rimEdge = .905f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = housingOnly ? "Fixed roulette rail" : "33-pocket roulette rotor",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var p = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
            float r = p.magnitude;
            float angle = RouletteWheelMotion.AngleOf(p);
            float metal = .77f + .18f * Mathf.Cos((angle + 48f) * Mathf.Deg2Rad);
            int pocket = RouletteWheelMotion.PocketAt(angle, 0f);
            Color color;
            if (r > .998f || (housingOnly && r < rimEdge) || (!housingOnly && r >= rimEdge)) continue;
            if (r > .966f) color = Rim * metal;
            else if (r > .942f) color = new Color32(62, 39, 28, 255);
            else if (r > .904f) color = Color.Lerp(new Color32(79, 49, 30, 255), Rim, Mathf.SmoothStep(0f, 1f, (.942f - r) / .038f) * .55f);
            else if (r > .773f) color = SectorColor(RouletteGame.PocketColor(pocket)) * (metal + .06f);
            else if (r > .756f) color = Rim * metal;
            else if (r > .502f)
            {
                float divider = Mathf.Abs(Mathf.DeltaAngle(angle, pocket * Arc));
                color = divider > Arc * .47f ? Rim * metal :
                    Color.Lerp(SectorColor(RouletteGame.PocketColor(pocket)) * .48f,
                        SectorColor(RouletteGame.PocketColor(pocket)) * .88f, (r - .502f) / .254f);
            }
            else if (r > .474f || (r > .273f && r < .291f)) color = Rim * metal;
            else if (r > .163f) color = new Color32((byte)(65 * metal), (byte)(34 * metal), (byte)(26 * metal), 255);
            else if (r > .129f) color = Rim * metal;
            else color = Color.Lerp(new Color32(75, 47, 28, 255), new Color32(234, 182, 108, 255), .9f - r * 4f);

            color.a = Mathf.Clamp01((1f - r) * 280f);
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Texture2D BallTexture(bool illuminated)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = illuminated ? "Roulette ball" : "Roulette marker" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var p = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
            float a = Mathf.Clamp01((.97f - p.magnitude) * 13f);
            float light = Mathf.Clamp01(.82f - Vector2.Distance(p, new Vector2(-.28f, .37f)) * .48f);
            Color color = illuminated ? Color.Lerp(new Color32(119, 104, 89, 255), Color.white, light + .2f) : Color.white;
            color.a = a;
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static void Free(Object value){if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}
    internal void Dispose()
    {
        if (wheel) Free(wheel);
        if (housing) Free(housing);
        if (sphere) Free(sphere);
        if (disk) Free(disk);
        if (rotorMaterial) Free(rotorMaterial);
        if (rotorFrame)
        {
            rotorFrame.Release();
            Free(rotorFrame);
        }
    }
}
