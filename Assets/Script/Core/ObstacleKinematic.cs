using UnityEngine;

/// <summary>
/// obstacle_3 전용 Kinematic 장애물 컴포넌트.
/// Obstacle.cs의 충돌 판정 기능을 그대로 포함하며,
/// Rigidbody2D(Kinematic)를 이용해 Pivot을 기준으로 원형 회전합니다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class ObstacleKinematic : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  Obstacle 공통 설정 (Obstacle.cs 동일)
    // ─────────────────────────────────────────────
    [Header("장애물 설정")]
    [Tooltip("장애물 식별 이름 (예: obstacle_3)")]
    [SerializeField] private string obstacleName = "obstacle_3";

    [Tooltip("충돌 시 즉사 여부 (기본값: true)")]
    [SerializeField] private bool isInstantKill = true;

    // ─────────────────────────────────────────────
    //  Kinematic 원형 회전 설정
    // ─────────────────────────────────────────────
    [Header("원형 회전 설정")]
    [Tooltip("초당 회전 속도 (도/초)")]
    [SerializeField] private float rotateSpeed = 120f;

    [Tooltip("시계 방향 회전 여부 (체크: 시계 방향, 해제: 반시계 방향)")]
    [SerializeField] private bool clockwise = true;

    // ─────────────────────────────────────────────
    //  프로퍼티
    // ─────────────────────────────────────────────
    public string ObstacleName => obstacleName;
    public bool IsInstantKill  => isInstantKill && isActiveAndEnabled;

    // ─────────────────────────────────────────────
    //  내부 상태
    // ─────────────────────────────────────────────
    private Rigidbody2D rb;
    private Collider2D  col2D;

    // ─────────────────────────────────────────────
    //  Unity 생명주기
    // ─────────────────────────────────────────────
    private void Awake()
    {
        col2D = GetComponent<Collider2D>();
        rb    = GetComponent<Rigidbody2D>();

        // Kinematic 설정 강제화
        rb.bodyType               = RigidbodyType2D.Kinematic;
        rb.interpolation          = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (string.IsNullOrEmpty(obstacleName))
            obstacleName = gameObject.name;
    }

    private void Reset()
    {
        obstacleName = gameObject.name;
    }

    private void FixedUpdate()
    {
        RotateAroundPivot();
    }

    // ─────────────────────────────────────────────
    //  Pivot 기준 원형 회전 (Kinematic MoveRotation)
    // ─────────────────────────────────────────────
    private void RotateAroundPivot()
    {
        float dir = clockwise ? -1f : 1f;
        float nextAngle = rb.rotation + dir * rotateSpeed * Time.fixedDeltaTime;
        rb.MoveRotation(nextAngle);
    }

    // ─────────────────────────────────────────────
    //  충돌 처리 (Obstacle.cs 동일 로직)
    // ─────────────────────────────────────────────
    private void HandleCollision(GameObject targetObject)
    {
        if (!isActiveAndEnabled) return;

        // 1. InkWarriorCollision 컴포넌트 탐색
        if (targetObject.TryGetComponent<InkWarriorCollision>(out var warrior) ||
            (warrior = targetObject.GetComponentInParent<InkWarriorCollision>()) != null ||
            (warrior = targetObject.GetComponentInChildren<InkWarriorCollision>()) != null)
        {
            // Obstacle 대신 ObstacleKinematic을 넘기기 위해 임시 Obstacle 래퍼 없이
            // HitByObstacle이 Obstacle 타입을 요구하면 아래 주석 해제 후 사용:
            // warrior.HitByObstacle(GetComponent<Obstacle>());

            // InkWarriorCollision.HitByObstacle 시그니처가 MonoBehaviour / 인터페이스를
            // 받도록 리팩터링되기 전까지는 직접 처리
            ApplyPlayerStop(targetObject);
            TriggerGameFail();
            return;
        }

        // 2. InkWarriorCollision 없을 때 태그/이름으로 폴백
        if (targetObject.CompareTag("Player") || targetObject.name.Contains("Inkwarrior"))
        {
            ApplyPlayerStop(targetObject);
            TriggerGameFail();
        }
    }

    private void ApplyPlayerStop(GameObject targetObject)
    {
        if (targetObject.TryGetComponent<Rigidbody2D>(out var playerRb))
        {
            playerRb.linearVelocity  = Vector2.zero;
            playerRb.angularVelocity = 0f;
            playerRb.constraints     = RigidbodyConstraints2D.FreezeAll;
            playerRb.simulated       = false;
        }

        if (targetObject.TryGetComponent<Animator>(out var anim))
        {
            anim.speed = 0f;
        }
    }

    private void TriggerGameFail()
    {
        var controller = FindAnyObjectByType<InkRunner.BlackInkPrototype.BlackInkTestController>();
        if (controller != null)
        {
            controller.Fail($"장애물({obstacleName}) 충돌");
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleCollision(other.gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleCollision(collision.gameObject);
    }

    // ─────────────────────────────────────────────
    //  에디터 Gizmo (회전 Pivot 및 궤적 시각화)
    // ─────────────────────────────────────────────
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 pivot = transform.position;

        // 회전 중심(Pivot) 표시
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(pivot, 0.08f);

        // 회전 방향/반경 가이드 원 표시
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
        const int segments = 32;
        const float radius = 0.5f;
        Vector3 prev = pivot + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 next = pivot + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
#endif
}
