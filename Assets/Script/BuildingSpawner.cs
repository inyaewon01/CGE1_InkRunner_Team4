
using System.Collections.Generic;
using UnityEngine;

public class BuildingSpawner : MonoBehaviour
{
    [Header("Camera Settings")]
    public Camera mainCamera;

    [Header("Building Prefabs")]
    public GameObject[] buildingPrefabs;

    [Header("Spawn Settings")]
    public float spawnAheadDistance = 25f;
    public float minSpacing = 1f;
    public float maxSpacing = 4f;

    [Header("Vertical Settings")]
    public float minY = -2f;
    public float maxY = 3f;

    [Header("Cleanup Settings")]
    public float cleanupDistance = 15f;

    // 다음 건물의 왼쪽 끝이 배치될 위치
    private float nextSpawnX;

    // 생성된 건물 관리
    private List<GameObject> spawnedBuildings =
        new List<GameObject>();

    void Start()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null || !mainCamera.orthographic)
        {
            Debug.LogError("Orthographic Main Camera를 확인해 주세요.");
            enabled = false;
            return;
        }

        if (buildingPrefabs == null ||
            buildingPrefabs.Length == 0)
        {
            Debug.LogError("건물 Prefab을 등록해 주세요.");
            enabled = false;
            return;
        }

        // 화면 왼쪽부터 건물 배치 시작
        nextSpawnX = GetCameraLeft() - 5f;

        UpdateBuildings();
    }

    void Update()
    {
        UpdateBuildings();
    }

    void UpdateBuildings()
    {
        // 카메라 앞쪽까지 건물 생성
        float targetX = GetCameraRight() + spawnAheadDistance;

        while (enabled && nextSpawnX < targetX)
        {
            SpawnBuilding();
        }

        // 카메라 뒤쪽의 건물 삭제
        CleanupBuildings();
    }

    void SpawnBuilding()
    {
        // 랜덤 Prefab 선택
        GameObject prefab = buildingPrefabs[
            Random.Range(0, buildingPrefabs.Length)
        ];

        // 건물 생성
        GameObject building = Instantiate(
            prefab,
            Vector3.zero,
            Quaternion.identity,
            transform
        );

        // 자식 오브젝트까지 SpriteRenderer 검색
        SpriteRenderer[] renderers =
            building.GetComponentsInChildren<SpriteRenderer>();

        if (renderers.Length == 0)
        {
            Debug.LogWarning("SpriteRenderer가 없는 건물입니다.");
            Destroy(building);
            enabled = false;
            return;
        }

        // 모든 SpriteRenderer의 영역 합산
        Bounds bounds = renderers[0].bounds;

        foreach (SpriteRenderer sr in renderers)
        {
            bounds.Encapsulate(sr.bounds);
        }

        // 건물이 배치 가능한 높이 범위 계산
        float minCenterY = minY + bounds.extents.y;
        float maxCenterY = maxY - bounds.extents.y;

        if (minCenterY > maxCenterY)
        {
            Debug.LogWarning("건물 크기에 비해 Y 배치 영역이 좁습니다.");
            Destroy(building);
            enabled = false;
            return;
        }

        // 랜덤 높이 선택
        float randomY = Random.Range(
            minCenterY,
            maxCenterY
        );

        // 건물의 왼쪽 끝을 다음 배치 위치에 맞춤
        Vector3 offset = new Vector3(
            nextSpawnX - bounds.min.x,
            randomY - bounds.center.y,
            0f
        );

        building.transform.position += offset;

        // 건물 렌더링 순서 설정
        foreach (SpriteRenderer sr in renderers)
        {
            sr.sortingLayerName = "Background";
            sr.sortingOrder = -1;
        }

        // 생성된 건물 등록
        spawnedBuildings.Add(building);

        // 실제 건물의 오른쪽 끝을 기준으로 다음 위치 계산
        Bounds finalBounds = renderers[0].bounds;

        foreach (SpriteRenderer sr in renderers)
        {
            finalBounds.Encapsulate(sr.bounds);
        }

        nextSpawnX = finalBounds.max.x +
            Random.Range(minSpacing, maxSpacing);
    }

    void CleanupBuildings()
    {
        float cameraLeft = GetCameraLeft() - cleanupDistance;

        for (int i = spawnedBuildings.Count - 1; i >= 0; i--)
        {
            GameObject building = spawnedBuildings[i];

            if (building == null)
            {
                spawnedBuildings.RemoveAt(i);
                continue;
            }

            SpriteRenderer[] renderers =
                building.GetComponentsInChildren<SpriteRenderer>();

            if (renderers.Length == 0)
                continue;

            Bounds bounds = renderers[0].bounds;

            foreach (SpriteRenderer sr in renderers)
            {
                bounds.Encapsulate(sr.bounds);
            }

            if (bounds.max.x < cameraLeft)
            {
                Destroy(building);
                spawnedBuildings.RemoveAt(i);
            }
        }
    }

    float GetCameraLeft()
    {
        return mainCamera.transform.position.x -
            mainCamera.orthographicSize * mainCamera.aspect;
    }

    float GetCameraRight()
    {
        return mainCamera.transform.position.x +
            mainCamera.orthographicSize * mainCamera.aspect;
    }
}
