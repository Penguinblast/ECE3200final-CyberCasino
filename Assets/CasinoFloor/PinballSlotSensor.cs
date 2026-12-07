using System;
using UnityEngine;

internal sealed class PinballSlotSensor : MonoBehaviour
{
    int slot;
    Action<int, Collider2D> entered;

    internal void Initialize(int slotNumber, Action<int, Collider2D> onEntered)
    {
        slot = slotNumber;
        entered = onEntered;
    }

    void OnTriggerEnter2D(Collider2D other) => entered?.Invoke(slot, other);
}
