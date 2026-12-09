using System.Collections.Generic;
using UnityEngine;

// Sahnedeki tüm ParticleSystem efektlerini (ölüm patlaması, kırılma enkazı, atılma/zıplama/savuşturma vb.)
// paylaşılan tek bir geçici tampon üzerinden sıfır GC ile seyrek kaydedip geri sarar.
public class ParticleRewindTrack : MonoBehaviour, IRewindable
{
    public static ParticleRewindTrack Instance { get; private set; }

    private static readonly List<ParticleSystem> pendingSystems = new List<ParticleSystem>(16);

    [Header("Bellek Sınırları")]
    [Tooltip("Tamponda tutulacak en fazla parçacık kaydı (mobil bellek tavanı; 30000 ≈ 1.8 MB).")]
    [SerializeField] private int maxTotalEntries = 30000;

    [Tooltip("Tek bir karede tek bir parçacık sisteminden kaydedilecek en fazla parçacık sayısı.")]
    [SerializeField] private int maxParticlesPerSystem = 160;

    private struct TrackedSystem
    {
        public ParticleSystem system;
        public bool is3DSize;
        public bool is3DRotation;
        public bool wasPlayingBeforeRewind;
        public bool hadParticlesLastFrame;
        public bool hadParticlesThisFrame;
    }

    private struct FrameSlice
    {
        public int startIndex;
        public int count;
    }

    private struct ParticleEntry
    {
        public int systemIndex;
        public Vector3 position;
        public Vector3 velocity;
        public Vector3 rotation3D;
        public Vector3 startSize3D;
        public Color32 startColor;
        public float remainingLifetime;
        public float startLifetime;
    }

    private const int DefaultFrameCapacity = 2048;
    private const int DefaultEntryCapacity = 8192;
    private const int DeathEntryLimit = 4096;

    private readonly List<TrackedSystem> systems = new List<TrackedSystem>(32);
    private readonly List<FrameSlice> frameSlices = new List<FrameSlice>(DefaultFrameCapacity);
    private readonly List<ParticleEntry> entries = new List<ParticleEntry>(DefaultEntryCapacity);

    // Ölüm anından sarma başına kadar biriken patlama parçacıkları için ayrı tampon
    private readonly List<FrameSlice> deathSlices = new List<FrameSlice>(64);
    private readonly List<ParticleEntry> deathEntries = new List<ParticleEntry>(2048);

    private ParticleSystem.Particle[] scratchBuffer = new ParticleSystem.Particle[512];
    private bool rewindingActive;

