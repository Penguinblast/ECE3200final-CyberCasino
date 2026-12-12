using UnityEngine;

internal static class DealerQteArt
{
    internal static readonly Color Green = new Color32(118, 232, 160, 255);
    internal static readonly Color Gold = new Color32(255, 207, 110, 255);
    internal static readonly Color Red = new Color32(255, 115, 110, 255);
    internal static readonly Color Dim = new Color32(120, 145, 151, 255);
    internal static readonly Color Track = new Color32(62, 84, 89, 255);
    internal static readonly Color Disk = new Color32(16, 35, 42, 255);
    const int Size = 96, Frames = 49;
    static Texture2D disk, ring, sweep, burst, check;
    static Sprite diskSprite, ringSprite, burstSprite, checkSprite;
    internal static Sprite DiskSprite => diskSprite ? diskSprite : diskSprite = ToSprite(DiskTexture);
    internal static Sprite RingSprite => ringSprite ? ringSprite : ringSprite = ToSprite(RingTexture);
    internal static Sprite BurstSprite => burstSprite ? burstSprite : burstSprite = ToSprite(BurstTexture);
    internal static Sprite CheckSprite => checkSprite ? checkSprite : checkSprite = ToSprite(CheckTexture);
    static Texture2D DiskTexture => disk ? disk : disk = DrawCircle(false, 1);
    static Texture2D RingTexture => ring ? ring : ring = DrawCircle(true, 1);
    static Texture2D SweepTexture => sweep ? sweep : sweep = DrawCircle(true, Frames);
    static Texture2D BurstTexture => burst ? burst : burst = CreateSymbol("QTE hit rays", (x, y) =>
    {
        float radius = Mathf.Sqrt(x * x + y * y);
        float direction = Mathf.Atan2(y, x) * 4f / Mathf.PI;
        float line = Mathf.Abs(direction - Mathf.Round(direction)) * radius * Mathf.PI / 4f;
        return Mathf.Clamp01(2f - line) * Mathf.Clamp01(radius - 34f) * Mathf.Clamp01(46f - radius);
    });
    static Texture2D CheckTexture => check ? check : check = CreateSymbol("QTE checkmark", (x, y) =>
    {
        var point = new Vector2(x, y);
        var corner = new Vector2(-6, -13);
        return Mathf.Clamp01(6 - Mathf.Min(LineDistance(point, new Vector2(-25, 4), corner),
            LineDistance(point, corner, new Vector2(27, 22))));
    });

    internal static readonly Color Hold = new Color32(100, 207, 255, 255);
    internal static readonly Color Repeat = new Color32(218, 152, 255, 255);
    static readonly Color Precision = new Color32(255, 151, 94, 255);

    static Color StepColor(DealerQte qte, int step) =>
        qte.IsHoldStep(step) || qte.Balancing ? Hold :
        qte.TapsRequired(step) == 3 ? Repeat : qte.IsPrecisionStep(step) ? Precision : Gold;

    internal static Color HintColor(DealerQte qte) => qte.Active ?
        (qte.InWindow ? Green : StepColor(qte, qte.Index)) :
        qte.Result == QteResult.Success ? Green : qte.Result == QteResult.Interrupted ? Dim : Red;

    internal static int KeycapCount(DealerQte qte)
    {
        int count = 0;
        for (int step = 0; step < qte.Count; step++) count += qte.TapsRequired(step);
        return count;
    }

    internal static void Keycap(DealerQte qte, int index, out char key, out Color color, out float fill, out bool complete)
    {
        int step = 0;
        while (index >= qte.TapsRequired(step))
        {
            index -= qte.TapsRequired(step);
            step++;
        }
        key = qte.Key(step);
        bool current = step == qte.Index;
        complete = step < qte.Index || current && index < qte.TapsCompleted;
        bool waitingForPress = current && index == qte.TapsCompleted;
        color = complete ? Green : waitingForPress ? HintColor(qte) : Color.Lerp(Dim, StepColor(qte, step), .45f);
        fill = complete ? 1f : waitingForPress && qte.Active ? qte.Progress : .18f;
    }

    internal static float KeyScale(float pulse) => 1 + Mathf.Sin((1 - pulse) * 7f) * pulse * .38f - pulse * pulse * .16f;

    internal static float KeyShake(DealerQte qte, int cap) =>
        qte.Failed && cap == qte.KeycapIndex ? Mathf.Sin((1 - qte.ResultPulse) * 27f) * qte.ResultPulse * 9f : 0;

    internal static Color KeyFace(Color color, float pulse, bool complete) =>
        Color.Lerp(Disk, color, (complete ? .19f : 0) + pulse * .67f);

    internal static Rect KeyCheck(Rect key)
    {
        float unit = key.width / 64;
        return new Rect(key.x + 36 * unit, key.y + 9 * unit, 18 * unit, 18 * unit);
    }

