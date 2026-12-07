using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Kaset tipi geri sarma (Rewind) sisteminin merkezi yöneticisi.
// PlayerSpriteAnimator ve CameraFollow'dan SONRA çalışarak o karenin nihai görsel/konum durumunu yakalar.
// Sahnede elle eklenmemişse PlayerDeath başlarken otomatik oluşturulur.
[DefaultExecutionOrder(100)]
public class RewindManager : MonoBehaviour
{
    public static RewindManager Instance { get; private set; }
    public static bool IsRewinding => Instance != null && Instance.state == RewindState.Rewinding;

    [Header("Kayıt Ayarları")]
    [Tooltip("Saniyede alınan kayıt sayısı (Hz). 30 Hz mobilde hafif ve geri sarmada akıcıdır.")]
    [SerializeField] private float recordHz = 30f;

    [Tooltip("Tek bir checkpoint aralığı için tutulan en fazla kare sayısı (aşılınca ara kareler otomatik seyreltilir).")]
    [SerializeField] private int maxSamples = 1800;

    [Header("Geri Sarma Hissiyatı")]
    [Tooltip("Kayıt süresine göre hedef geri sarma hızı çarpanı (örn. 4 = 4x hızda sarar).")]
    [SerializeField] private float targetRewindSpeed = 4f;

    [Tooltip("En kısa geri sarma süresi (sn). Çok kısa ölüm-doğuşlarda sürenin alt sınırı.")]
    [SerializeField] private float minRewindDuration = 0.7f;

    [Tooltip("En uzun geri sarma süresi (sn). Uzun koşulardan sonra bile sarma bu süreyi aşmaz.")]
    [SerializeField] private float maxRewindDuration = 2.0f;

    [Tooltip("Kaset sarma hız eğrisi (0 -> 1 ilerledikçe kayıt zamanda sondan başa dönüş eğrisi).")]
    [SerializeField] private AnimationCurve speedCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    public event Action RewindStarted;
    public event Action RewindFinished;

    private enum RewindState { Recording, FrozenAtDeath, Rewinding }

    private const int DefaultCapacity = 2048;

    private readonly List<IRewindable> tracks = new List<IRewindable>(16);
    private readonly List<float> sampleTimes = new List<float>(DefaultCapacity);

    private RewindState state = RewindState.Recording;
    private PlayerDeath playerDeath;
    private float recordingTime;
    private float lastSampleTime;
    private float currentInterval;
    private float baseInterval;

    public bool HasRecording => sampleTimes.Count >= 2 && (sampleTimes[sampleTimes.Count - 1] - sampleTimes[0]) >= 0.05f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    // Sahnede manuel eklenmediyse otomatik kurulum yapar (mevcut sahne ve prefab'ları bozmadan çalışır)
    public static RewindManager EnsureForPlayer(PlayerDeath death)
    {
        if (Instance == null)
        {
            Instance = FindFirstObjectByType<RewindManager>();
            if (Instance == null)
            {
                var go = new GameObject("RewindManager");
                Instance = go.AddComponent<RewindManager>();
            }
        }

        Instance.BindSceneActors(death);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        baseInterval = recordHz > 0f ? 1f / recordHz : 1f / 30f;
        currentInterval = baseInterval;
    }

    private void OnEnable()
    {
        SafeZone.Activated += OnSafeZoneActivated;
    }

    private void OnDisable()
    {
        SafeZone.Activated -= OnSafeZoneActivated;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (playerDeath == null)
        {
            PlayerDeath found = FindFirstObjectByType<PlayerDeath>();
            if (found != null) BindSceneActors(found);
        }

        if (sampleTimes.Count == 0)
        {
            ResetRecording();
        }
    }

    private void BindSceneActors(PlayerDeath death)
    {
        if (death == null) return;
        playerDeath = death;

        if (!death.TryGetComponent(out PlayerRewindTrack _))
        {
            death.gameObject.AddComponent<PlayerRewindTrack>();
        }

        CameraFollow cam = CameraFollow.Instance != null ? CameraFollow.Instance : FindFirstObjectByType<CameraFollow>();
        if (cam != null && !cam.TryGetComponent(out CameraRewindTrack _))
        {
            cam.gameObject.AddComponent<CameraRewindTrack>();
        }
    }

