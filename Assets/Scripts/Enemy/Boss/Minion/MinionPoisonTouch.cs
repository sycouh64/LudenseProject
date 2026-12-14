using UnityEngine;

// GreenEnemy 기믹: 닿으면 독
//  - 접촉 피해가 들어가는 순간 플레이어에게 독을 건다 (PlayerPoison)
//  - 독은 중첩되지 않는다: 이미 중독 상태면 피해량은 그대로, 지속시간만 다시 채움
//  - 독을 품고 있다는 표시로 몸 주변에 초록 독 기운이 은은하게 피어오름
[RequireComponent(typeof(BossMinion))]
public class MinionPoisonTouch : MonoBehaviour
{
    [Header("독")]
    [Tooltip("독 지속시간(초). 다시 닿으면 이 시간으로 다시 채워짐 (중첩 없음)")]
    [SerializeField] private float duration = 4f;
    [Tooltip("틱당 독 피해")]
    [SerializeField] private float tickDamage = 3f;
    [Tooltip("독 피해 간격(초)")]
    [SerializeField] private float tickInterval = 0.5f;

    [Header("독 기운 이펙트 (적 본체)")]
    [SerializeField] private float mistInterval = 0.22f;
    [SerializeField] private int fxOrder = 140;

    private BossMinion minion;
    private float mistTimer;

    void Awake()
    {
        minion = GetComponent<BossMinion>();
    }

    void OnEnable() { if (minion != null) minion.ContactHit += OnContactHit; }
    void OnDisable() { if (minion != null) minion.ContactHit -= OnContactHit; }

    private void OnContactHit(PlayerHealth health)
    {
        if (health == null || health.IsDead) return;
        PlayerPoison.Apply(health.gameObject, duration, tickDamage, tickInterval);
    }

    void Update()
    {
        if (minion == null || !minion.IsActive) return;
        mistTimer -= Time.deltaTime;
        if (mistTimer > 0f) return;
        mistTimer = mistInterval * Random.Range(0.7f, 1.3f);

        Vector3 p = minion.BodyCenter + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.4f, 0.2f), 0f);
        var c = PlayerPoison.PoisonColor;
        BossFx.Burst(p, Vector2.up, 1, new Color(c.r * 0.7f, c.g * 0.85f, c.b * 0.5f, 0.45f), 0.18f, 0.5f, 0.6f, 40f, 0.9f, fxOrder);
    }
}
