using UnityEngine;
using UnityEngine.Rendering;

// 보스와 플레이어의 앞뒤 그리기 순서
//  - 플레이어 발이 보스 발(FootCollider 가운데)보다 위에 있으면 보스 뒤로, 아래면 보스 앞으로 그림
//  - 보스 몸은 여러 스프라이트(정렬 순서 여러 개)로 되어 있어서 플레이어 SortingGroup 순서를
//    보스 최솟값보다 작게 / 최댓값보다 크게 바꿔 줌. 플레이어 붓끝 이펙트도 함께 옮김
//  보스 오브젝트에 붙임
[DisallowMultipleComponent]
public class BossDepthSort : MonoBehaviour
{
    [Tooltip("보스 발밑 콜라이더 (이동을 막는 아래쪽 판정). 비우면 자식에서 'FootCollider'를 찾음")]
    [SerializeField] private Collider2D footCollider;

    private int bossMin = 0, bossMax = 0;
    private PlayerHealth player;
    private Collider2D playerCollider;
    private SortingGroup playerGroup;
    private PlayerBrushTipFx brush;
    private int defaultPlayerOrder, defaultBrushOrder;
    private int lastOrder = int.MinValue;

    void Start()
    {
        if (footCollider == null)
        {
            var t = transform.Find("FootCollider");
            if (t != null) footCollider = t.GetComponent<Collider2D>();
        }
        // 시작 시점의 보스 몸 스프라이트 정렬 범위
        var rs = GetComponentsInChildren<SpriteRenderer>(true);
        if (rs.Length > 0)
        {
            bossMin = int.MaxValue; bossMax = int.MinValue;
            foreach (var r in rs)
            {
                if (r.sortingOrder >= 100) continue; // 방어막 등 이펙트는 제외
                bossMin = Mathf.Min(bossMin, r.sortingOrder);
                bossMax = Mathf.Max(bossMax, r.sortingOrder);
            }
            if (bossMin > bossMax) { bossMin = 0; bossMax = 0; }
        }
    }

    void LateUpdate()
    {
        if (footCollider == null) return;
        if (player == null && !FindPlayer()) return;
        if (playerGroup == null || playerCollider == null) return;

        float playerFeet = playerCollider.bounds.min.y;
        bool behind = playerFeet > footCollider.bounds.center.y;
        int order = behind ? bossMin - 2 : bossMax + 1;
        if (order == lastOrder) return;
        lastOrder = order;
        playerGroup.sortingOrder = order;
        if (brush != null) brush.SortingOrder = order + 1;
    }

    private bool FindPlayer()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        if (player == null) return false;
        playerCollider = player.GetComponent<Collider2D>();
        playerGroup = player.GetComponentInChildren<SortingGroup>(true);
        brush = FindAnyObjectByType<PlayerBrushTipFx>();
        if (playerGroup != null) defaultPlayerOrder = playerGroup.sortingOrder;
        if (brush != null) defaultBrushOrder = brush.SortingOrder;
        lastOrder = int.MinValue;
        return true;
    }

    // 보스가 사라지면 원래 순서로 되돌림
    void OnDestroy()
    {
        if (playerGroup != null) playerGroup.sortingOrder = defaultPlayerOrder;
        if (brush != null) brush.SortingOrder = defaultBrushOrder;
    }
}
