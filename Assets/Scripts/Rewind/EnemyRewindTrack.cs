using System.Collections.Generic;
using UnityEngine;

// Düşmanların (DroneHover devriye/kovalama konumu ve EnemyShooter nişan çizgisi) durumunu kaydeder ve geri sarar.
// Düşman ölümü ve yeniden doğuşu ise EnemyBody üzerindeki IRewindEventTarget ile olay bazlı geri alınır.
[RequireComponent(typeof(EnemyBody))]
public class EnemyRewindTrack : MonoBehaviour, IRewindable
{
    private struct EnemySnapshot
    {
        public Vector3 position;
        public bool telegraphVisible;
        public bool telegraphLocked;
        public Vector3 telegraphOrigin;
        public Vector3 telegraphDirection;
    }

    private const int DefaultCapacity = 2048;

    private readonly List<EnemySnapshot> snapshots = new List<EnemySnapshot>(DefaultCapacity);

    private DroneHover droneHover;
    private EnemyShooter shooter;
    private AimTelegraph telegraph;
    private float startPatrolClock;

    private void Awake()
    {
        droneHover = GetComponent<DroneHover>();
        shooter = GetComponent<EnemyShooter>();
        telegraph = shooter != null && shooter.Telegraph != null
            ? shooter.Telegraph
            : GetComponentInChildren<AimTelegraph>(true);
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

    public void OnStartRecording()
    {
        snapshots.Clear();
        if (droneHover != null) startPatrolClock = droneHover.PatrolClock;
    }

    public void RecordSnapshot()
    {
        bool hasTelegraph = telegraph != null && telegraph.IsVisible;
        snapshots.Add(new EnemySnapshot
        {
            position = transform.position,
            telegraphVisible = hasTelegraph,
            telegraphLocked = hasTelegraph && telegraph.IsLocked,
            telegraphOrigin = hasTelegraph ? telegraph.CurrentOrigin : Vector3.zero,
            telegraphDirection = hasTelegraph ? telegraph.CurrentDirection : Vector3.left
        });
    }

    public void CompactHalf()
    {
        RewindUtils.CompactHalf(snapshots);
    }

    public void OnBeginRewind()
    {
        // DroneHover ve EnemyShooter IsWorldFrozen / IsDead ile zaten dondurulur
    }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (snapshots.Count == 0) return;

        indexA = Mathf.Clamp(indexA, 0, snapshots.Count - 1);
        indexB = Mathf.Clamp(indexB, 0, snapshots.Count - 1);

        EnemySnapshot a = snapshots[indexA];
        EnemySnapshot b = snapshots[indexB];

        if (droneHover != null)
        {
            transform.position = Vector3.Lerp(a.position, b.position, alpha);
        }

        if (telegraph != null)
        {
            EnemySnapshot nearest = alpha < 0.5f ? a : b;
            if (!nearest.telegraphVisible)
            {
                telegraph.Hide();
            }
            else if (a.telegraphVisible && b.telegraphVisible)
            {
                Vector3 origin = Vector3.Lerp(a.telegraphOrigin, b.telegraphOrigin, alpha);
                Vector3 dir = Vector3.Slerp(a.telegraphDirection, b.telegraphDirection, alpha);
                if (dir.sqrMagnitude < 0.0001f) dir = nearest.telegraphDirection;
                else dir.Normalize();
                telegraph.Show(origin, dir, nearest.telegraphLocked);
            }
            else
            {
                telegraph.Show(nearest.telegraphOrigin, nearest.telegraphDirection, nearest.telegraphLocked);
            }
        }
    }

    public void OnEndRewind(bool completed)
    {
        if (telegraph != null) telegraph.Hide();
        if (completed && droneHover != null)
        {
            droneHover.SetPatrolClock(startPatrolClock);
        }
    }
}
