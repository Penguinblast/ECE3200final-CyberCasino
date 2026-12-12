using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal static class PixelCasinoSkin
{
    internal static readonly Color32 Ink = new Color32(21, 21, 27, 255);
    internal static readonly Color32 Slate = new Color32(37, 33, 40, 255);
    internal static readonly Color32 Rule = new Color32(99, 71, 68, 255);
    internal static readonly Color32 Paper = new Color32(240, 229, 202, 255);
    internal static readonly Color32 Muted = new Color32(184, 170, 152, 255);
    internal static readonly Color32 Mint = new Color32(166, 200, 172, 255);
    internal static readonly Color32 Gold = new Color32(229, 183, 117, 255);
    internal static readonly Color32 Alert = new Color32(225, 147, 132, 255);
    internal static readonly Color32 Ticket = new Color32(225, 201, 161, 255);
    internal static readonly Color32 TicketInk = new Color32(77, 55, 51, 255);

    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Texture2D> imguiTextures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<(string, RectInt), Sprite> sprites = new Dictionary<(string, RectInt), Sprite>();
    static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
    static readonly int[] SuitRows = { 3, 2, 1, 0 }; // Game order: clubs, diamonds, hearts, spades.
    static readonly int[] DieRows = { 0, 4, 1, 2, 3 }; // Game order: plain, repeated, weighted, mechanical, digital.
    static Texture2D idle, hover, pressed;
    static Sprite buttonFace;

    internal static Texture2D Texture(string name)
    {
        if (!textures.TryGetValue(name, out var texture) || !texture)
        {
            texture = Resources.Load<Texture2D>("PixelCasino/" + name);
            textures[name] = texture;
        }
        return texture;
    }

    internal static Sprite Art(string name)
    {
        Texture2D texture = Texture(name);
        return texture ? Cell(name, new RectInt(0, 0, texture.width, texture.height)) : null;
    }

    static RectInt CardCell(string rank, int suit)
    {
        int column = Array.IndexOf(Ranks, rank);
        return column >= 0 && suit >= 0 && suit < SuitRows.Length
            ? new RectInt(column * 24, SuitRows[suit] * 33, 24, 33)
            : new RectInt(0, 132, 24, 33);
    }

    internal static Sprite Card(string rank, int suit) => Cell("Cards", CardCell(rank, suit));

    internal static void DrawCard(Rect area, string rank, int suit = 0) => DrawCell(area, "Cards", CardCell(rank, suit));

    internal static void DrawDie(Rect area, int value, int equipment) =>
        DrawCell(area, "DiceFaces", new RectInt((Mathf.Clamp(value, 1, 6) - 1) * 21, DieRows[Mathf.Clamp(equipment, 0, 4)] * 22, 21, 22));

    internal static void DrawDuck(Rect area, int number, int frame) =>
        DrawCell(area, "Ducks", new RectInt((number - 1) * 22, frame * 17, 22, 17));

    internal static Sprite Icon(int index) => Cell("Icons", new RectInt(index * 18, 0, 18, 18));

    internal static void DrawIcon(Rect area, int index) =>
        DrawCell(area, "Icons", new RectInt(index * 18, 0, 18, 18));

    static Sprite Cell(string name, RectInt cell)
    {
        var key = (name, cell);
        if (sprites.TryGetValue(key, out var sprite) && sprite) return sprite;
        var texture = Texture(name);
        if (!texture) return null;
        sprite = Sprite.Create(texture, new Rect(cell.x, texture.height - cell.yMax, cell.width, cell.height),
            new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        sprites[key] = sprite;
        return sprite;
    }

    internal static void DrawCell(Rect area, string name, RectInt cell)
    {
        var texture = Texture(name);
        if (!texture || Event.current.type != EventType.Repaint) return;
        var coords = new Rect((float)cell.x / texture.width, 1f - (float)cell.yMax / texture.height,
            (float)cell.width / texture.width, (float)cell.height / texture.height);
        GUI.DrawTextureWithTexCoords(area, texture, coords, true);
    }

    internal static void Draw(Rect area, string name, ScaleMode scale = ScaleMode.ScaleToFit)
    {
        var texture = Texture(name);
        if (texture && Event.current.type == EventType.Repaint) GUI.DrawTexture(area, texture, scale, true);
    }

    internal static void DrawCabinetArt(Rect area, string name, ScaleMode scale = ScaleMode.ScaleToFit)
    {
        Color previous = GUI.color;
        GUI.color = new Color(.55f, .55f, .55f, previous.a);
        Draw(area, name, scale);
        GUI.color = previous;
    }

    internal static bool DrawPaletteArt(Rect area, string name, ScaleMode scale = ScaleMode.ScaleToFit)
    {
        if (Event.current.type != EventType.Repaint) return Texture(name);
        var texture = ImguiTexture(name);
        if (!texture) return false;
        GUI.DrawTexture(area, texture, scale, true);
        return true;
    }

    internal static Texture2D ImguiTexture(string name)
    {
        var original = Texture(name);
        if (!original || QualitySettings.activeColorSpace != ColorSpace.Linear) return original;
        if (imguiTextures.TryGetValue(name, out var texture) && texture) return texture;

        // Compensate for the extra output gamma applied to IMGUI textures in linear color space.
        var pixels = original.GetPixels32();
        for (int i = 0; i < pixels.Length; i++) pixels[i] = ((Color)pixels[i]).linear;
        texture = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false)
        {
            name = original.name + " for IMGUI",
            filterMode = original.filterMode,
            wrapMode = original.wrapMode,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        imguiTextures[name] = texture;
        return texture;
    }

    internal static void AddTableBackdrop(Transform parent)
    {
        var backdrop = new GameObject("Room background", typeof(RectTransform), typeof(RawImage));
        var rect = (RectTransform)backdrop.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var image = backdrop.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = Texture("TableRoom");
        if (image.texture)
        {
            var aspect = backdrop.AddComponent<AspectRatioFitter>();
            aspect.aspectRatio = (float)image.texture.width / image.texture.height;
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
        else image.color = Ink;
    }

    internal static bool DrawTableFelt(Rect area) => DrawPaletteArt(area, "PokerFelt", ScaleMode.StretchToFill);

    // IMGUI's color multiplier is sampled in the project's output color space.
    internal static Color Tint(Color color) =>
        QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;

    internal static void StatusLamp(Rect area, Color color)
    {
        CasinoFeedOverlay.Fill(area, Ink);
        CasinoFeedOverlay.Fill(new Rect(area.x + 2, area.y + 2, area.width - 4, area.height - 4), color);
    }

    internal static void Frame(Rect area, Color surface)
    {
        var shadow = area;
        shadow.position += new Vector2(4, 5);
        CasinoFeedOverlay.Fill(shadow, new Color32(12, 11, 16, 220));
        CasinoFeedOverlay.Fill(new Rect(area.x + 5, area.y, area.width - 10, area.height), Rule);
        CasinoFeedOverlay.Fill(new Rect(area.x, area.y + 5, area.width, area.height - 10), Rule);
        CasinoFeedOverlay.Fill(new Rect(area.x + 2, area.y + 3, area.width - 4, area.height - 6), surface);
        CasinoFeedOverlay.Fill(new Rect(area.x + 10, area.y + 2, area.width - 20, 2), Gold);
    }

    internal static GUIStyle Button(int fontSize)
    {
        if (!idle)
        {
            idle = Bevel(new Color32(52, 44, 50, 255), Rule, Ink);
            hover = Bevel(new Color32(81, 58, 54, 255), Gold, Ink);
            pressed = Bevel(new Color32(70, 51, 47, 255), Gold, Ink);
        }
        var style = new GUIStyle
        {
            alignment = TextAnchor.MiddleCenter,
            margin = new RectOffset(4, 4, 4, 4),
            font = CasinoLanguage.UiFont,
            fontSize = fontSize,
            border = new RectOffset(3, 3, 3, 3),
            padding = new RectOffset(6, 6, 3, 3)
        };
        Set(style.normal, idle);
        Set(style.focused, hover);
        Set(style.hover, hover);
        Set(style.active, pressed);
        Set(style.onNormal, hover);
        Set(style.onHover, hover);
        Set(style.onActive, pressed);
        Set(style.onFocused, hover);
        return style;
    }

    static void Set(GUIStyleState style, Texture2D texture)
    {
        style.background = texture;
        style.textColor = Paper;
    }

    internal static void Skin(Image image)
    {
        if (!buttonFace)
        {
            var texture = Bevel(Color.white, new Color32(195, 184, 177, 255), new Color32(97, 85, 87, 255));
            buttonFace = Sprite.Create(texture, new Rect(0, 0, 9, 9), new Vector2(.5f, .5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }
        image.sprite = buttonFace;
        image.type = Image.Type.Sliced;
    }

    static Texture2D Bevel(Color32 fill, Color32 top, Color32 shadow)
    {
        const int size = 9;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Casino terminal button",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var colors = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool corner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
            colors[y * size + x] = corner ? new Color32(0, 0, 0, 0) : y >= size - 2 ? top : y < 2 || x == 0 || x == size - 1 ? shadow : fill;
        }
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        return texture;
    }
}
