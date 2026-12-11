using System.Collections.Generic;
using UnityEngine;

public class ItemSpawner : MonoBehaviour
{
    [Header("Camera Settings")]
    public Camera mainCamera;

    [Header("Item Prefabs")]
    public GameObject[] itemPrefabs;

    [Header("Spawn Settings")]
    [Tooltip("카메라 오른쪽 끝에서 얼마나 앞쪽까지 미리 생성할지")]
    public float spawnAheadDistance = 25f;

    [Tooltip("게임 시작 시 첫 아이템이 등장할 카메라 오른쪽 기준 오프셋")]
    public float initialSpawnOffset = 5f;

    [Tooltip("아이템 간 최소/최대 X 간격")]
    public float minSpacing = 12f;
    public float maxSpacing = 25f;

    [Tooltip("스폰 위치 도달 시 실제로 아이템이 등장할 확률 (0 ~ 1)")]
    [Range(0f, 1f)]
    public float spawnChance = 0.7f;

    [Header("Vertical Settings")]
    public float minY = -1.5f;
    public float maxY = 2.5f;

    [Header("Cleanup Settings")]
    public float cleanupDistance = 15f;

    private float nextSpawnX;
    private List<GameObject> spawnedItems = new List<GameObject>();

    void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera == null || !mainCamera.orthographic)
        {
            Debug.LogError("Orthographic Main Camera를 확인해 주세요.");
            enabled = false;
            return;
        }

        if (itemPrefabs == null || itemPrefabs.Length == 0)
        {
            Debug.LogError("아이템 Prefab을 등록해 주세요.");
            enabled = false;
            return;
        }

        // 무한 루프 방지용 최소 간격 보정
        minSpacing = Mathf.Max(1f, minSpacing);
        maxSpacing = Mathf.Max(minSpacing, maxSpacing);

        // 플레이어 앞쪽(카메라 오른쪽 바깥)부터 아이템 생성 시작
        nextSpawnX = GetCameraRight() + initialSpawnOffset;
    }

    void Update()
    {
        UpdateItems();
    }

    void UpdateItems()
    {
        float targetX = GetCameraRight() + spawnAheadDistance;

        while (enabled && nextSpawnX < targetX)
        {
            TrySpawnItem();
        }

        CleanupItems();
    }

    void TrySpawnItem()
    {
        // 확률 체크: 통과하지 못하면 이번 위치는 건너뛰고 다음 위치로 이동
        if (Random.value <= spawnChance)
        {
            GameObject prefab = itemPrefabs[Random.Range(0, itemPrefabs.Length)];

            if (prefab != null)
            {
                float randomY = Random.Range(minY, maxY);
                Vector3 spawnPos = new Vector3(nextSpawnX, randomY, 0f);

                // 처음부터 목표 위치에 바로 생성 (원점 충돌 방지)
                GameObject item = Instantiate(prefab, spawnPos, Quaternion.identity, transform);
                spawnedItems.Add(item);
            }
        }

        // 아이템이 생성되었든 건너뛰었든 다음 스폰 위치 갱신
        nextSpawnX += Random.Range(minSpacing, maxSpacing);
    }

    void CleanupItems()
    {
        float cameraLeft = GetCameraLeft() - cleanupDistance;

        for (int i = spawnedItems.Count - 1; i >= 0; i--)
        {
            GameObject item = spawnedItems[i];

            // 플레이어가 먹어서 이미 파괴된 아이템은 리스트에서 조용히 제거
            if (item == null)
            {
                spawnedItems.RemoveAt(i);
                continue;
            }

            // 화면 왼쪽 밖으로 충분히 지나간 미획득 아이템 삭제
            if (item.transform.position.x < cameraLeft)
            {
                Destroy(item);
                spawnedItems.RemoveAt(i);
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