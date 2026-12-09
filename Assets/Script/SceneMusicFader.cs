using System.Collections;
using UnityEngine;

/// <summary>
/// 씬 진입 시 AudioSource의 BGM을 부드럽게 페이드 인하는 컴포넌트입니다.
/// Awake 시점의 AudioSource.volume을 목표 볼륨으로 사용합니다.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SceneMusicFader : MonoBehaviour
{
    [SerializeField] private bool fadeInOnStart = true;
    [SerializeField] private float fadeInDuration = 0.5f;

    private AudioSource audioSource;
    private float targetVolume;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            return;

        targetVolume = audioSource.volume;

        if (fadeInOnStart)
        {
            audioSource.volume = 0f;
        }
    }

    private void Start()
    {
        if (!fadeInOnStart || audioSource == null)
            return;

        if (!audioSource.isPlaying)
        {
            audioSource.Play();
        }

        if (fadeInDuration <= 0f)
        {
            audioSource.volume = targetVolume;
            return;
        }

        StartCoroutine(FadeInRoutine());
    }

    private IEnumerator FadeInRoutine()
    {
        float elapsed = 0f;

        while (elapsed < fadeInDuration)
        {
            if (audioSource == null)
                yield break;

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            audioSource.volume = Mathf.Lerp(0f, targetVolume, t);
            yield return null;
        }

        if (audioSource != null)
        {
            audioSource.volume = targetVolume;
        }
    }
}
