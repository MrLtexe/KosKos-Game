using UnityEngine;

// Bölüm içinde kılıcı açar: oyuncu içinden geçince kılıç açılır ve bu nesne kaybolur.
// Bölümün AbilityLoadout'unda "Kılıç" kapalıyken kullanılır. Açılan kılıç ölünce kapanmaz, nesne de geri gelmez.
// Kullanım: bir nesneye "Is Trigger" işaretli bir Collider ve bu bileşeni ekle.
[RequireComponent(typeof(Collider))]
public class SwordUnlockTrigger : MonoBehaviour
{
    private bool taken;

    private void OnTriggerEnter(Collider other)
    {
        if (taken) return;
        Rigidbody body = other.attachedRigidbody;
        if (body == null || !body.TryGetComponent(out PlayerLoadout loadout)) return;

        loadout.UnlockSword();
        taken = true;
        // Görünüm ve çarpışma kapanır
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
    }
}
