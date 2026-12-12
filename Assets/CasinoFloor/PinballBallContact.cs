using System;
using UnityEngine;

internal sealed class PinballBallContact : MonoBehaviour
{
    internal Action<Collision2D> OnImpact { get; set; }

    void OnCollisionEnter2D(Collision2D collision) => OnImpact?.Invoke(collision);
}
