using UnityEngine;

public class Obstacle3Sound : MonoBehaviour
{
    [SerializeField] private AudioSource obstacleAudio;

    void Awake()
    {
        // 인스펙터에서 직접 연결하지 않을 경우 자동으로 자식에서 찾음
        if (obstacleAudio == null)
        {
            obstacleAudio = GetComponentInChildren<AudioSource>();
        }
    }

    // 카메라 화면에 보이기 시작할 때 자동 호출
    void OnBecameVisible()
    {
        if (obstacleAudio != null && !obstacleAudio.isPlaying)
        {
            obstacleAudio.Play();
        }
    }

    // 카메라 화면에서 완전히 사라졌을 때 자동 호출
    void OnBecameInvisible()
    {
        if (obstacleAudio != null && obstacleAudio.isPlaying)
        {
            obstacleAudio.Stop();
        }
    }
}
