using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 스코어 씬(ScoreScene)의 UI 버튼 이벤트 및 씬 전환을 관리하는 매니저 클래스입니다.
/// - 중복 클릭 방지 및 SceneManager 싱글톤 연동 (미존재 시 폴백 로드)
/// </summary>
[DefaultExecutionOrder(-110)] // Select the panorama before MenuBackdropFraming frames the camera.
public class ScoreUIManager : MonoBehaviour
{
    private const string TITLE_SCENE_NAME = "TitleScene";
    private const string PLAY_SCENE_NAME = "Ingame";

    [Header("=== UI Blocking & Canvas Group ===")]
    [Tooltip("씬 전환 중 전체 UI 입력 차단(중복 클릭 방지)을 위한 CanvasGroup")]
    [SerializeField] private CanvasGroup mainCanvasGroup;

    [Header("=== Score Menu Buttons ===")]
    [Tooltip("타이틀 씬으로 돌아가는 버튼")]
    [SerializeField] private Button toTitleButton;

    [Tooltip("인게임 씬을 다시 시작하는 버튼")]
    [SerializeField] private Button restartButton;

    [Header("Score Background")]
    [SerializeField] private SpriteRenderer[] panoramaTiles;
    [SerializeField] private Sprite secondStagePanorama;
    [SerializeField] private Sprite thirdStagePanorama;

    [Header("Score Header")]
    [SerializeField] private Image resultHeaderImage;
    [SerializeField] private Sprite gameOverSprite;
    [SerializeField] private Sprite endSprite;

    [Header("Score Portrait")]
    [SerializeField] private Image resultPortrait;
    [SerializeField] private Sprite lowBlackPortrait;
    [SerializeField] private Sprite lowWhitePortrait;
    [SerializeField] private Sprite highBlackPortrait;
    [SerializeField] private Sprite highWhitePortrait;

    [Header("Score Audio")]
    [SerializeField] private AudioClip lowScoreSound;
    [SerializeField] private AudioClip highScoreSound;

    private const int HighScoreThreshold = 30000;
    private AudioSource sfxSource;

    private bool isTransitioning = false;

    private void Awake()
    {
        ApplyStagePanorama();
        ApplyResultHeader();
        ApplyResultPortrait();
        RegisterButtonEvents();
    }

    private void ApplyResultHeader()
    {
        if (!resultHeaderImage) return;

        bool isHighScore = InkRunner.BlackInkPrototype.BlackInkTestController.LastRunScore > HighScoreThreshold;
        Sprite targetSprite = isHighScore ? endSprite : gameOverSprite;
        if (targetSprite != null)
            resultHeaderImage.sprite = targetSprite;
    }

    private void ApplyResultPortrait()
    {
        if (!resultPortrait) return;

        bool white = InkRunner.BlackInkPrototype.BlackInkTestController.LastRunWasWhite;
        resultPortrait.sprite = InkRunner.BlackInkPrototype.BlackInkTestController.LastRunScore > 30000
            ? (white ? highWhitePortrait : highBlackPortrait)
            : (white ? lowWhitePortrait : lowBlackPortrait);
    }

    private void ApplyStagePanorama()
    {
        Sprite panorama = InkRunner.BlackInkPrototype.BlackInkTestController.LastRunStage switch
        {
            2 => secondStagePanorama,
            3 => thirdStagePanorama,
            _ => null
        };
        if (panorama == null || panoramaTiles == null) return;

        foreach (SpriteRenderer tile in panoramaTiles)
            if (tile != null) tile.sprite = panorama;
    }

    private void Start()
    {
        InitializeUI();
        PlayResultSound();
    }

    private void PlayResultSound()
    {
        AudioClip clip = InkRunner.BlackInkPrototype.BlackInkTestController.LastRunScore >= HighScoreThreshold
            ? highScoreSound
            : lowScoreSound;
        if (!clip) return;

        if (!sfxSource)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
        }
        sfxSource.PlayOneShot(clip);
    }

    private void OnDestroy()
    {
        UnregisterButtonEvents();
    }

    private void RegisterButtonEvents()
    {
        if (toTitleButton != null)
            toTitleButton.onClick.AddListener(OnClickToTitleButton);

        if (restartButton != null)
            restartButton.onClick.AddListener(OnClickRestartButton);
    }

    private void UnregisterButtonEvents()
    {
        if (toTitleButton != null)
            toTitleButton.onClick.RemoveListener(OnClickToTitleButton);

        if (restartButton != null)
            restartButton.onClick.RemoveListener(OnClickRestartButton);
    }

    private void InitializeUI()
    {
        isTransitioning = false;
        SetInteractionsEnabled(true);
    }

    private void OnClickToTitleButton()
    {
        TransitionToScene(TITLE_SCENE_NAME, usePlayLoader: false);
    }

    private void OnClickRestartButton()
    {
        TransitionToScene(PLAY_SCENE_NAME, usePlayLoader: true);
    }

    private void TransitionToScene(string fallbackSceneName, bool usePlayLoader)
    {
        if (isTransitioning)
            return;

        isTransitioning = true;
        SetInteractionsEnabled(false);

        // 일시정지/종료 상태에서 넘어왔을 경우를 대비해 시간 배율 복구
        Time.timeScale = 1f;

        if (SceneManager.Instance != null)
        {
            if (usePlayLoader)
                SceneManager.Instance.LoadPlay(UnlockInteractionsOnLoadFailure);
            else
                SceneManager.Instance.LoadTitle(UnlockInteractionsOnLoadFailure);
            return;
        }

        // 폴백: 씬에 SceneManager가 없을 경우 직접 비동기 로드 실행
        StartCoroutine(LoadSceneAsyncFallback(fallbackSceneName));
    }

    private void SetInteractionsEnabled(bool isEnabled)
    {
        if (mainCanvasGroup != null)
        {
            mainCanvasGroup.interactable = isEnabled;
            mainCanvasGroup.blocksRaycasts = isEnabled;
        }

        if (toTitleButton != null)
            toTitleButton.interactable = isEnabled;

        if (restartButton != null)
            restartButton.interactable = isEnabled;
    }

    private void UnlockInteractionsOnLoadFailure()
    {
        isTransitioning = false;
        SetInteractionsEnabled(true);
    }

    private IEnumerator LoadSceneAsyncFallback(string sceneName)
    {
        AsyncOperation asyncOperation = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName);

        if (asyncOperation == null)
        {
            Debug.LogError($"[ScoreUIManager] '{sceneName}' 씬을 로드할 수 없습니다. Build Settings에 해당 씬이 추가되어 있는지 확인하세요.");
            UnlockInteractionsOnLoadFailure();
            yield break;
        }

        while (!asyncOperation.isDone)
        {
            yield return null;
        }
    }
}
