using System;
using System.Collections;
using UnityEngine;

public class SceneManager : MonoBehaviour
{
    // 싱글톤 인스턴스
    public static SceneManager Instance { get; private set; }

    // 이름 정의
    private const string TITLE_SCENE = "TitleScene";
    private const string PLAY_SCENE = "Ingame";
    private const string SCORE_SCENE = "ScoreScene";
    private const string GUIDE_SCENE = "GuideScene";

    // 현재 씬을 로딩하고 있는지 확인
    public bool IsLoading { get; private set; }


    // 싱글톤 초기화
    private void Awake()
    {
        // 이미 SceneManager가 존재하고
        // 현재 오브젝트가 기존 인스턴스가 아니라면
        if (Instance != null && Instance != this)
        {
            // 중복 생성된 오브젝트 제거
            Destroy(gameObject);
            return;
        }

        // 현재 인스턴스 등록
        Instance = this;

        // 씬 전환 시에도 오브젝트 유지
        DontDestroyOnLoad(gameObject);
    }


    // ==========================================
    // 씬 전환 함수
    // ==========================================

    // 타이틀 씬으로 이동
    public void LoadTitle()
    {
        LoadScene(TITLE_SCENE);
    }

    // 타이틀 씬으로 이동 (실패 콜백 포함)
    public void LoadTitle(Action onLoadFailed)
    {
        LoadScene(TITLE_SCENE, null, 0f, onLoadFailed);
    }

    // 플레이 씬으로 이동
    public void LoadPlay()
    {
        LoadScene(PLAY_SCENE);
    }

    // 플레이 씬으로 이동 (실패 콜백 포함)
    public void LoadPlay(Action onLoadFailed)
    {
        LoadScene(PLAY_SCENE, null, 0f, onLoadFailed);
    }

    // 플레이 씬으로 이동 (BGM 페이드 아웃 포함)
    public void LoadPlay(AudioSource fadeOutAudio, float fadeOutDuration, Action onLoadFailed = null)
    {
        LoadScene(PLAY_SCENE, fadeOutAudio, fadeOutDuration, onLoadFailed);
    }

    // 스코어 씬으로 이동
    public void LoadScore()
    {
        LoadScene(SCORE_SCENE);
    }

    // 조작 안내 씬 추가 로드 (TitleScene 전용)
    public void LoadGuide()
    {
        if (IsLoading)
            return;

        // 이미 로드되어 있다면 중복 실행 방지
        if (UnityEngine.SceneManagement.SceneManager
            .GetSceneByName(GUIDE_SCENE).isLoaded)
            return;

        StartCoroutine(LoadAdditiveSceneRoutine(GUIDE_SCENE));
    }

    // 조작 안내 씬 언로드 (TitleScene 전용)
    public void UnloadGuide()
    {
        if (IsLoading)
            return;

        StartCoroutine(UnloadGuideRoutine());
    }


    // ==========================================
    // 씬 로딩 요청
    // ==========================================

    private void LoadScene(string sceneName, AudioSource fadeOutAudio = null, float fadeOutDuration = 0f, Action onLoadFailed = null)
    {
        // 중복 로딩 방지
        if (IsLoading)
            return;

        // 비동기 씬 로딩 코루틴 실행
        StartCoroutine(LoadSceneRoutine(sceneName, fadeOutAudio, fadeOutDuration, onLoadFailed));
    }


    // ==========================================
    // 비동기 씬 로딩
    // ==========================================

    private IEnumerator LoadSceneRoutine(string sceneName, AudioSource fadeOutAudio, float fadeOutDuration, Action onLoadFailed)
    {
        // 로딩 상태 활성화
        IsLoading = true;

        // Unity 기본 SceneManager 호출
        // 사용자 정의 SceneManager와 이름이 같으므로
        // 전체 네임스페이스를 명시한다.
        AsyncOperation operation =
            UnityEngine.SceneManagement.SceneManager
                .LoadSceneAsync(sceneName);

        // 로딩 작업 생성 실패 시 종료
        if (operation == null)
        {
            Debug.LogError($"[SceneManager] '{sceneName}' 씬을 로드할 수 없습니다. Build Settings에 해당 씬이 추가되어 있는지 확인하세요.");
            IsLoading = false;
            onLoadFailed?.Invoke();
            yield break;
        }

        bool shouldFadeOutAudio = fadeOutAudio != null && fadeOutDuration > 0f && fadeOutAudio.isPlaying;
        if (shouldFadeOutAudio)
        {
            // BGM 페이드 아웃과 비동기 로딩을 동시에 진행하기 위해 활성화 대기
            operation.allowSceneActivation = false;

            float startVolume = fadeOutAudio.volume;
            float elapsed = 0f;

            while (elapsed < fadeOutDuration)
            {
                if (fadeOutAudio == null)
                    break;

                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOutDuration);
                fadeOutAudio.volume = Mathf.Lerp(startVolume, 0f, t);
                yield return null;
            }

            if (fadeOutAudio != null)
            {
                fadeOutAudio.volume = 0f;
                fadeOutAudio.Stop();
            }

            // 씬 로딩이 90%에 도달할 때까지 대기 후 활성화
            while (operation.progress < 0.9f)
            {
                yield return null;
            }

            operation.allowSceneActivation = true;
        }

        // 씬 로딩이 완료될 때까지 대기
        while (!operation.isDone)
        {
            // 다음 프레임까지 대기
            yield return null;
        }

        // 로딩 완료
        IsLoading = false;
    }

    // Additive 씬 로딩
    private IEnumerator LoadAdditiveSceneRoutine(string sceneName)
    {
        IsLoading = true;

        AsyncOperation operation =
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
                sceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Additive
            );

        if (operation == null)
        {
            Debug.LogError(
                $"[SceneManager] '{sceneName}' 씬 추가 로드 실패"
            );

            IsLoading = false;
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        IsLoading = false;
    }

    // Additive 씬 언로드
    private IEnumerator UnloadGuideRoutine()
    {
        UnityEngine.SceneManagement.Scene guideScene =
            UnityEngine.SceneManagement.SceneManager
                .GetSceneByName(GUIDE_SCENE);

        if (!guideScene.isLoaded)
            yield break;

        IsLoading = true;

        AsyncOperation operation =
            UnityEngine.SceneManagement.SceneManager
                .UnloadSceneAsync(guideScene);

        if (operation == null)
        {
            Debug.LogError("[SceneManager] GuideScene 언로드 실패");

            IsLoading = false;
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        IsLoading = false;
    }
}
