using UnityEngine;

[DisallowMultipleComponent]
public sealed class LandmarkBuilding : MonoBehaviour
{
    // Shorter placements start to read as obstacles alongside the runner.
    [SerializeField, Min(0.1f)] private float minimumHeight = 2.8f;
    [SerializeField, Min(0.1f)] private float maximumHeight = 4.8f;
    [SerializeField, Range(0.1f, 1f)] private float viewHeightFraction = 0.68f;

    public float MinimumHeight => minimumHeight;

    public float TargetHeight(Camera view)
    {
        float limit = Mathf.Max(minimumHeight, maximumHeight);
        return view ? Mathf.Clamp(2f * view.orthographicSize * viewHeightFraction, minimumHeight, limit) : limit;
    }
}