    internal static void Draw(Rect card, DealerQte qte)
    {
        if (!qte.Visible || Event.current.type != EventType.Repaint) return;
        PixelCasinoSkin.Frame(card, Disk);
        if (!qte.Active && qte.ResultPulse > 0)
            CasinoFeedOverlay.Fill(new Rect(card.x + 5, card.y + 3, card.width - 10, 3),
                Transparent(HintColor(qte), qte.ResultPulse));
        var style = new GUIStyle(GUI.skin.label) { font = CasinoLanguage.UiFont, alignment = TextAnchor.MiddleCenter, fontSize = 19 };
        GUI.Label(new Rect(card.x, card.y + 6, card.width, 28), qte.Title, style);
        Color old = GUI.color;
        int count = KeycapCount(qte);
        float spacing = Mathf.Min(76, (card.width - 16) / count);
        float size = Mathf.Min(64, spacing - 8);
        for (int i = 0; i < count; i++)
        {
            Keycap(qte, i, out char key, out Color color, out float fill, out bool complete);
            float pulse = qte.KeyPulse(i);
            var center = new Vector2(card.center.x + (i - (count - 1) * .5f) * spacing + KeyShake(qte, i), card.y + 68);
            var rect = Centered(center, size * KeyScale(pulse));
            if (pulse > 0)
            {
                GUI.color = Transparent(color, pulse);
                GUI.DrawTexture(Centered(center, size * (1.13f + .46f * (1 - pulse))), BurstTexture);
            }
            GUI.color = Track;
            GUI.DrawTexture(rect, DiskTexture);
            GUI.color = KeyFace(color, pulse, complete);
            GUI.DrawTexture(new Rect(rect.x + 6, rect.y + 6, rect.width - 12, rect.height - 12), DiskTexture);
            GUI.color = color;
            int frame = Mathf.RoundToInt(fill * (Frames - 1));
            GUI.DrawTextureWithTexCoords(rect, SweepTexture, new Rect(frame / (float)Frames, 0, 1f / Frames, 1));
            style.fontSize = 26;
            GUI.color = Color.Lerp(color, Color.white, pulse);
            GUI.Label(rect, key.ToString(), style);
            if (complete)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(KeyCheck(rect), CheckTexture);
            }
        }
        style.fontSize = 20;
        GUI.color = HintColor(qte);
        GUI.Label(new Rect(card.x, card.y + 106, card.width, 25), qte.Hint, style);
        GUI.color = old;
        if (qte.Balancing)
        {
            var meter = new Rect(card.x + 28, card.y + 87, card.width - 56, 11);
            CasinoFeedOverlay.Fill(meter, Track);
            CasinoFeedOverlay.Fill(new Rect(meter.x + meter.width * .42f, meter.y, meter.width * .26f, meter.height), Green);
            CasinoFeedOverlay.Fill(new Rect(meter.x + meter.width * qte.Level - 2, meter.y - 3, 4, 17), Color.white);
            CasinoFeedOverlay.Fill(new Rect(meter.x, meter.yMax + 3, meter.width * qte.ControlProgress, 3), Green);
        }
        if (qte.Active && qte.NeedsHold && qte.HoldProgress > 0)
            CasinoFeedOverlay.Fill(new Rect(card.center.x - 45, card.y + 134, 90 * qte.HoldProgress, 3), Hold);
    }

    internal static Color Transparent(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    static Rect Centered(Vector2 center, float size) => new Rect(center.x - size / 2, center.y - size / 2, size, size);

    static float LineDistance(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 line = end - start;
        return Vector2.Distance(point, start + line * Mathf.Clamp01(Vector2.Dot(point - start, line) / line.sqrMagnitude));
    }

    static Texture2D CreateSymbol(string name, System.Func<float, float, float> coverage)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(255 * coverage(x - Size / 2f, y - Size / 2f)));
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Sprite ToSprite(Texture2D texture) =>
        Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f));

    static Texture2D DrawCircle(bool hollow, int frames)
    {
        var texture = new Texture2D(Size * frames, Size, TextureFormat.RGBA32, false)
        {
            name = "QTE countdown",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[Size * Size * frames];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float dx = x + .5f - Size / 2f, dy = y + .5f - Size / 2f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float alpha = Mathf.Clamp01(Size / 2f - 1 - radius);
            if (hollow) alpha *= Mathf.Clamp01(radius - 38);
            float angle = (Mathf.Atan2(dx, dy) / (2 * Mathf.PI) + 1) % 1;
            for (int frame = 0; frame < frames; frame++)
            {
                if (frames != 1 && (frame == 0 || angle >= frame / (float)(frames - 1))) continue;
                pixels[y * Size * frames + frame * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
