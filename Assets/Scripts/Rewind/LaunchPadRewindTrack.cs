using System.Collections.Generic;
using UnityEngine;

// Fırlatma plakasının yay (boing) konum ve ölçeğini kaydeder; geri sarmada plakayı eski haline sarar.
[RequireComponent(typeof(LaunchPad))]
public class LaunchPadRewindTrack : MonoBehaviour, IRewindable
{
    private struct PadSnapshot
    {
        public Vector3 localPosition;
        public Vector3 localScale;
    }

    private const int DefaultCapacity = 2048;

    private readonly List<PadSnapshot> snapshots = new List<PadSnapshot>(DefaultCapacity);
    private LaunchPad launchPad;

    private void Awake()
    {
        launchPad = GetComponent<LaunchPad>();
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
        snapshots.Add(new PadSnapshot
        {
            localPosition = transform.localPosition,
            localScale = transform.localScale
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

        PadSnapshot a = snapshots[indexA];
        PadSnapshot b = snapshots[indexB];

        launchPad.SyncRewindTransform(
            Vector3.Lerp(a.localPosition, b.localPosition, alpha),
            Vector3.Lerp(a.localScale, b.localScale, alpha));
    }

    public void OnEndRewind(bool completed) { }
}
