using UnityEngine;

// 지정한 태그(기본 Player)가 트리거 콜라이더에 들어오면 BossAnimManager에 이벤트를 보냄
// 예: 보스방 입구에 두고 BattleStart → 플레이어 입장 시 보스가 일어남
[RequireComponent(typeof(Collider2D))]
public class BossAnimEventTrigger : MonoBehaviour
{
    [SerializeField] private BossAnimEvent bossEvent = BossAnimEvent.BattleStart;
    [SerializeField] private string targetTag = "Player";
    [Tooltip("한 번 발동 후 비활성화")]
    [SerializeField] private bool once = true;

    private bool fired;

    void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (fired && once) return;
        if (!other.CompareTag(targetTag)) return;

        if (BossAnimManager.Raise(bossEvent) && once)
        {
            fired = true;
        }
    }
}
