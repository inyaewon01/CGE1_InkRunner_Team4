using InkRunner.BlackInkPrototype;
using UnityEngine;

/// <summary>
/// Inkwarrior가 어떤 방식으로든 게임 오버가 되었을 때 GameOverSFX 오디오 소스를 1회 재생합니다.
/// </summary>
public class GameOverSFX : MonoBehaviour
{
    [Header("오디오 설정")]
    [SerializeField] private AudioSource source;

    [Header("추적 대상 (비워 두면 씬에서 자동 탐색)")]
    [SerializeField] private BlackInkTestController controller;
    [SerializeField] private InkWarriorCollision warriorCollision;

    private BlackInkTestController subscribedController;
    private InkWarriorCollision subscribedCollision;
    private bool hasPlayedForCurrentGameOver;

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
        ResolveTargets();
        UpdateSubscriptions();
    }

    private void Start()
    {
        ResolveTargets();
        UpdateSubscriptions();
    }

    private void Update()
    {
        if (subscribedController == null || subscribedCollision == null)
        {
            ResolveTargets();
            UpdateSubscriptions();
        }

        bool isGameOver = IsGameOverState();
        if (!isGameOver)
        {
            hasPlayedForCurrentGameOver = false;
        }
        else if (!hasPlayedForCurrentGameOver)
        {
            TriggerGameOverSound();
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

    private void ResolveTargets()
    {
        if (controller == null)
        {
            controller = FindAnyObjectByType<BlackInkTestController>();
        }

        if (warriorCollision == null)
        {
            if (controller != null && controller.character != null)
            {
                warriorCollision = controller.character.GetComponent<InkWarriorCollision>();
            }

            if (warriorCollision == null)
            {
                warriorCollision = FindAnyObjectByType<InkWarriorCollision>();
            }
        }
    }

    private void UpdateSubscriptions()
    {
        if (subscribedController != controller)
        {
            if (subscribedController != null)
            {
                subscribedController.GameOver -= HandleGameOver;
            }

            subscribedController = controller;
            if (subscribedController != null)
            {
                subscribedController.GameOver += HandleGameOver;
            }
        }

        if (subscribedCollision != warriorCollision)
        {
            if (subscribedCollision != null)
            {
                subscribedCollision.onGameOver.RemoveListener(HandleGameOver);
            }

            subscribedCollision = warriorCollision;
            if (subscribedCollision != null)
            {
                subscribedCollision.onGameOver.AddListener(HandleGameOver);
            }
        }
    }

    private void Unsubscribe()
    {
        if (subscribedController != null)
        {
            subscribedController.GameOver -= HandleGameOver;
            subscribedController = null;
        }

        if (subscribedCollision != null)
        {
            subscribedCollision.onGameOver.RemoveListener(HandleGameOver);
            subscribedCollision = null;
        }
    }

    private bool IsGameOverState()
    {
        bool controllerFailed = controller != null && controller.State == BlackInkTestController.TrialState.Failed;
        bool warriorDead = warriorCollision != null && warriorCollision.IsDead;
        return controllerFailed || warriorDead;
    }

    private void HandleGameOver()
    {
        TriggerGameOverSound();
    }

    private void TriggerGameOverSound()
    {
        if (hasPlayedForCurrentGameOver)
        {
            return;
        }

        hasPlayedForCurrentGameOver = true;
        if (source != null && source.enabled && source.gameObject.activeInHierarchy)
        {
            source.Play();
        }
    }
}
