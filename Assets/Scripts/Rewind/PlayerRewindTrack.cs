using System.Collections.Generic;
using UnityEngine;

// Oyuncunun pozisyonunu, dönüşünü ve aktif sprite karesini kaydedip geri sarma sırasında oynatır.
// Sprite doğrudan kaydedildiği için koşu (Animator), zıplama, atılma ve şarj pozları ekstra koda gerek kalmadan tersten akar.
[RequireComponent(typeof(PlayerMotor))]
public class PlayerRewindTrack : MonoBehaviour, IRewindable
{
    private struct PlayerSnapshot
    {
        public Vector3 position;
        public Quaternion rotation;
        public Sprite sprite;
    }

    // Son bölümde SafeZone spawn noktasına yumuşak oturtma eşiği
    private const float SpawnBlendStart = 0.9f;
    private const int DefaultCapacity = 2048;

    private readonly List<PlayerSnapshot> snapshots = new List<PlayerSnapshot>(DefaultCapacity);

    private PlayerMotor motor;
    private PlayerSpriteAnimator spriteAnimator;
    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        spriteAnimator = GetComponentInChildren<PlayerSpriteAnimator>(true);
        if (spriteAnimator != null)
        {
            spriteRenderer = spriteAnimator.GetComponent<SpriteRenderer>();
        }
    }

    private void OnEnable()
    {
        if (RewindManager.Instance != null)
        {
            RewindManager.Instance.Register(this);
        }
    }

    private void Start()
    {
        if (RewindManager.Instance != null)
        {
            RewindManager.Instance.Register(this);
        }
    }

    private void OnDisable()
    {
        if (RewindManager.Instance != null)
        {
            RewindManager.Instance.Unregister(this);
        }
    }

    public void OnStartRecording()
    {
        snapshots.Clear();
    }

    public void RecordSnapshot()
    {
        snapshots.Add(new PlayerSnapshot
        {
            position = transform.position,
            rotation = transform.rotation,
            sprite = spriteRenderer != null ? spriteRenderer.sprite : null
        });
    }

    public void CompactHalf()
    {
        RewindUtils.CompactHalf(snapshots);
    }

    public void OnBeginRewind()
    {
        motor.SetRewinding(true);

        if (spriteAnimator != null)
        {
            spriteAnimator.SetRewindPlayback(true);
        }
    }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (snapshots.Count == 0) return;

        indexA = Mathf.Clamp(indexA, 0, snapshots.Count - 1);
        indexB = Mathf.Clamp(indexB, 0, snapshots.Count - 1);

        PlayerSnapshot a = snapshots[indexA];
        PlayerSnapshot b = snapshots[indexB];

        Vector3 pos = Vector3.Lerp(a.position, b.position, alpha);
        Quaternion rot = Quaternion.Slerp(a.rotation, b.rotation, alpha);

        // SafeZone'a yaklaşırken doğma noktasına ve düz duruşa pürüzsüzce hizalanır (bitişte sıçrama olmaz)
        if (progress01 > SpawnBlendStart && SafeZone.Current != null)
        {
            float blend = Mathf.InverseLerp(SpawnBlendStart, 1f, progress01);
            pos = Vector3.Lerp(pos, SafeZone.CurrentSpawnPosition, blend);
            rot = Quaternion.Slerp(rot, Quaternion.identity, blend);
        }

        motor.SyncRewindTransform(pos, rot);

        if (spriteRenderer != null)
        {
            Sprite frame = alpha < 0.5f ? a.sprite : b.sprite;
            if (frame != null) spriteRenderer.sprite = frame;
        }
    }

    public void OnEndRewind(bool completed)
    {
        motor.SetRewinding(false);

        if (spriteAnimator != null)
        {
            spriteAnimator.SetRewindPlayback(false);
        }
    }
}
