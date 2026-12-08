using System.Collections.Generic;
using UnityEngine;

// Sahnede aktif olan tüm düşman mermilerini merkezi tek bir tamponda seyrek (sparse) olarak kaydeder.
// Geri sarma sırasında mermiler namluya doğru geriye uçar ve atış anında kaybolur (sıfır GC).
public class BulletRewindTrack : MonoBehaviour, IRewindable
{
    private struct FrameSlice
    {
        public int startIndex;
        public int count;
    }

    private struct BulletEntry
    {
        public Bullet bullet;
        public Vector3 position;
    }

    private const int DefaultFrameCapacity = 2048;
    private const int DefaultEntryCapacity = 4096;

    private readonly List<FrameSlice> frameSlices = new List<FrameSlice>(DefaultFrameCapacity);
    private readonly List<BulletEntry> entries = new List<BulletEntry>(DefaultEntryCapacity);
    private readonly List<Bullet> currentlyShown = new List<Bullet>(32);
    private readonly List<Bullet> nextShown = new List<Bullet>(32);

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

    public void OnStartRecording()
    {
        frameSlices.Clear();
        entries.Clear();
    }

    public void RecordSnapshot()
    {
        int start = entries.Count;
        List<Bullet> active = Bullet.Active;
        for (int i = 0; i < active.Count; i++)
        {
            Bullet b = active[i];
            if (b == null) continue;
            entries.Add(new BulletEntry
            {
                bullet = b,
                position = b.Position
            });
        }

        frameSlices.Add(new FrameSlice
        {
            startIndex = start,
            count = entries.Count - start
        });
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
        currentlyShown.Clear();
        nextShown.Clear();

        List<Bullet> active = Bullet.Active;
        for (int i = 0; i < active.Count; i++)
        {
            Bullet b = active[i];
            if (b == null) continue;
            b.SetRewindMode(true);
            currentlyShown.Add(b);
        }
    }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (frameSlices.Count == 0) return;

        indexA = Mathf.Clamp(indexA, 0, frameSlices.Count - 1);
        indexB = Mathf.Clamp(indexB, 0, frameSlices.Count - 1);

        nextShown.Clear();
        FrameSlice sliceA = frameSlices[indexA];
        FrameSlice sliceB = frameSlices[indexB];

        for (int i = 0; i < sliceB.count; i++)
        {
            BulletEntry eB = entries[sliceB.startIndex + i];
            if (eB.bullet == null) continue;

            if (TryFindInSlice(sliceA, eB.bullet, out BulletEntry eA))
            {
                Vector3 pos = Vector3.Lerp(eA.position, eB.position, alpha);
                ShowBullet(eB.bullet, pos);
                nextShown.Add(eB.bullet);
            }
            else if (alpha >= 0.5f)
            {
                ShowBullet(eB.bullet, eB.position);
                nextShown.Add(eB.bullet);
            }
        }

        if (alpha < 0.5f)
        {
            for (int i = 0; i < sliceA.count; i++)
            {
                BulletEntry eA = entries[sliceA.startIndex + i];
                if (eA.bullet == null || nextShown.Contains(eA.bullet)) continue;
                ShowBullet(eA.bullet, eA.position);
                nextShown.Add(eA.bullet);
            }
        }

        for (int i = 0; i < currentlyShown.Count; i++)
        {
            Bullet b = currentlyShown[i];
            if (b != null && !nextShown.Contains(b))
            {
                b.SetRewindMode(false);
                b.gameObject.SetActive(false);
            }
        }

        currentlyShown.Clear();
        for (int i = 0; i < nextShown.Count; i++)
        {
            currentlyShown.Add(nextShown[i]);
        }
    }

    private bool TryFindInSlice(FrameSlice slice, Bullet target, out BulletEntry entry)
    {
        for (int i = 0; i < slice.count; i++)
        {
            BulletEntry candidate = entries[slice.startIndex + i];
            if (candidate.bullet == target)
            {
                entry = candidate;
                return true;
            }
        }
        entry = default;
        return false;
    }

    private static void ShowBullet(Bullet b, Vector3 pos)
    {
        if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
        b.SetRewindMode(true);
        b.SyncRewindPosition(pos);
    }

    public void OnEndRewind(bool completed)
    {
        for (int i = 0; i < currentlyShown.Count; i++)
        {
            Bullet b = currentlyShown[i];
            if (b != null)
            {
                b.SetRewindMode(false);
                b.gameObject.SetActive(false);
            }
        }
        currentlyShown.Clear();
        nextShown.Clear();
    }
}
