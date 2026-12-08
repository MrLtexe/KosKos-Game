using System.Collections.Generic;
using UnityEngine;

// Yolculuk baloncuğunun görsel konumunu ve aktifliğini kaydeder; geri sarmada patlama ve uçuşu tersten oynatır.
[RequireComponent(typeof(TravelBubble))]
public class TravelBubbleRewindTrack : MonoBehaviour, IRewindable
{
    private struct BubbleSnapshot
    {
        public bool visualActive;
        public Vector3 visualPosition;
    }

    private const int DefaultCapacity = 2048;

    private readonly List<BubbleSnapshot> snapshots = new List<BubbleSnapshot>(DefaultCapacity);
    private TravelBubble bubble;

    private void Awake()
    {
        bubble = GetComponent<TravelBubble>();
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
    }

    public void RecordSnapshot()
    {
        snapshots.Add(new BubbleSnapshot
        {
            visualActive = bubble.IsVisualActive,
            visualPosition = bubble.VisualPosition
        });
    }

    public void CompactHalf()
    {
        RewindUtils.CompactHalf(snapshots);
    }

    public void OnBeginRewind() { }

    public void EvaluateRewind(int indexA, int indexB, float alpha, float progress01)
    {
        if (snapshots.Count == 0) return;

        indexA = Mathf.Clamp(indexA, 0, snapshots.Count - 1);
        indexB = Mathf.Clamp(indexB, 0, snapshots.Count - 1);

        BubbleSnapshot a = snapshots[indexA];
        BubbleSnapshot b = snapshots[indexB];

        if (a.visualActive && b.visualActive)
        {
            bubble.SetRewindVisual(true, Vector3.Lerp(a.visualPosition, b.visualPosition, alpha));
        }
        else
        {
            BubbleSnapshot nearest = alpha < 0.5f ? a : b;
            bubble.SetRewindVisual(nearest.visualActive, nearest.visualPosition);
        }
    }

    public void OnEndRewind(bool completed)
    {
        // TravelBubble.ResetBubble zaten AnyPlayerRespawned ile hemen sıfırlanır
    }
}
