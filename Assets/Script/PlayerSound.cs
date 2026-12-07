using UnityEngine;

public class PlayerSound : MonoBehaviour
{
    [SerializeField] private AudioSource moveAudio; // 인스펙터에서 자식 오브젝트 연결
    private Rigidbody2D rb;

    // 쿠키런류 게임이라면 바닥에 닿아있는지 체크하는 변수가 보통 있습니다.
    private bool isGrounded = true;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // 인스펙터에서 직접 연결하지 않고 코드로 찾고 싶다면 아래 주석 해제
        // moveAudio = GetComponentInChildren<AudioSource>();
    }

    void Update()
    {
        // X축 속도가 거의 0이 아니면 움직이는 것으로 판단 (오차 방지를 위해 0.1f 사용)
        bool isMoving = Mathf.Abs(rb.linearVelocity.x) > 0.1f; // Unity 6 미만은 rb.velocity.x 사용

        // 움직이고 있고 + 바닥에 닿아 있을 때만 재생
        if (isMoving && isGrounded)
        {
            if (!moveAudio.isPlaying) // 핵심: 이미 재생 중이 아닐 때만 Play() 호출
            {
                moveAudio.Play();
            }
        }
        else
        {
            if (moveAudio.isPlaying)
            {
                moveAudio.Stop(); // 이어서 재생하고 싶다면 Pause() 사용
            }
        }
    }
}
