using InkRunner.BlackInkPrototype;
using UnityEngine;

/// <summary>
/// 플레이어가 검은색 또는 하얀색 잉크를 실제로 사용하는 동안에만 DrawingSFX 오디오 소스를 재생합니다.
/// </summary>
public class DrawingSFX : MonoBehaviour
{
    [Header("오디오 설정")]
    [SerializeField] private AudioSource source;

    [Header("추적 대상 (비워 두면 씬에서 BlackInkTestController 자동 탐색)")]
    [SerializeField] private BlackInkTestController controller;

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
        ResolveController();
        SyncPlayback(false);
    }

    private void OnDisable()
    {
        SyncPlayback(false);
    }

    private void LateUpdate()
    {
        if (controller == null)
        {
            ResolveController();
        }

        SyncPlayback(ShouldPlayAudio());
    }

    public void SetController(BlackInkTestController targetController)
    {
        controller = targetController;
    }

    private void ResolveController()
    {
        if (controller != null)
        {
            return;
        }

        controller = FindAnyObjectByType<BlackInkTestController>();
    }

    private bool ShouldPlayAudio()
    {
        return controller != null && controller.IsUsingInk;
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
