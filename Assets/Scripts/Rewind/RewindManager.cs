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
    // Ölüm patlaması veya geri sarma boyunca dünya akışı (mermiler, düşman devriyesi vb.) dondurulur
    public static bool IsWorldFrozen => Instance != null && Instance.state != RewindState.Recording;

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

    [Tooltip("Ölüm patlaması parçacıkları da kaydedilip geri sarma başında merkeze toplansın mı?")]
    [SerializeField] private bool recordDeathExplosion = true;

    [Tooltip("Ölüm patlaması parçalarının merkeze toplanma süresi (sn).")]
    [SerializeField] private float deathRewindDuration = 0.22f;

    public event Action RewindStarted;
    public event Action<float, float, float> RewindProgress;
    public event Action RewindFinished;

    private enum RewindState { Recording, FrozenAtDeath, Rewinding }

    private struct RewindEvent
    {
        public float time;
        public IRewindEventTarget target;
        public int eventCode;
    }

    private const int DefaultCapacity = 2048;

    private readonly List<IRewindable> tracks = new List<IRewindable>(64);
    private readonly List<float> sampleTimes = new List<float>(DefaultCapacity);
    private readonly List<RewindEvent> eventLog = new List<RewindEvent>(128);

    private RewindState state = RewindState.Recording;
    private PlayerDeath playerDeath;
    private ParticleRewindTrack particleTrack;
    private bool worldTracksBound;
    private float deathRecordTimer;
    private float recordingTime;
    private float lastSampleTime;
    private float currentInterval;
    private float baseInterval;
    private float segmentStartLevelElapsed;

    public float SegmentStartLevelElapsed => segmentStartLevelElapsed;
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

        if (!worldTracksBound)
        {
            worldTracksBound = true;

            if (!TryGetComponent(out BulletRewindTrack _))
            {
                gameObject.AddComponent<BulletRewindTrack>();
            }

            foreach (EnemyBody enemy in FindObjectsByType<EnemyBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!enemy.TryGetComponent(out EnemyRewindTrack _))
                {
                    enemy.gameObject.AddComponent<EnemyRewindTrack>();
                }
            }

            foreach (TravelBubble bubble in FindObjectsByType<TravelBubble>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!bubble.TryGetComponent(out TravelBubbleRewindTrack _))
                {
                    bubble.gameObject.AddComponent<TravelBubbleRewindTrack>();
                }
            }

            foreach (LaunchPad pad in FindObjectsByType<LaunchPad>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!pad.TryGetComponent(out LaunchPadRewindTrack _))
                {
                    pad.gameObject.AddComponent<LaunchPadRewindTrack>();
                }
            }

            if (!TryGetComponent(out particleTrack))
            {
                particleTrack = gameObject.AddComponent<ParticleRewindTrack>();
            }

            if (!TryGetComponent(out RewindPresentation _))
            {
                gameObject.AddComponent<RewindPresentation>();
            }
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
        segmentStartLevelElapsed = LevelRun.Current != null ? LevelRun.Current.Elapsed : 0f;
        sampleTimes.Clear();
        eventLog.Clear();

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].OnStartRecording();
        }

        CaptureSample();
    }

    // Kırılma, toplanabilir alma, düşman ölümü gibi ayrık olayları zaman damgasıyla kaydeder (sıfır GC)
    public void RecordEvent(IRewindEventTarget target, int eventCode = 0)
    {
        if (state != RewindState.Recording || target == null) return;
        eventLog.Add(new RewindEvent
        {
            time = recordingTime,
            target = target,
            eventCode = eventCode
        });
    }

    // Ölüm anında son kareyi yakalar ve patlama süresince yeni kayıt alımını durdurur
    public void NotifyPlayerDied()
    {
        if (state != RewindState.Recording) return;
        CaptureSample();
        state = RewindState.FrozenAtDeath;
        deathRecordTimer = 0f;
        if (recordDeathExplosion && particleTrack != null)
        {
            particleTrack.BeginDeathRecording();
        }
    }

    private void LateUpdate()
    {
        if (state == RewindState.FrozenAtDeath)
        {
            if (recordDeathExplosion && Time.timeScale > 0f && particleTrack != null)
            {
                deathRecordTimer += Time.deltaTime;
                if (deathRecordTimer >= baseInterval)
                {
                    deathRecordTimer -= baseInterval;
                    particleTrack.RecordDeathFrame();
                }
            }
            return;
        }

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
            UndoEventsAfter(float.NegativeInfinity);
            particleTrack?.ClearDeathRecording();
            state = RewindState.Recording;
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
        RewindStarted?.Invoke();

        // Önce ölüm patlaması parçalarını merkeze toplayıp karakteri yeniden birleştir
        if (recordDeathExplosion && deathRewindDuration > 0f && particleTrack != null && particleTrack.HasDeathRecording)
        {
            particleTrack.OnBeginRewind();
            float reassembleElapsed = 0f;
            while (reassembleElapsed < deathRewindDuration)
            {
                if (Time.timeScale > 0f)
                {
                    float p = Mathf.Clamp01(reassembleElapsed / deathRewindDuration);
                    float eased = p * p;
                    particleTrack.EvaluateDeathReassembly(eased);
                    RewindProgress?.Invoke(0f, endTime, speed * Mathf.Lerp(0.35f, 0.85f, eased));
                    reassembleElapsed += Time.unscaledDeltaTime;
                }
                yield return null;
            }
            particleTrack.EvaluateDeathReassembly(1f);
            particleTrack.ClearDeathRecording();
        }

        onRewindVisualsReady?.Invoke();

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].OnBeginRewind();
        }

        int cursor = sampleTimes.Count - 2;
        int eventCursor = eventLog.Count - 1;
        float elapsed = 0f;
        float prevTargetTime = endTime;

        while (elapsed < rewindDuration)
        {
            if (Time.timeScale > 0f)
            {
                float progress01 = Mathf.Clamp01(elapsed / rewindDuration);
                float curved = speedCurve != null ? Mathf.Clamp01(speedCurve.Evaluate(progress01)) : progress01;
                float targetTime = Mathf.Lerp(endTime, startTime, curved);
                float dt = Time.unscaledDeltaTime;
                float instantSpeed = dt > 0.0001f ? Mathf.Max(0f, (prevTargetTime - targetTime) / dt) : speed;
                prevTargetTime = targetTime;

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

                RewindProgress?.Invoke(progress01, targetTime, instantSpeed);

                // Zaman geriye akarken bu andan sonra yaşanmış ayrık olayları sırayla geri al
                while (eventCursor >= 0 && eventLog[eventCursor].time >= targetTime)
                {
                    RewindEvent ev = eventLog[eventCursor];
                    eventCursor--;
                    ev.target?.OnRewindUndoEvent(ev.eventCode);
                }

                elapsed += Time.unscaledDeltaTime;
            }

            yield return null;
        }

        // Kalan olayları temizle ve tam başlangıç karesine (SafeZone anı) oturt
        while (eventCursor >= 0)
        {
            RewindEvent ev = eventLog[eventCursor];
            eventCursor--;
            ev.target?.OnRewindUndoEvent(ev.eventCode);
        }

        for (int i = 0; i < tracks.Count; i++)
        {
            tracks[i].EvaluateRewind(0, 0, 0f, 1f);
            tracks[i].OnEndRewind(true);
        }

        RewindProgress?.Invoke(1f, startTime, 0f);
        state = RewindState.Recording;
        RewindFinished?.Invoke();
    }

    // Ölüm/sarma iptal edilirse (ör. sahne/obje devre dışı kalırsa) tüm takipçileri güvenli biçimde normale döndürür
    public void CancelRewind()
    {
        particleTrack?.ClearDeathRecording();
        if (state == RewindState.Rewinding)
        {
            for (int i = 0; i < tracks.Count; i++)
            {
                tracks[i].OnEndRewind(false);
            }
            RewindFinished?.Invoke();
        }
        state = RewindState.Recording;
    }

    private void UndoEventsAfter(float thresholdTime)
    {
        for (int i = eventLog.Count - 1; i >= 0; i--)
        {
            if (eventLog[i].time >= thresholdTime)
            {
                eventLog[i].target?.OnRewindUndoEvent(eventLog[i].eventCode);
            }
        }
    }
}