    public bool HasDeathRecording => deathSlices.Count >= 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        pendingSystems.Clear();
    }

    // Dinamik (statik yardımcılarla sonradan) oluşturulan ParticleSystem'leri sisteme ekler
    public static void RegisterSystem(ParticleSystem ps)
    {
        if (ps == null) return;
        if (Instance != null)
        {
            Instance.AddSystem(ps);
        }
        else if (!pendingSystems.Contains(ps))
        {
            pendingSystems.Add(ps);
        }
    }

    private void Awake()
    {
        Instance = this;
        DiscoverSceneSystems();
    }

    private void OnEnable()
    {
        if (RewindManager.Instance != null) RewindManager.Instance.Register(this);
    }

    private void Start()
    {
        if (RewindManager.Instance != null) RewindManager.Instance.Register(this);
    }

    private void OnDisable()
    {
        if (RewindManager.Instance != null) RewindManager.Instance.Unregister(this);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void DiscoverSceneSystems()
    {
        ParticleSystem[] found = FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            AddSystem(found[i]);
        }

        for (int i = 0; i < pendingSystems.Count; i++)
        {
            AddSystem(pendingSystems[i]);
        }
        pendingSystems.Clear();
    }

    private void AddSystem(ParticleSystem ps)
    {
        if (ps == null) return;
        for (int i = 0; i < systems.Count; i++)
        {
            if (systems[i].system == ps) return;
        }

        ParticleSystem.MainModule main = ps.main;
        systems.Add(new TrackedSystem
        {
            system = ps,
            is3DSize = main.startSize3D,
            is3DRotation = main.startRotation3D
        });
    }

    public void OnStartRecording()
    {
        frameSlices.Clear();
        entries.Clear();
        deathSlices.Clear();
        deathEntries.Clear();
    }

    public void RecordSnapshot()
    {
        RecordInto(frameSlices, entries, maxTotalEntries);
    }

    public void BeginDeathRecording()
    {
        deathSlices.Clear();
        deathEntries.Clear();
        RecordDeathFrame();
    }

    public void RecordDeathFrame()
    {
        RecordInto(deathSlices, deathEntries, DeathEntryLimit);
    }

    public void ClearDeathRecording()
    {
        deathSlices.Clear();
        deathEntries.Clear();
    }

    private void RecordInto(List<FrameSlice> targetSlices, List<ParticleEntry> targetEntries, int entryLimit)
    {
        int start = targetEntries.Count;
        if (targetEntries.Count >= entryLimit)
        {
            targetSlices.Add(new FrameSlice { startIndex = start, count = 0 });
            return;
        }

        for (int sysIdx = 0; sysIdx < systems.Count; sysIdx++)
        {
            TrackedSystem ts = systems[sysIdx];
            ParticleSystem ps = ts.system;
            if (ps == null || !ps.gameObject.activeInHierarchy) continue;

            int pCount = ps.particleCount;
            if (pCount <= 0) continue;

            EnsureScratchCapacity(pCount);
            int count = ps.GetParticles(scratchBuffer);
            int limit = Mathf.Min(count, maxParticlesPerSystem);

            for (int i = 0; i < limit && targetEntries.Count < entryLimit; i++)
            {
                ParticleSystem.Particle p = scratchBuffer[i];
                targetEntries.Add(new ParticleEntry
                {
                    systemIndex = sysIdx,
                    position = p.position,
                    velocity = p.velocity,
                    rotation3D = ts.is3DRotation ? p.rotation3D : new Vector3(0f, 0f, p.rotation),
                    startSize3D = ts.is3DSize ? p.startSize3D : new Vector3(p.startSize, p.startSize, p.startSize),
                    startColor = p.startColor,
                    remainingLifetime = p.remainingLifetime,
                    startLifetime = p.startLifetime
                });
            }
        }

        targetSlices.Add(new FrameSlice
        {
            startIndex = start,
            count = targetEntries.Count - start
        });
    }

    private void EnsureScratchCapacity(int required)
    {
        if (scratchBuffer.Length >= required) return;
        int nextSize = Mathf.Max(required, scratchBuffer.Length * 2);
        scratchBuffer = new ParticleSystem.Particle[nextSize];
    }

    public void CompactHalf()
    {
        int count = frameSlices.Count;
        if (count <= 3) return;

        int writeSlice = 1;
        int writeEntry = frameSlices[0].startIndex + frameSlices[0].count;

        for (int readSlice = 2; readSlice < count - 1; readSlice += 2)
        {
            CompactCopySlice(readSlice, ref writeSlice, ref writeEntry);
        }
        CompactCopySlice(count - 1, ref writeSlice, ref writeEntry);

        frameSlices.RemoveRange(writeSlice, count - writeSlice);
        entries.RemoveRange(writeEntry, entries.Count - writeEntry);
    }

    private void CompactCopySlice(int readSlice, ref int writeSlice, ref int writeEntry)
    {
        FrameSlice slice = frameSlices[readSlice];
        int oldStart = slice.startIndex;
        int sliceCount = slice.count;

        if (sliceCount > 0 && writeEntry != oldStart)
        {
            for (int i = 0; i < sliceCount; i++)
            {
                entries[writeEntry + i] = entries[oldStart + i];
            }
        }

        slice.startIndex = writeEntry;
        writeEntry += sliceCount;
        frameSlices[writeSlice++] = slice;
    }

    public void OnBeginRewind()
    {
        if (rewindingActive) return;
        rewindingActive = true;

        for (int i = 0; i < systems.Count; i++)
        {
            TrackedSystem ts = systems[i];
            if (ts.system != null)
            {
                ts.wasPlayingBeforeRewind = ts.system.isPlaying;
                ts.hadParticlesLastFrame = ts.system.particleCount > 0;
                ts.hadParticlesThisFrame = false;
                ts.system.Pause(false);
            }
            systems[i] = ts;
        }
    }

    public void EvaluateDeathReassembly(float progress01)
    {
        if (deathSlices.Count == 0) return;
        int idx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(deathSlices.Count - 1, 0, Mathf.Clamp01(progress01))), 0, deathSlices.Count - 1);
        ApplySlice(deathSlices[idx], deathEntries);
    }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (frameSlices.Count == 0) return;
        int idx = Mathf.Clamp(alpha < 0.5f ? indexA : indexB, 0, frameSlices.Count - 1);
        ApplySlice(frameSlices[idx], entries);
    }

    private void ApplySlice(FrameSlice slice, List<ParticleEntry> sourceEntries)
    {
        for (int i = 0; i < systems.Count; i++)
        {
            TrackedSystem ts = systems[i];
            ts.hadParticlesThisFrame = false;
            systems[i] = ts;
        }

        int sliceEnd = slice.startIndex + slice.count;
        int pos = slice.startIndex;

        while (pos < sliceEnd)
        {
            int sysIdx = sourceEntries[pos].systemIndex;
            int groupEnd = pos + 1;
            while (groupEnd < sliceEnd && sourceEntries[groupEnd].systemIndex == sysIdx)
            {
                groupEnd++;
            }

            if (sysIdx >= 0 && sysIdx < systems.Count)
            {
                TrackedSystem ts = systems[sysIdx];
                if (ts.system != null)
                {
                    int groupCount = groupEnd - pos;
                    EnsureScratchCapacity(groupCount);

                    for (int k = 0; k < groupCount; k++)
                    {
                        ParticleEntry e = sourceEntries[pos + k];
                        ParticleSystem.Particle p = default;
                        p.position = e.position;
                        p.velocity = e.velocity;
                        if (ts.is3DRotation) p.rotation3D = e.rotation3D;
                        else p.rotation = e.rotation3D.z;

                        if (ts.is3DSize) p.startSize3D = e.startSize3D;
                        else p.startSize = e.startSize3D.x;

                        p.startColor = e.startColor;
                        p.startLifetime = e.startLifetime > 0f ? e.startLifetime : 1f;
                        p.remainingLifetime = Mathf.Clamp(e.remainingLifetime, 0.001f, p.startLifetime);
                        p.randomSeed = 1u;
                        scratchBuffer[k] = p;
                    }

                    ts.system.SetParticles(scratchBuffer, groupCount);
                    ts.hadParticlesThisFrame = true;
                    systems[sysIdx] = ts;
                }
            }

            pos = groupEnd;
        }

        for (int i = 0; i < systems.Count; i++)
        {
            TrackedSystem ts = systems[i];
            if (ts.system != null && ts.hadParticlesLastFrame && !ts.hadParticlesThisFrame)
            {
                ts.system.Clear(false);
            }
            ts.hadParticlesLastFrame = ts.hadParticlesThisFrame;
            systems[i] = ts;
        }
    }

    public void OnEndRewind(bool completed)
    {
        if (!rewindingActive) return;
        rewindingActive = false;

        for (int i = 0; i < systems.Count; i++)
        {
            TrackedSystem ts = systems[i];
            if (ts.system != null)
            {
                ts.system.Clear(false);
                if (ts.wasPlayingBeforeRewind) ts.system.Play(false);
                else ts.system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            ts.hadParticlesLastFrame = false;
            ts.hadParticlesThisFrame = false;
            systems[i] = ts;
        }

        ClearDeathRecording();
    }
}
