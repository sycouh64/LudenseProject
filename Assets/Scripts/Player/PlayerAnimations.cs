using UnityEngine;
using static PlayerMove;

// 플레이어 애니메이터 파라미터 갱신
//  Speed: 이동 입력 크기 (0 = 대기, 0.1 초과 = 달리기). 상하좌우 어느 방향이든 달린다
//  좌우 방향은 PlayerMove가 localScale.x로 뒤집으므로 달리기 애니메이션은 오른쪽 기준으로 만들어져 있다
public class PlayerAnimations : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private Animator anim;

    void Awake()
    {
        anim = GetComponent<Animator>();
    }

    private void Update()
    {
        if (anim == null) return;
        anim.SetFloat(SpeedHash, Mathf.Clamp01(inputVec.magnitude));
    }
}
