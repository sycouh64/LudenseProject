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
    // 방어막이 공격을 받아 모두 깨졌을 때
    public event System.Action OnShieldBroken;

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
            if (Shield <= 0f) OnShieldBroken?.Invoke();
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
    //  보스 콜라이더는 둘로 나뉨
    //   - 루트 BoxCollider2D (트리거, 몸 전체): 플레이어 공격·스킬이 맞는 판정
    //   - 자식 FootCollider (트리거 아님, 몸 아래쪽): 플레이어 이동을 막고, 닿으면 접촉 피해
    //  그래서 플레이어는 위쪽 몸통 뒤로 지나갈 수 있고, 발밑에 부딪힐 때만 피해를 받음
    //  - 깨어난 뒤에만, 한 번 닿을 때 한 번 피해
    private readonly System.Collections.Generic.HashSet<Collider2D> hitThisContact = new System.Collections.Generic.HashSet<Collider2D>();

    protected override void OnCollisionEnter2D(Collision2D collision) => TryContactDamage(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => TryContactDamage(collision.collider);
    private void OnCollisionExit2D(Collision2D collision) => hitThisContact.Remove(collision.collider);
    // 몸 전체 트리거에 들어오는 것만으로는 피해 없음 (뒤로 지나가기 허용)
    protected override void OnTriggerEnter2D(Collider2D other) { }

    private void TryContactDamage(Collider2D other)
    {
        if (!BossAnim.IsAwake || other == null || !other.CompareTag("Player")) return;
        if (hitThisContact.Contains(other)) return;
        var health = other.GetComponent<PlayerHealth>();
        if (health == null) return;
        hitThisContact.Add(other);
        health.TakeDamage(attackDamage);
    }
}
