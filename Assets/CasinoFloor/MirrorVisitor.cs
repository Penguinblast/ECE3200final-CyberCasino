using System.Collections.Generic;
using UnityEngine;

internal sealed class MirrorVisitor
{
    SpriteRenderer guest;
    readonly Vector2 mirror;
    float toss = 1f;
    bool wasAccepted;

    internal MirrorVisitor(Vector2 mirror) { this.mirror = mirror; }

    internal void Update(SpriteRenderer visitor, bool accepted, float dt)
    {
        if (visitor && (visitor != guest || accepted && !wasAccepted)) toss = 0f;
        guest = visitor;
        wasAccepted = accepted;
        toss = Mathf.MoveTowards(toss, 1f, dt / 1.1f);
    }

    internal void DrawCoins(Camera camera)
    {
        if (toss >= 1f || !guest || !guest.sprite) return;
        for (int i = 0; i < 3; i++)
        {
            float t = (toss - i * 0.12f) / 0.74f;
            if (t < 0f || t > 1f) continue;
            Vector2 p = Vector2.Lerp(guest.transform.position + Vector3.up * .72f, mirror + Vector2.down * 0.34f, t);
            p.x += (i - 1) * 0.12f * t;
            p.y += Mathf.Sin(t * Mathf.PI) * 0.5f;
            Vector3 screen = camera.WorldToScreenPoint(p);
            float size = Mathf.Max(2, camera.pixelHeight / (2f * camera.orthographicSize) * 0.08f);
            CasinoFeedOverlay.Fill(new Rect(screen.x, Screen.height - screen.y, size, size), new Color32(255, 204, 103, 255));
        }
    }
}
