using UnityEngine;

public sealed class CasinoAnchor : MonoBehaviour
{
    public string anchorId;
    public string displayName;
    public Transform dealerPosition;

    // Subscribe when a table game is ready to take control.
    public static event System.Func<CasinoAnchor, bool> TableRequested;
    public bool RequestGame()
    {
        var handler = TableRequested;
        if (handler == null) return false;
        foreach (System.Func<CasinoAnchor, bool> subscriber in handler.GetInvocationList())
        {
            if (subscriber(this)) return true;
        }
        return false;
    }
}
