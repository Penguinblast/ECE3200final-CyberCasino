using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CasinoChipStack : MonoBehaviour
{
    internal const int Capacity = 30;
    const int PerColumn = 10;
    const float ChipWidth = 24, ChipHeight = 15, Rise = 4;

    readonly List<Image> chips = new List<Image>(Capacity);
    int previous = -1;

    internal static int VisibleWalletChips(float amount) => VisibleCount(amount, 50);

    static int VisibleCount(float amount, int valuePerChip) =>
        Mathf.Clamp(Mathf.CeilToInt(amount / valuePerChip), 0, Capacity);

    internal static Sprite SpriteAt(int index) => PixelCasinoSkin.Art(
        index < PerColumn ? "RedChip" : index < 2 * PerColumn ? "GoldChip" : "JadeChip");

    internal static Rect ChipRect(int index) =>
        new Rect(index / PerColumn * ChipWidth, 42 - index % PerColumn * Rise, ChipWidth, ChipHeight);

    internal static void DrawWallet(Vector2 bottomLeft, int amount, float scale = 1) =>
        DrawStack(bottomLeft, VisibleWalletChips(amount), scale);

    internal static void Draw(Vector2 bottomLeft, int amount, float scale = 1) =>
        DrawStack(bottomLeft, VisibleCount(amount, 5), scale);

    static void DrawStack(Vector2 bottomLeft, int count, float scale)
    {
        if (Event.current.type != EventType.Repaint) return;
        for (int i = 0; i < count; i++)
        {
            Rect slot = ChipRect(i);
            var area = new Rect(bottomLeft.x + slot.x * scale, bottomLeft.y + (slot.y - 42) * scale,
                slot.width * scale, slot.height * scale);
            DrawChip(area, i);
        }
    }

    internal static void DrawChip(Rect area, int index = 0)
    {
        var sprite = SpriteAt(index);
        if (!sprite) return;
        Rect region = sprite.textureRect;
        Texture2D texture = sprite.texture;
        var uv = new Rect(region.x / texture.width, region.y / texture.height,
            region.width / texture.width, region.height / texture.height);
        GUI.DrawTextureWithTexCoords(area, texture, uv, true);
    }

    internal void SetAmount(int amount)
    {
        int count = VisibleCount(amount, 5);
        if (previous == count) return;
        previous = count;
        var rect = (RectTransform)transform;
        float scale = Mathf.Max(.1f, rect.rect.width / 48f);
        while (chips.Count < count)
        {
            int index = chips.Count;
            var token = new GameObject("Chip", typeof(RectTransform), typeof(Image));
            token.transform.SetParent(transform, false);
            var image = token.GetComponent<Image>();
            image.sprite = SpriteAt(index);
            image.raycastTarget = false;
            var position = image.rectTransform;
            position.anchorMin = position.anchorMax = position.pivot = new Vector2(0, 1);
            var slot = ChipRect(index);
            position.anchoredPosition = new Vector2(slot.x, 42 - slot.y) * scale;
            position.sizeDelta = slot.size * scale;
            chips.Add(image);
        }
        for (int i = 0; i < chips.Count; i++) chips[i].gameObject.SetActive(i < count);
    }

    internal static void Render(GameObject root, int amount)
    {
        if (!root) return;
        var stack = root.GetComponent<CasinoChipStack>();
        if (!stack) stack = root.AddComponent<CasinoChipStack>();
        stack.SetAmount(amount);
    }
}
