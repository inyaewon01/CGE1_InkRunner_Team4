using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 장애물을 오른쪽에서 왼쪽으로 직선 이동시키며,
/// Min X 이하로 벗어나면 Pool에 반환했다가 일정 시간 후 화면 오른쪽 랜덤 Y 위치에서 다시 꺼내 쓰는 컴포넌트.
/// ObstacleKinematic.cs의 회전(MoveRotation) 및 충돌 판정과 충돌하지 않도록
/// FixedUpdate에서 Rigidbody2D.MovePosition()으로 위치만 갱신합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ObstacleFlyLeft : MonoBehaviour
{
    [Header("비행 이동 설정")]
    [Tooltip("오른쪽에서 왼쪽으로 날아오는 속도 (단위/초)")]
    [SerializeField] private float flySpeed = 5f;

    [Header("Pool 반환 및 재등장 설정")]
    [Tooltip("이 X 좌표 이하로 벗어나면 Pool로 반환됩니다")]
    [SerializeField] private float minX = -20f;

    [Tooltip("Pool로 돌아간 뒤 다시 나타날 때까지의 대기 시간 (초)")]
    [SerializeField] private float respawnDelay = 4f;

    [Tooltip("체크 시 메인 카메라의 오른쪽 화면 밖에서 재등장합니다")]
    [SerializeField] private bool useCameraRightEdge = true;

    [Tooltip("카메라 오른쪽 끝에서 얼마나 더 바깥쪽에서 등장할지 (X 오프셋)")]
    [SerializeField] private float spawnOffsetX = 1.5f;

    [Tooltip("카메라 기준을 사용하지 않을 때의 재등장 X 좌표")]
    [SerializeField] private float fallbackSpawnX = 12f;

    [Tooltip("재등장 시 랜덤 Y 최소값")]
    [SerializeField] private float minY = 0.2843376f;

    [Tooltip("재등장 시 랜덤 Y 최대값")]
    [SerializeField] private float maxY = 3.5f;

    private Rigidbody2D rb;
    private bool isInPool;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        isInPool = false;
    }

    private void FixedUpdate()
    {
        if (isInPool) return;

        // MovePosition은 위치만 갱신하므로 ObstacleKinematic의 MoveRotation과 충돌하지 않음
        Vector2 nextPos = rb.position + Vector2.left * (flySpeed * Time.fixedDeltaTime);
        rb.MovePosition(nextPos);

        float despawnX = minX;
        if (useCameraRightEdge && Camera.main != null)
        {
            Camera cam = Camera.main;
            float depth = Mathf.Abs(transform.position.z - cam.transform.position.z);
            despawnX = cam.ViewportToWorldPoint(new Vector3(0f, 0.5f, depth)).x - spawnOffsetX;
        }

        if (nextPos.x <= despawnX)
        {
            ReturnToPool();
        }
    }

    public void ReturnToPool()
    {
        if (isInPool) return;
        isInPool = true;

        ObstacleFlyPoolRunner.Instance.ReturnAndScheduleRespawn(this, respawnDelay);
    }

    internal Vector2 GetNextSpawnPosition()
    {
        float spawnX = fallbackSpawnX;
        if (useCameraRightEdge && Camera.main != null)
        {
            Camera cam = Camera.main;
            float depth = Mathf.Abs(transform.position.z - cam.transform.position.z);
            Vector3 rightEdge = cam.ViewportToWorldPoint(new Vector3(1f, 0.5f, depth));
            spawnX = rightEdge.x + spawnOffsetX;
        }

        float upperY = Mathf.Max(minY, maxY);
        float spawnY = Random.Range(minY, upperY);
        return new Vector2(spawnX, spawnY);
    }

    internal void SpawnAt(Vector2 spawnPos)
    {
        var world = GetComponentInParent<InkRunner.BlackInkPrototype.EndlessInkWorld>(true);
        if (world && world.StageExitQueued) return;
        if (world) spawnPos.x = world.ClearBridgeSpawnX(spawnPos.x, GetComponentInChildren<SpriteRenderer>(true));
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        transform.position = new Vector3(spawnPos.x, spawnPos.y, transform.position.z);
        rb.position = spawnPos;
        rb.linearVelocity = Vector2.zero;
        gameObject.SetActive(true);
        Physics2D.SyncTransforms();
    }

    /// <summary>
    /// 비활성화된 장애물 대신 대기 타이머를 돌리고 Pool 큐를 관리하는 씬 전용 러너.
    /// </summary>
    private sealed class ObstacleFlyPoolRunner : MonoBehaviour
    {
        private static ObstacleFlyPoolRunner instance;
        private readonly Queue<ObstacleFlyLeft> pool = new Queue<ObstacleFlyLeft>();

        public static ObstacleFlyPoolRunner Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[ObstacleFlyPoolRunner]");
                    instance = go.AddComponent<ObstacleFlyPoolRunner>();
                }
                return instance;
            }
        }

        public void ReturnAndScheduleRespawn(ObstacleFlyLeft obstacle, float delay)
        {
            obstacle.gameObject.SetActive(false);
            pool.Enqueue(obstacle);
            StartCoroutine(RespawnRoutine(delay));
        }

        private IEnumerator RespawnRoutine(float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            if (pool.Count == 0) yield break;

            ObstacleFlyLeft obstacle = pool.Dequeue();
            if (obstacle == null) yield break;

            Vector2 spawnPos = obstacle.GetNextSpawnPosition();
            obstacle.SpawnAt(spawnPos);
        }
    }
}
