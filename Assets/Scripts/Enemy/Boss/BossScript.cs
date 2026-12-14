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

    public UnityEvent onFirstHit = new UnityEvent(); // 첫 피격으로 전투 시작
    public UnityEvent onDeath = new UnityEvent();

    public bool IsDead { get; private set; }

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

    protected override void Die()
    {
        if (IsDead) return;
        IsDead = true;
        onDeath.Invoke();
        Destroy(gameObject);
    }

    // 몸통 접촉 데미지는 깨어난 뒤에만
    protected override void OnCollisionEnter2D(Collision2D collision)
    {
        if (!BossAnim.IsAwake) return;
        base.OnCollisionEnter2D(collision);
    }

    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        if (!BossAnim.IsAwake) return;
        base.OnTriggerEnter2D(collision);
    }
}
