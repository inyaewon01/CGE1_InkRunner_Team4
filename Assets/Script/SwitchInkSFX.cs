using InkRunner.BlackInkPrototype;
using UnityEngine;

/// <summary>
/// 플레이어가 잉크 색상을 전환할 때(흰색 ↔ 검은색)에만 SwitchInkSFX 오디오 소스를 재생합니다.
/// </summary>
public class SwitchInkSFX : MonoBehaviour
{
    [Header("오디오 설정")]
    [SerializeField] private AudioSource source;

    [Header("추적 대상 (비워 두면 씬에서 BlackInkTestController 자동 탐색)")]
    [SerializeField] private BlackInkTestController controller;

    private BlackInkTestController subscribedController;

    private void Awake()
    {
        if (source == null)
        {
            source = GetComponent<AudioSource>();
        }

        if (source != null)
        {
            source.playOnAwake = false;
            source.loop = false;
            if (source.isPlaying)
            {
                source.Stop();
            }
        }
    }

    private void OnEnable()
    {
        ResolveController();
        UpdateSubscription();
    }

    private void Start()
    {
        ResolveController();
        UpdateSubscription();
    }

    private void Update()
    {
        if (subscribedController == null)
        {
            ResolveController();
            UpdateSubscription();
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
        if (source != null && source.isPlaying)
        {
            source.Stop();
        }
    }

    public void SetController(BlackInkTestController targetController)
    {
        controller = targetController;
        UpdateSubscription();
    }

    private void ResolveController()
    {
        if (controller != null)
        {
            return;
        }

        controller = FindAnyObjectByType<BlackInkTestController>();
    }

    private void UpdateSubscription()
    {
        if (subscribedController == controller)
        {
            return;
        }

        Unsubscribe();

        if (controller != null)
        {
            controller.InkSwitched += HandleInkSwitched;
            subscribedController = controller;
        }
    }

    private void Unsubscribe()
    {
        if (subscribedController != null)
        {
            subscribedController.InkSwitched -= HandleInkSwitched;
            subscribedController = null;
        }
    }

    private void HandleInkSwitched()
    {
        if (source == null || !source.enabled || !source.gameObject.activeInHierarchy)
        {
            return;
        }

        source.Play();
    }
}
