using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CasinoAnchor : MonoBehaviour
{
    public string anchorId;
    public string displayName;
    public Transform dealerPosition;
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
