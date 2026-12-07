using UnityEngine;

/// <summary>
/// Inkwarrior가 실제로 움직일 때에만 RunningSFX 오디오 소스를 재생하는 스크립트입니다.
/// 일시정지(Time.timeScale == 0), 사망/정지, 벽 막힘 등 비이동 상태에서는 재생을 멈춥니다.
/// </summary>
public class RunningSFX : MonoBehaviour
{
    [Header("오디오 설정")]
    [SerializeField] private AudioSource source;

    [Header("추적 대상 (비워 두면 씬에서 Inkwarrior 자동 탐색)")]
    [SerializeField] private Transform target;

    [Header("이동 판정 설정")]
    [Tooltip("이 속도(월드 단위/초) 이상으로 이동할 때 움직이는 것으로 판정합니다.")]
    [SerializeField, Min(0.001f)] private float minMoveSpeed = 0.05f;

    [Tooltip("짧은 물리 프레임 전환으로 오디오가 끊기지 않도록 유지하는 유예 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float stopGraceSeconds = 0.06f;

    private Rigidbody2D targetRigidbody;
    private InkWarriorCollision targetCollision;
    private Vector2 previousPhysicsPosition;
    private bool hasPreviousPhysicsPosition;
    private bool isMovingInPhysics;
    private float lastMovingTime = float.NegativeInfinity;

    public AudioSource Source => source;
    public bool IsTargetMoving => ShouldPlayAudio();

    private void Awake()
    {
        if (source == null)
        {
            source = GetComponent<AudioSource>();
        }

        if (source != null)
        {
            source.playOnAwake = false;
            if (source.isPlaying)
            {
                source.Stop();
            }
        }
    }

    private void Start()
    {
        ResolveTarget();
        SyncPlayback(false);
    }

    private void OnEnable()
    {
        ResetTracking();
    }

    private void OnDisable()
    {
        ResetTracking();
        SyncPlayback(false);
    }

    private void FixedUpdate()
    {
        if (target == null)
        {
            ResolveTarget();
        }

        if (!CanTargetMove())
        {
            ResetTracking();
            return;
        }

        Vector2 currentPosition = GetTargetPosition();
        if (!hasPreviousPhysicsPosition)
        {
            previousPhysicsPosition = currentPosition;
            hasPreviousPhysicsPosition = true;
            isMovingInPhysics = false;
            return;
        }

        float distance = Vector2.Distance(currentPosition, previousPhysicsPosition);
        previousPhysicsPosition = currentPosition;

        float speed = Time.fixedDeltaTime > 0f ? distance / Time.fixedDeltaTime : 0f;
        isMovingInPhysics = speed >= minMoveSpeed;
        if (isMovingInPhysics)
        {
            lastMovingTime = Time.time;
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            ResolveTarget();
        }

        if (!CanTargetMove())
        {
            ResetTracking();
            SyncPlayback(false);
            return;
        }

        SyncPlayback(ShouldPlayAudio());
    }

    /// <summary>
    /// 추적할 Inkwarrior Transform을 외부에서 직접 지정합니다.
    /// </summary>
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        CacheTargetComponents();
        ResetTracking();
    }

    private void ResolveTarget()
    {
        if (target != null)
        {
            CacheTargetComponents();
            return;
        }

        var collision = FindAnyObjectByType<InkWarriorCollision>();
        if (collision != null)
        {
            target = collision.transform;
            CacheTargetComponents();
            return;
        }

        var controller = FindAnyObjectByType<InkRunner.BlackInkPrototype.BlackInkTestController>();
        if (controller != null)
        {
            if (controller.character != null)
            {
                target = controller.character.transform;
            }
            else if (controller.characterBody != null)
            {
                target = controller.characterBody.transform;
            }

            if (target != null)
            {
                CacheTargetComponents();
                return;
            }
        }

        GameObject warrior = GameObject.Find("Inkwarrior");
        if (warrior == null)
        {
            warrior = GameObject.Find("Inkwarrior_BlackInkTest");
        }
        if (warrior == null)
        {
            warrior = GameObject.Find("Inkwarrior (original sprite + Animator, test variant)");
        }

        if (warrior == null)
        {
            try
            {
                warrior = GameObject.FindWithTag("Player");
            }
            catch (UnityException)
            {
                // "Player" 태그가 TagManager에 없는 경우 안전하게 무시
            }
        }

        if (warrior != null)
        {
            target = warrior.transform;
            CacheTargetComponents();
        }
    }

    private void CacheTargetComponents()
    {
        if (target == null)
        {
            targetRigidbody = null;
            targetCollision = null;
            return;
        }

        targetRigidbody = target.GetComponent<Rigidbody2D>();
        targetCollision = target.GetComponent<InkWarriorCollision>();
    }

    private bool CanTargetMove()
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            return false;
        }

        if (Time.timeScale <= 0f)
        {
            return false;
        }

        if (targetCollision != null && targetCollision.IsDead)
        {
            return false;
        }

        if (targetRigidbody != null)
        {
            if (!targetRigidbody.simulated)
            {
                return false;
            }

            if (targetRigidbody.constraints == RigidbodyConstraints2D.FreezeAll)
            {
                return false;
            }
        }

        return true;
    }

    private Vector2 GetTargetPosition()
    {
        return targetRigidbody != null ? targetRigidbody.position : (Vector2)target.position;
    }

    private bool ShouldPlayAudio()
    {
        if (!CanTargetMove())
        {
            return false;
        }

        return isMovingInPhysics || (Time.time - lastMovingTime <= stopGraceSeconds);
    }

    private void ResetTracking()
    {
        hasPreviousPhysicsPosition = false;
        isMovingInPhysics = false;
        lastMovingTime = float.NegativeInfinity;
    }

    private void SyncPlayback(bool shouldPlay)
    {
        if (source == null)
        {
            return;
        }

        if (shouldPlay)
        {
            if (!source.isPlaying && source.enabled && source.gameObject.activeInHierarchy)
            {
                source.Play();
            }
        }
        else
        {
            if (source.isPlaying)
            {
                source.Stop();
            }
        }
    }
}
