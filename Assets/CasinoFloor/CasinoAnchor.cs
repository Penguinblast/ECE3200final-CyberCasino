using UnityEngine;

public sealed class CasinoAnchor : MonoBehaviour
{
    public string anchorId;
    public string displayName;
    public Transform dealerPosition;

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
