using UnityEngine;

public class BuildingSpawner : MonoBehaviour
{
    public Camera mainCamera;
    public GameObject[] buildingPrefabs;
    public float minSpacing = 1f;
    public float maxSpacing = 4f;

    [SerializeField, Min(0.1f)] private float maximumHeight = 2.3f;
    [SerializeField, Range(0.1f, 1f)] private float maximumViewHeight = 0.40f;
    [SerializeField, Range(0.1f, 1f)] private float maximumDeckWidth = 0.82f;
    private float nextBuildingLeft;

    internal void ResetLayout() => nextBuildingLeft = float.NegativeInfinity;

    internal void Decorate(Transform platform, float width, Camera view)
    {
        if (!isActiveAndEnabled || buildingPrefabs == null || buildingPrefabs.Length == 0) return;
        float deckLeft = platform.position.x;
        float margin = width * (1f - maximumDeckWidth) * 0.5f;
        float left = Mathf.Max(deckLeft + margin, nextBuildingLeft);
        float right = deckLeft + width - margin;
        // Leave this platform open if the previous building's spacing consumes most of it.
        if (right - left < width * maximumDeckWidth * 0.6f) return;

        var prefab = buildingPrefabs[Random.Range(0, buildingPrefabs.Length)];
        if (!prefab) return;
        var building = Instantiate(prefab, platform);
        building.transform.localPosition = Vector3.zero;
        var renderers = building.GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length == 0)
        {
            Destroy(building);
            return;
        }

        var bounds = ArtworkBounds(renderers);
        var camera = mainCamera ? mainCamera : view;
        var landmark = prefab.GetComponent<LandmarkBuilding>();
        float heightLimit = landmark ? landmark.TargetHeight(camera) :
            (camera ? Mathf.Min(maximumHeight, camera.orthographicSize * 2f * maximumViewHeight) : maximumHeight);
        float scale = Mathf.Min(1f, (right - left) / Mathf.Max(0.001f, bounds.size.x),
            heightLimit / Mathf.Max(0.001f, bounds.size.y));
        if (landmark && bounds.size.y * scale < landmark.MinimumHeight - 0.0001f)
        {
            building.SetActive(false);
            Destroy(building);
            return;
        }
        building.transform.localScale *= scale;
        bounds = ArtworkBounds(renderers);
        float x = Random.Range(left, Mathf.Max(left, right - bounds.size.x));
        float baseY = platform.position.y - Mathf.Min(0.14f, bounds.size.y * 0.10f);
        building.transform.position += new Vector3(x - bounds.min.x, baseY - bounds.min.y, 0f);
        foreach (var renderer in renderers)
        {
            renderer.sortingLayerName = "Background";
            renderer.sortingOrder = -1;
        }
        nextBuildingLeft = x + bounds.size.x + Random.Range(minSpacing, Mathf.Max(minSpacing, maxSpacing));
    }

    private static Bounds ArtworkBounds(SpriteRenderer[] renderers)
    {
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
