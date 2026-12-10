using UnityEngine;

// Diken engeli: oyuncu hangi yönden değerse değsin ölür.
[RequireComponent(typeof(Collider))]
public class Spike : MonoBehaviour
{
    private void OnTriggerEnter(Collider other) => TryKill(other);
    private void OnTriggerStay(Collider other) => TryKill(other);

    private static void TryKill(Collider other)
    {
        if (RewindManager.IsWorldFrozen) return;
        Rigidbody body = other.attachedRigidbody;
        if (body != null && body.TryGetComponent(out PlayerDeath death) && !death.IsDead)
        {
            death.Die();
        }
    }
}
