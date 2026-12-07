using System.Collections.Generic;
using UnityEngine;

// Takip kamerasının konumunu kaydeder; geri sarma sırasında CameraFollow yerine kamerayı kayıttan geriye taşır.
// Bu sayede boost uzaklaşması, dash kayması ve dikey takip birebir tersten oynar.
[RequireComponent(typeof(CameraFollow))]
public class CameraRewindTrack : MonoBehaviour, IRewindable
{
    private const float SpawnBlendStart = 0.9f;
    private const int DefaultCapacity = 2048;

    private readonly List<Vector3> positions = new List<Vector3>(DefaultCapacity);
    private CameraFollow cameraFollow;

    private void Awake()
    {
        cameraFollow = GetComponent<CameraFollow>();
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
        positions.Clear();
    }

    public void RecordSnapshot()
    {
        positions.Add(transform.position);
    }

    public void CompactHalf()
    {
        RewindUtils.CompactHalf(positions);
    }

    public void OnBeginRewind()
    {
        cameraFollow.RewindControlled = true;
    }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (positions.Count == 0) return;

        indexA = Mathf.Clamp(indexA, 0, positions.Count - 1);
        indexB = Mathf.Clamp(indexB, 0, positions.Count - 1);

        Vector3 pos = Vector3.Lerp(positions[indexA], positions[indexB], alpha);

        // SafeZone bitişinde kamera hedef pozisyona yumuşakça oturur
        if (progress01 > SpawnBlendStart && SafeZone.Current != null)
        {
            float blend = Mathf.InverseLerp(SpawnBlendStart, 1f, progress01);
            Vector3 targetCamPos = SafeZone.CurrentSpawnPosition + cameraFollow.Offset;
            pos = Vector3.Lerp(pos, targetCamPos, blend);
        }

        transform.position = pos;
    }

    public void OnEndRewind(bool completed)
    {
        cameraFollow.RewindControlled = false;
    }
}
