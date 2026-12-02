using UnityEngine;
using UnityEngine.SceneManagement;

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

    [SerializeField] private string tableScenePath;

    // A listener claims only the requests it can handle.
    public static event System.Action<CasinoAnchor> TableRequested;
    private bool requesting;
    private bool handled;
    private bool opening;

    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(tableScenePath)) TableRequested += OpenConfiguredTable;
    }

    private void OnDisable()
    {
        TableRequested -= OpenConfiguredTable;
        opening = false;
    }

    public bool RequestGame()
    {
        if (requesting) return handled;

        requesting = true;
        handled = false;
        try
        {
            TableRequested?.Invoke(this);
            return handled;
        }
        finally
        {
            requesting = false;
        }
    }

    public bool TryHandleRequest()
    {
        if (!requesting || handled) return false;
        handled = true;
        return true;
    }

    private void OpenConfiguredTable(CasinoAnchor requested)
    {
        if (requested != this) return;
        int index = SceneUtility.GetBuildIndexByScenePath(tableScenePath);
        if (index < 0 || !TryHandleRequest() || opening) return;

        opening = true;
        SceneManager.LoadScene(index);
    }
}
