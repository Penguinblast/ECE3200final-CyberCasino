using UnityEngine;

// Small, point-filtered overlays shared by the canvas and IMGUI tables.
internal static class CasinoTableArt
{
    static Sprite recipient, star;
    internal static Sprite Recipient => recipient ? recipient : recipient = SpriteFor(BuildGlow());
    internal static Sprite DealerStar => star ? star : star = SpriteFor(BuildStar());

    static Sprite SpriteFor(Texture2D texture)
    {
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    static Texture2D Pixels(string name, int w, int h, Color32[] pixels)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // Swap the steel cabinet's indexed colors for the slot casing and roulette brass.
    internal static Texture2D WarmCabinet(Texture2D source)
    {
        var pixels = source.GetPixels32();
        for (int i = 0; i < pixels.Length; i++) pixels[i] = CabinetColor(pixels[i]);
        return Pixels("Copper cabinet", source.width, source.height, pixels);
    }

    static Color32 CabinetColor(Color32 c)
    {
        switch ((c.r << 16) | (c.g << 8) | c.b)
        {
            case 0x13222e: return new Color32(39, 28, 34, c.a);
            case 0x365661: return new Color32(93, 56, 63, c.a);
            case 0x729497: return new Color32(192, 138, 83, c.a);
            case 0x273f49: return new Color32(61, 41, 42, c.a);
            case 0x182f38: return new Color32(87, 69, 76, c.a);
            case 0x23434a: return new Color32(114, 88, 88, c.a);
            case 0x9f8658: return new Color32(230, 185, 122, c.a);
            default: return c;
        }
    }

    static Texture2D BuildGlow()
    {
        const int w = 83, h = 19;
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float r = new Vector2((x - 41) / 41f, (y - 9) / 9f).magnitude;
            if (r >= 1) continue;
            float light = Mathf.Clamp01(1 - Mathf.Abs(r - .73f) / .27f);
            pixels[y * w + x] = light > .79f ? new Color32(255, 246, 174, 255)
                : new Color32(255, 191, 69, (byte)(light * 180 + (r < .73f ? 80 : 0)));
        }
        return Pixels("Deal light", w, h, pixels);
    }

    static Texture2D BuildStar()
    {
        // Half of a fifteen-pixel five-point star, mirrored around the center.
        string[] rows = {
            "       #", "      #+", "      #+", "     #+o", "#####+oo",
            "#++++ooo", " #+ooooo", "  #+oooo", "   #oooo", "   #oooo",
            "  #+ooo+", "  #oo+# ", "  #+#   ", "  ##    ", "        "
        };
        var pixels = new Color32[15 * 15];
        for (int y = 0; y < 15; y++)
        for (int x = 0; x < 15; x++)
        {
            char c = rows[y][Mathf.Min(x, 14 - x)];
            if (c == ' ') continue;
            pixels[(14 - y) * 15 + x] = c == '#' ? new Color32(96, 44, 23, 255)
                : c == '+' ? new Color32(255, 205, 91, 255) : new Color32(255, 131, 27, 255);
        }
        return Pixels("Dealer star", 15, 15, pixels);
    }

    // Draw once in PokerFelt's native 344 x 144 grid. Keep the play area clear.
    internal static Texture2D BuildInlay()
    {
        const int w = 344, h = 144;
        var pixels = new Color32[w * h];
        var brass = new Color32(219, 161, 91, 255);
        var gleam = new Color32(255, 217, 144, 255);
        var seam = new Color32(136, 163, 120, 160);
        var stain = new Color32(20, 17, 24, 140);
        void Dot(int x, int y, Color32 color) => pixels[(h - 1 - y) * w + x] = color;
        void Diamond(int x, int y, int radius, Color32 edge, Color32 face)
        {
            for (int i = -radius; i <= radius; i++)
            for (int j = -radius; j <= radius; j++)
            {
                int d = Mathf.Abs(i) + Mathf.Abs(j);
                if (d <= radius) Dot(x + i, y + j, d == radius ? edge : face);
            }
        }

        for (int x = 61; x <= 282; x++)
        {
            Dot(x, 14, brass);
            Dot(x, 18, stain);
            Dot(x, 113, stain);
            Dot(x, 126, new Color32(160, 94, 62, 255));
            Dot(x, 130, stain);
            if (x % 5 < 3 && x >= 77 && x <= 266)
            {
                Dot(x, 32, seam);
                Dot(x, 100, seam);
            }
        }
        for (int side = 0; side < 2; side++)
        {
            int Mirror(int x) => side == 0 ? x : w - 1 - x;
            for (int i = 0; i < 24; i++)
            {
                if (i % 5 >= 3) continue;
                Dot(Mirror(76 - i), 32 + i, seam);
                Dot(Mirror(76 - i), 100 - i, seam);
                Dot(Mirror(48), 55 + i, seam);
            }
            for (int i = 0; i < 4; i++)
            {
                int x = Mirror(67 + i * 30);
                Diamond(x, 9, 2, stain, brass);
                Diamond(x, 128, 3, stain, brass);
                Dot(x, 127, gleam);
            }
            Diamond(Mirror(36), 66, 5, seam, new Color32(47, 83, 69, 255));
            Diamond(Mirror(36), 66, 2, seam, brass);
            Diamond(Mirror(16), 69, 3, stain, brass);
            for (int i = 0; i < 3; i++) Diamond(Mirror(169 - 6 * i), 100, 2 - i, brass, gleam);
        }
        return Pixels("Brass and stitching", w, h, pixels);
    }
}
