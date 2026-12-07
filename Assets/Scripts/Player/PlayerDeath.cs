using System;
using System.Collections;
using UnityEngine;

// Tüm ölüm sebepleri buradan geçer (önden çarpma, boşluk, boost patlaması).
// Karakteri dondurur, gizler, bekler ve son güvenli alanda yeniden doğurur.
[RequireComponent(typeof(PlayerMotor))]
public class PlayerDeath : MonoBehaviour
{
    [Tooltip("Ölümden sonra yeniden doğmadan önce beklenen süre (sn).")]
    [SerializeField] private float respawnDelay = 0.5f;

    [Tooltip("İşaretliyse oyuncu öldüğünde güvenli alana kaset gibi geriye sarılarak döner.")]
    [SerializeField] private bool useRewind = true;

    public event Action Died;
    public event Action Respawned;

    // Seviye nesneleri (ör. kırılabilirler) oyuncuya referans tutmadan yeniden doğuşu dinler
    public static event Action AnyPlayerRespawned;

    public bool IsDead { get; private set; }

    private PlayerMotor motor;
    private Renderer[] renderers;
    // Ölüm anında hangi görsellerin açık olduğu; yeniden doğuşta sadece onlar geri açılır
    private bool[] rendererStates;
    private bool renderersHidden;
    private Coroutine respawnCoroutine;
    // Geçici sayaç; asıl ölüm sayacı (A.4) bölüm akışı ile gelecek
    private int deathCount;

    // Domain reload kapatılırsa statik event Play oturumları arasında kalır; bu yüzden elle temizlenir
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AnyPlayerRespawned = null;
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        renderers = GetComponentsInChildren<Renderer>();
        rendererStates = new bool[renderers.Length];
    }

    private void Start()
    {
        if (useRewind) RewindManager.EnsureForPlayer(this);
    }

    private void OnEnable()
    {
        motor.HitObstacle += Die;
    }

    private void OnDisable()
    {
        motor.HitObstacle -= Die;
        if (respawnCoroutine != null)
        {
            StopCoroutine(respawnCoroutine);
            respawnCoroutine = null;
            if (useRewind && RewindManager.Instance != null) RewindManager.Instance.CancelRewind();
            motor.SetRewinding(false);
            motor.SetFrozen(false);
            RestoreRenderers();
            IsDead = false;
        }
    }

    public void Die()
    {
        if (IsDead) return;

        IsDead = true;
        deathCount++;
        Debug.Log($"[KosKos] Ölüm #{deathCount}");

        // Önce yetenekler kendini kapatsın (ör. kılıç görseli), sonra son kare yakalanıp görseller gizlensin
        Died?.Invoke();
        if (useRewind && RewindManager.Instance != null) RewindManager.Instance.NotifyPlayerDied();
        motor.SetFrozen(true);
        HideRenderers();
        if (respawnCoroutine != null) StopCoroutine(respawnCoroutine);
        respawnCoroutine = StartCoroutine(RespawnRoutine());
    }

    // TEST: ölmeden, bekleme olmadan aktif güvenli alanda yeniden doğar (bölüm atlama/tekrar).
    // Kontrol kilidi sıfırlanınca yetenekler (kanca, zipline, sapan...) kendini kapatır; yeniden doğuş olayları da çalışır
    public void RespawnNow()
    {
        if (IsDead) return;

        motor.ResetState(SafeZone.CurrentSpawnPosition);
        motor.SetVelocity(Vector3.zero);
        Respawned?.Invoke();
        AnyPlayerRespawned?.Invoke();
        if (useRewind && RewindManager.Instance != null) RewindManager.Instance.ResetRecording();
    }

    private IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (useRewind && RewindManager.Instance != null)
        {
            yield return StartCoroutine(RewindManager.Instance.PlayRewindRoutine(RestoreRenderers));
        }

        respawnCoroutine = null;
        CompleteRespawn();
    }

    private void CompleteRespawn()
    {
        motor.ResetState(SafeZone.CurrentSpawnPosition);
        motor.SetFrozen(false);
        RestoreRenderers();
        IsDead = false;

        Respawned?.Invoke();
        AnyPlayerRespawned?.Invoke();
        if (useRewind && RewindManager.Instance != null) RewindManager.Instance.ResetRecording();
    }

    private void HideRenderers()
    {
        if (renderersHidden) return;
        renderersHidden = true;
        for (int i = 0; i < renderers.Length; i++)
        {
            rendererStates[i] = renderers[i].enabled;
            renderers[i].enabled = false;
        }
    }

    private void RestoreRenderers()
    {
        if (!renderersHidden) return;
        renderersHidden = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = rendererStates[i];
        }
    }
}
