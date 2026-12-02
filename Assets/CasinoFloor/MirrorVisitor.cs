using System.Collections.Generic;
using UnityEngine;

internal sealed class MirrorVisitor
{
    readonly SpriteRenderer guest;
    readonly Sprite[] appearances = new Sprite[3];
    readonly Vector2 mirror;
    readonly Vector2 doorway = new Vector2(7.7f, -8.86f);
    Vector2 start;
    int index = -1;
    float arrival, toss;
    bool wasAccepted;

    internal MirrorVisitor(Transform controller, Dictionary<string, CasinoAnchor> nodes)
    {
        for (int i = 0; i < appearances.Length; i++)
            appearances[i] = nodes["npc.guest" + (i + 1)].GetComponent<SpriteRenderer>().sprite;
        mirror = nodes["device.mirror"].transform.position;
        var patron = new GameObject("Visiting patron");
        patron.transform.SetParent(controller, false);
        guest = patron.AddComponent<SpriteRenderer>();
        guest.sharedMaterial = nodes["npc.guest1"].GetComponent<SpriteRenderer>().sharedMaterial;
    }

    internal void Update(int nextIndex, bool accepted, float dt)
    {
        if (index != nextIndex)
        {
            index = nextIndex;
            guest.sprite = appearances[index % appearances.Length];
            // Returning visitors keep their appearance across visits.
            guest.color = index < 3 ? Color.white : new Color(0.86f, 0.97f, 0.83f);
            start = doorway;
            arrival = 0f;
            toss = 1f;
        }
        float before = arrival;
        arrival = Mathf.MoveTowards(arrival, 1f, dt * 0.52f);
        Vector2 stop = mirror + Vector2.down * 1.12f;
        Vector2 corner = new Vector2(stop.x, doorway.y);
        Vector2 position = arrival < 0.70f
            ? Vector2.Lerp(start, corner, arrival / 0.70f)
            : Vector2.Lerp(corner, stop, (arrival - 0.70f) / 0.30f);
        if (arrival < 1f) position.y += Mathf.Sin(arrival * 46f) * 0.045f;
        guest.transform.position = position;
        guest.sortingOrder = Mathf.RoundToInt((-position.y + 0.45f) * 24);
        if ((before < 1f && arrival >= 1f) || (accepted && !wasAccepted)) toss = 0f;
        wasAccepted = accepted;
        toss = Mathf.MoveTowards(toss, 1f, dt / 1.1f);
    }

    internal void DrawCoins(Camera camera)
    {
        if (toss >= 1f || !guest.sprite) return;
        for (int i = 0; i < 3; i++)
        {
            float t = (toss - i * 0.12f) / 0.74f;
            if (t < 0f || t > 1f) continue;
            Vector2 p = Vector2.Lerp(guest.transform.position, mirror + Vector2.down * 0.34f, t);
            p.x += (i - 1) * 0.12f * t;
            p.y += Mathf.Sin(t * Mathf.PI) * 0.5f;
            Vector3 screen = camera.WorldToScreenPoint(p);
            float size = Mathf.Max(2, camera.pixelHeight / (2f * camera.orthographicSize) * 0.08f);
            CasinoFeedOverlay.Fill(new Rect(screen.x, Screen.height - screen.y, size, size), new Color32(255, 204, 103, 255));
        }
    }
}
