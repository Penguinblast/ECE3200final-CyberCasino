using UnityEngine;

public sealed class CasinoAnchor : MonoBehaviour
{
    public string anchorId;
    public string displayName;
    public Transform dealerPosition;
    public Vector2 hitSize;

    public Rect HitRect
    {
        get
        {
            if (hitSize != Vector2.zero)
                return new Rect((Vector2)transform.position - hitSize * 0.5f, hitSize);

            // Table sprites include chairs and the rim visible under the pointer.
            if (!TryGetComponent<SpriteRenderer>(out var sprite)) return Rect.zero;
            var bounds = sprite.bounds;
            return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }
    }

    // Subscribe when a table game is ready to take control.
    public static event System.Action<CasinoAnchor> TableRequested;
    public bool RequestGame()
    {
        var handler = TableRequested;
        if (handler == null) return false;
        handler(this);
        return true;
    }
}
