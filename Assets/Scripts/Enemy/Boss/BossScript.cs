using UnityEngine;
using UnityEngine.Events;

// 보스(PaintBot)의 체력/피격 처리
//
// 플레이어 공격(일반 투사체, 스킬, 디버프)은 EnemyScript를 찾아 TakeDamage를 호출하므로
// EnemyScript를 상속해 같은 경로로 데미지를 받는다.
//  - 게임 시작 후 Sitting 상태로 대기, 플레이어 공격이 처음 들어오면 기상(Sitting_Idle 재생)
//  - 깨어난 뒤 피격 시 피격 경직(Hit) 애니메이션 (공격/그로기 중에는 슈퍼아머로 무시됨)
//  - 이동은 EnemyScript의 무작위 좌우 이동 대신 BossWander가 담당
[RequireComponent(typeof(BossAnimManager))]
public class BossScript : EnemyScript
{
    [Header("보스")]
    [Tooltip("앉아있을 때도 첫 공격의 데미지를 받을지")]
    [SerializeField] private bool takeDamageWhileSitting = true;

    [Header("방어막")]
    [Tooltip("방어막 최대치 (흡입 기믹으로 차오름)")]
    [SerializeField] private float maxShield = 300f;

    public UnityEvent onFirstHit = new UnityEvent(); // 첫 피격으로 전투 시작
    public UnityEvent onDeath = new UnityEvent();

    public bool IsDead { get; private set; }

    // 방어막: 피해를 체력보다 먼저 받아냄
    public float Shield { get; private set; }
    public float MaxShield => maxShield;

    private BossAnimManager bossAnim;

    private BossAnimManager BossAnim
    {
        get
        {
            if (bossAnim == null) bossAnim = GetComponent<BossAnimManager>();
            return bossAnim;
        }
    }

    // EnemyScript의 무작위 좌우 이동/좌우반전/벽 체크를 사용하지 않음
    protected override void Start() { }
    protected override void Update() { }
    protected override void FixedUpdate() { }

    public override void TakeDamage(float damage)
    {
        if (IsDead) return;

        bool wasSitting = BossAnim.IsSitting;
        if (wasSitting)
        {
            // 플레이어 첫 공격 -> 기상
            if (BossAnim.PlaySittingIdle()) onFirstHit.Invoke();
            if (!takeDamageWhileSitting) return;
        }

        // 빙결 상태에서 맞으면 빙결이 깨지며 추가 데미지 (EnemyScript와 동일)
        var frozen = GetComponent<FrozenDebuff>();
        if (frozen != null)
        {
            frozen.FrozenBreak();
            Destroy(frozen);
        }

        // 방어막이 먼저 받아냄. 다 막으면 체력 감소/피격 경직 없음
        if (Shield > 0f && damage > 0f)
        {
            float blocked = Mathf.Min(Shield, damage);
            Shield -= blocked;
            damage -= blocked;
            var fx = GetComponent<BossShieldFx>();
            if (fx != null)
            {
                if (Shield <= 0f) fx.Break();
                else fx.Hit();
            }
            if (damage <= 0f) return;
        }

        currentHP -= damage;
        if (currentHP <= 0f)
        {
            currentHP = 0f;
            Die();
            return;
        }

        // EnemyScript는 Animator의 "damaged" 파라미터를 쓰지만 보스 컨트롤러에는 없으므로 Hit으로 대체
        if (!wasSitting) BossAnim.PlayHit();
    }

    // 체력 회복 (최대 체력까지). 실제로 회복한 양을 돌려줌
    public float Heal(float amount)
    {
        if (IsDead || amount <= 0f) return 0f;
        float before = currentHP;
        currentHP = Mathf.Min(MaxHP, currentHP + amount);
        return currentHP - before;
    }

    // 방어막 충전 (최대치까지). 실제로 늘어난 양을 돌려줌
    public float AddShield(float amount)
    {
        if (IsDead || amount <= 0f) return 0f;
        float before = Shield;
        Shield = Mathf.Min(maxShield, Shield + amount);
        float added = Shield - before;
        if (added > 0f)
        {
            var fx = GetComponent<BossShieldFx>();
            if (fx == null) fx = gameObject.AddComponent<BossShieldFx>();
            fx.Charge();
        }
        return added;
    }

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        onDeath.Invoke();
        Destroy(gameObject);
    }

    // ───────────── 몸통 접촉 데미지 ─────────────
    //  - 깨어난 뒤에만
    //  - 몸 콜라이더 중 아래쪽(발밑~contactHitboxHeight 비율)에 닿았을 때만 피해
    //    (위쪽 몸통·튜브에 닿는 건 막히기만 하고 피해 없음. 콜라이더 자체는 그대로라 투사체 판정은 몸 전체)
    //  - 한 번 닿을 때 한 번만 피해. 위쪽에 닿은 채로 아래쪽으로 미끄러져 내려와도 그때 피해가 들어감
    [Header("접촉 피격 판정")]
    [Tooltip("몸 콜라이더 높이 중 아래쪽 몇 비율까지 닿으면 피해를 주는지 (0~1)")]
    [Range(0.05f, 1f)]
    [SerializeField] private float contactHitboxHeight = 0.35f;

    private Collider2D bodyCollider;
    private readonly System.Collections.Generic.HashSet<Collider2D> hitThisContact = new System.Collections.Generic.HashSet<Collider2D>();

    // 접촉 피해가 들어가는 영역 (월드 좌표)
    public Rect ContactHitbox
    {
        get
        {
            if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
            Bounds b = bodyCollider != null ? bodyCollider.bounds : new Bounds(transform.position, Vector3.one);
            return new Rect(b.min.x, b.min.y, b.size.x, b.size.y * contactHitboxHeight);
        }
    }

    protected override void OnCollisionEnter2D(Collision2D collision) => TryContactDamage(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => TryContactDamage(collision.collider);
    private void OnCollisionExit2D(Collision2D collision) => hitThisContact.Remove(collision.collider);
    protected override void OnTriggerEnter2D(Collider2D other) => TryContactDamage(other);
    private void OnTriggerStay2D(Collider2D other) => TryContactDamage(other);
    private void OnTriggerExit2D(Collider2D other) => hitThisContact.Remove(other);

    private void TryContactDamage(Collider2D other)
    {
        if (!BossAnim.IsAwake || other == null || !other.CompareTag("Player")) return;
        if (hitThisContact.Contains(other)) return;

        // 플레이어 몸이 아래쪽 판정 영역과 겹치는지 (맞닿기만 해도 되도록 약간 여유)
        Rect box = ContactHitbox;
        const float slack = 0.1f;
        Bounds p = other.bounds;
        if (p.min.y > box.yMax + slack || p.max.y < box.yMin - slack) return;
        if (p.min.x > box.xMax + slack || p.max.x < box.xMin - slack) return;

        var health = other.GetComponent<PlayerHealth>();
        if (health == null) return;
        hitThisContact.Add(other);
        health.TakeDamage(attackDamage);
    }

    // 씬 뷰에서 접촉 피해 영역을 빨간 상자로 표시
    private void OnDrawGizmosSelected()
    {
        Rect r = ContactHitbox;
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(r.center, r.size);
    }
}
