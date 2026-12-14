using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMove : MonoBehaviour
{
    // 탑뷰 플레이어 움직임 구현 (중력 없음, 8방향 이동)
    public float moveSpeed = 10f;

    private Rigidbody2D rb;
    public static Vector2 inputVec;
    public static float direction = 1; // 바라보는 좌우 방향 (1: 오른쪽, -1: 왼쪽)

    void Awake()
    {
        direction = 1;
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f; // 탑뷰이므로 중력 제거
        rb.freezeRotation = true;
    }

    void Update()
    {
        // 좌우 입력에 따라 바라보는 방향 전환
        if (inputVec.x > 0)
        {
            direction = 1;
        }
        else if (inputVec.x < 0)
        {
            direction = -1;
        }

        transform.localScale = new Vector3(direction, 1, 1);
    }

    private void FixedUpdate()
    {
        // 대각선 이동 시 속도가 빨라지지 않도록 정규화
        Vector2 moveDir = Vector2.ClampMagnitude(inputVec, 1f);
        rb.linearVelocity = moveDir * moveSpeed;
    }

    public void OnMove(InputValue value) // inputVec에 이동 입력 할당
    {
        inputVec = value.Get<Vector2>();
    }
}