    public void Register(IRewindable track)
    {
        if (track == null || tracks.Contains(track)) return;
        tracks.Add(track);
        // Kayıt başındaysa yeni eklenen takipçiyi zaman çizelgesiyle senkronize tut
        if (state == RewindState.Recording && sampleTimes.Count <= 1)
        {
            track.OnStartRecording();
            if (sampleTimes.Count == 1) track.RecordSnapshot();
        }
    }

    public void Unregister(IRewindable track)
    {
        tracks.Remove(track);
    }

    // Yeni güvenli alana ulaşıldığında eski kaseti temizleyip bu noktadan yeni kayıt başlatır
    private void OnSafeZoneActivated(SafeZone _)
    {
        if (state == RewindState.Recording)
        {
            ResetRecording();
        }
    }

    public void ResetRecording()
    {
        state = RewindState.Recording;
        recordingTime = 0f;
        currentInterval = baseInterval;
        sampleTimes.Clear();

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].OnStartRecording();
        }

        CaptureSample();
    }

    // Ölüm anında son kareyi yakalar ve patlama süresince yeni kayıt alımını durdurur
    public void NotifyPlayerDied()
    {
        if (state != RewindState.Recording) return;
        CaptureSample();
        state = RewindState.FrozenAtDeath;
    }

    private void LateUpdate()
    {
        if (state != RewindState.Recording) return;
        if (Time.timeScale <= 0f) return;
        if (playerDeath != null && playerDeath.IsDead) return;
        if (LevelRun.Current != null && LevelRun.Current.IsFinished) return;

        recordingTime += Time.deltaTime;

        if (sampleTimes.Count == 0 || recordingTime - lastSampleTime >= currentInterval)
        {
            CaptureSample();
        }
    }

    private void CaptureSample()
    {
        if (maxSamples > 3 && sampleTimes.Count >= maxSamples)
        {
            CompactBuffers();
        }

        sampleTimes.Add(recordingTime);
        lastSampleTime = recordingTime;

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].RecordSnapshot();
        }
    }

    private void CompactBuffers()
    {
        RewindUtils.CompactHalf(sampleTimes);
        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].CompactHalf();
        }
        currentInterval *= 2f;
    }

    public IEnumerator PlayRewindRoutine(Action onRewindVisualsReady)
    {
        if (!HasRecording)
        {
            onRewindVisualsReady?.Invoke();
            yield break;
        }

        float startTime = sampleTimes[0];
        float endTime = sampleTimes[sampleTimes.Count - 1];
        float recordedDuration = endTime - startTime;

        float speed = targetRewindSpeed > 0f ? targetRewindSpeed : 4f;
        float adaptiveMin = Mathf.Min(minRewindDuration, recordedDuration * 0.8f);
        float rewindDuration = Mathf.Clamp(recordedDuration / speed, adaptiveMin, maxRewindDuration);

        state = RewindState.Rewinding;
        onRewindVisualsReady?.Invoke();

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].OnBeginRewind();
        }

        RewindStarted?.Invoke();

        int cursor = sampleTimes.Count - 2;
        float elapsed = 0f;

        while (elapsed < rewindDuration)
        {
            if (Time.timeScale > 0f)
            {
                float progress01 = Mathf.Clamp01(elapsed / rewindDuration);
                float curved = speedCurve != null ? Mathf.Clamp01(speedCurve.Evaluate(progress01)) : progress01;
                float targetTime = Mathf.Lerp(endTime, startTime, curved);

                while (cursor > 0 && sampleTimes[cursor] > targetTime)
                {
                    cursor--;
                }

                int indexA = cursor;
                int indexB = Mathf.Min(cursor + 1, sampleTimes.Count - 1);
                float tA = sampleTimes[indexA];
                float tB = sampleTimes[indexB];
                float alpha = tB > tA ? Mathf.Clamp01((targetTime - tA) / (tB - tA)) : 0f;

                for (int i = 0; i < tracks.Count; i++)
                {
                    tracks[i].EvaluateRewind(indexA, indexB, alpha, progress01);
                }

                elapsed += Time.unscaledDeltaTime;
            }

            yield return null;
        }

        // Tam başlangıç karesine (SafeZone anı) oturt
        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].EvaluateRewind(0, 0, 0f, 1f);
            tracks[i].OnEndRewind(true);
        }

        state = RewindState.Recording;
        RewindFinished?.Invoke();
    }
}
