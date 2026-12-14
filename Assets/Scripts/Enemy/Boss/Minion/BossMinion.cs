using UnityEngine;
using UnityEngine.Rendering;

// 보스가 그로기(Lay) 중 소환하는 적 (RedEnemy / GreenEnemy / BlueEnemy)
//
//  - Dormant  : 보스 몸통 한가운데에 모여 숨어 있음 (보스보다 뒤에 그려지고, 몸통에 다 가려지도록 축소)
//               BossMinionSummon이 매 프레임 몸통 위치로 붙여 둔다. 충돌 판정/체력 바 없음
//  - Spreading: 보스가 일어난 뒤 각자 방향으로 퍼져 나오며 원래 크기로 커짐, 체력 바 표시
//  - Active   : Walk 애니메이션으로 플레이어 추적
//  - 씬에 직접 배치하면 바로 Active로 시작
//
// 처치되면 자기 색(energyElement)의 에너지가 구체로 흩어졌다가 플레이어에게 날아가 energyReward만큼 채워 준다.
//  (energyElement가 None이면 이름의 Red/Green/Blue로 자동 판단)
//
// 보스와는 충돌하지 않고(IgnoreCollision), 항상 보스보다 뒤에 그려진다.
// 플레이어 공격은 EnemyScript를 찾아 TakeDamage를 호출하므로 EnemyScript를 상속한다.
// (EnemyScript의 좌우 랜덤 이동/점프 로직은 쓰지 않음: 탑뷰 추적으로 대체)
public class BossMinion : EnemyScript
{
    public enum MinionState { Active, Dormant, Spreading }

    [Header("구성 (빌더가 설정)")]
    [SerializeField] private Transform visual;
    [SerializeField] private Animator visualAnimator;
    [SerializeField] private SortingGroup sortingGroup;
    [SerializeField] private BossMinionHPBar hpBar;
    [SerializeField] private string walkStateName;
    [SerializeField] private string idleStateName;

    [Header("추적")]
    [Tooltip("콜라이더끼리 이 간격 이내로 붙으면 멈춤 (플레이어를 밀지 않도록)")]
    [SerializeField] private float stopGap = 0.05f;
    [Tooltip("원본 그림이 오른쪽을 보고 있으면 체크 (이동 방향에 맞춰 좌우반전)")]
    [SerializeField] private bool artFacesRight = false;
    [SerializeField] private bool flipToMoveDirection = true;

    [Header("처치 보상")]
    [Tooltip("처치 시 채워 줄 에너지 색. None이면 오브젝트 이름(Red/Green/Blue)으로 자동 판단")]
    [SerializeField] private SkillElement energyElement = SkillElement.None;
    [Tooltip("처치 시 채워 줄 에너지 양")]
    [SerializeField] private float energyReward = 50f;
    [Tooltip("에너지를 나눠 담아 날려 보낼 구체 개수")]
    [SerializeField] private int energyOrbCount = 10;

    [Header("접촉 피해")]
    [SerializeField] private float contactDamageInterval = 1f;

    public MinionState State { get; private set; } = MinionState.Active;
    public bool IsActive => State == MinionState.Active;
    public bool IsDormant => State == MinionState.Dormant;

    // 기믹(자폭 등)이 이동을 멈춰 둘 때 true
    public bool MovementLocked { get; set; }

    // 접촉 피해가 들어갔을 때 (기믹 컴포넌트가 추가 효과를 붙일 때 사용, 예: 초록 독)
    public event System.Action<PlayerHealth> ContactHit;
    public Transform Visual => visual;
    public Transform Player => player;
    public Collider2D PlayerCollider => playerCollider;
    // 몸통 중심 (월드)
    public Vector3 BodyCenter => body != null ? (Vector3)body.bounds.center : transform.position;

    // 그림 중심(루트 기준, 크기 1일 때)과 크기
    public Vector2 VisualLocalCenter { get; private set; }
    public Vector2 VisualSize { get; private set; } = Vector2.one;

    private Collider2D[] colliders;
    private Collider2D body;
    private Collider2D[] ignored = new Collider2D[0];
    private Transform player;
    private Collider2D playerCollider;
    private float nextContactTime;
    private Vector3 visualBaseScale = Vector3.one;
    private bool cached;
    private bool dormantRequested;

    private float curScale = 1f;
    private float facingSign = 1f;

    // 퍼지기
    private Vector2 spreadFrom, spreadTo;
    private float spreadScaleFrom, spreadTime, spreadElapsed;

    private void CacheRefs()
    {
        if (cached) return;
        cached = true;
        colliders = GetComponentsInChildren<Collider2D>(true);
        foreach (var c in colliders)
            if (!c.isTrigger) { body = c; break; }

        if (visual != null)
        {
            visualBaseScale = visual.localScale;
            facingSign = Mathf.Sign(visualBaseScale.x);
            bool found = false;
            Bounds b = default;
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
            if (found)
            {
                VisualLocalCenter = (Vector2)(b.center - transform.position);
                VisualSize = b.size;
            }
        }
    }

    // ───────────── 상태 전환 (BossMinionSummon에서 호출) ─────────────

    // 소환 직후: 숨은 상태로 대기
    public void EnterDormant(int behindSortingOrder, Collider2D[] ignoreWith)
    {
        CacheRefs();
        dormantRequested = true;
        State = MinionState.Dormant;
        ignored = ignoreWith ?? new Collider2D[0];

        SetCollidersEnabled(false);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (sortingGroup != null) sortingGroup.sortingOrder = behindSortingOrder;
        if (hpBar != null) hpBar.Hide();
        PlayState(idleStateName);
    }

    // 숨어 있는 동안: 그림 중심이 center에 오도록, scale 배율로 배치
    public void HoldAt(Vector2 center, float scale)
    {
        if (State != MinionState.Dormant) return;
        SetScale(scale);
        Vector2 pos = center - VisualLocalCenter * scale;
        transform.position = pos;
        if (rb != null) rb.position = pos;
    }

    // 보스가 일어난 뒤: offset 방향으로 퍼져 나와 원래 크기가 된 다음 추적 시작
    public void Spread(Vector2 offset, float duration)
    {
        CacheRefs();
        State = MinionState.Spreading;
        spreadFrom = rb != null ? rb.position : (Vector2)transform.position;
        spreadTo = spreadFrom + offset;
        spreadScaleFrom = curScale;
        spreadTime = Mathf.Max(0.01f, duration);
        spreadElapsed = 0f;

        if (Mathf.Abs(offset.x) > 0.05f) Face(offset.x);
        if (hpBar != null) hpBar.Show();
        PlayState(walkStateName);
    }

    // 바로 추적 시작 (퍼지기 없이)
    public void Activate()
    {
        CacheRefs();
        State = MinionState.Active;
        SetScale(1f);
        SetCollidersEnabled(true);
        if (hpBar != null) hpBar.Show();
        PlayState(walkStateName);
    }

    // ───────────── 루프 ─────────────

    // 처치: 그 자리에서 색 에너지 구체가 튀어나와 플레이어에게 날아감
    private bool noReward;

    // 처치 보상 없이 사라짐 (자폭 등)
    public void DieWithoutReward()
    {
        noReward = true;
        Die();
    }

    // 걷기/대기 애니메이션 전환 (기믹용)
    public void PlayIdle() => PlayState(idleStateName);
    public void PlayWalk() => PlayState(walkStateName);

    protected override void Die()
    {
        if (isDead) return;
        if (!noReward && (State == MinionState.Active || State == MinionState.Spreading))
        {
            Vector3 from = body != null ? (Vector3)body.bounds.center : transform.position;
            MinionEnergyOrb.SpawnReward(from, ResolveElement(), energyReward, energyOrbCount);
        }
        base.Die();
    }

    private SkillElement ResolveElement()
    {
        if (energyElement == SkillElement.Red || energyElement == SkillElement.Green || energyElement == SkillElement.Blue)
            return energyElement;
        string n = name.ToLowerInvariant();
        if (n.Contains("red")) return SkillElement.Red;
        if (n.Contains("green")) return SkillElement.Green;
        if (n.Contains("blue")) return SkillElement.Blue;
        return SkillElement.None;
    }

    protected override void Start()
    {
        CacheRefs();
        // 씬에 직접 배치된 경우 바로 활성화
        if (!dormantRequested && State == MinionState.Active) Activate();
    }

    protected override void Update()
    {
        if (player == null)
        {
            var go = GameObject.FindWithTag("Player");
            if (go != null)
            {
                player = go.transform;
                playerCollider = go.GetComponent<Collider2D>();
            }
        }
    }

    protected override void FixedUpdate()
    {
        if (rb == null) return;

        switch (State)
        {
            case MinionState.Dormant:
                rb.linearVelocity = Vector2.zero;
                return;

            case MinionState.Spreading:
                spreadElapsed += Time.fixedDeltaTime;
                float k = Mathf.Clamp01(spreadElapsed / spreadTime);
                float e = 1f - (1f - k) * (1f - k) * (1f - k); // ease-out
                rb.linearVelocity = Vector2.zero;
                rb.MovePosition(Vector2.LerpUnclamped(spreadFrom, spreadTo, e));
                SetScale(Mathf.Lerp(spreadScaleFrom, 1f, e) * (1f + 0.12f * Mathf.Sin(k * Mathf.PI)));
                if (k >= 1f) Activate();
                return;
        }

        if (player == null || MovementLocked || IsRooted)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // 플레이어에 닿았으면 멈추고 접촉 피해 (밀어내지 않음)
        if (body != null && playerCollider != null)
        {
            var d = body.Distance(playerCollider);
            if (d.isValid && d.distance <= stopGap)
            {
                rb.linearVelocity = Vector2.zero;
                TryContactDamage(playerCollider);
                return;
            }
        }

        // 피벗(발밑 등)끼리가 아니라 몸(콜라이더)끼리 맞닿도록 몸 중심을 향해 이동
        // (피벗 기준이면 피벗이 겹쳐도 콜라이더가 떨어져 있어 접촉 피해가 안 들어갔음)
        Vector2 toPlayer = (body != null && playerCollider != null)
            ? (Vector2)(playerCollider.bounds.center - body.bounds.center)
            : (Vector2)player.position - rb.position;
        float dist = toPlayer.magnitude;
        if (dist < 0.01f)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 dir = toPlayer / dist;
        rb.linearVelocity = dir * currentSpeed;
        if (Mathf.Abs(dir.x) > 0.05f) Face(dir.x);
    }

    // ───────────── 보조 ─────────────

    private void SetCollidersEnabled(bool on)
    {
        foreach (var c in colliders)
        {
            if (c == null) continue;
            c.enabled = on;
            // 콜라이더를 다시 켜면 무시 설정이 풀리므로 매번 다시 적용
            if (on)
                foreach (var other in ignored)
                    if (other != null) Physics2D.IgnoreCollision(c, other, true);
        }
    }

    private void Face(float dirX)
    {
        if (!flipToMoveDirection || visual == null) return;
        float facing = artFacesRight ? 1f : -1f;
        facingSign = Mathf.Sign(dirX) * facing;
        ApplyVisualScale();
    }

    private void SetScale(float s)
    {
        curScale = s;
        ApplyVisualScale();
    }

    private void ApplyVisualScale()
    {
        if (visual == null) return;
        visual.localScale = new Vector3(Mathf.Abs(visualBaseScale.x) * facingSign * curScale, visualBaseScale.y * curScale, visualBaseScale.z);
    }

    private void PlayState(string state)
    {
        if (visualAnimator == null || string.IsNullOrEmpty(state)) return;
        visualAnimator.Play(state, 0, Random.value); // 여러 마리가 같은 박자로 걷지 않게
    }

    // ───────────── 접촉 피해 (쿨타임) ─────────────

    protected override void OnCollisionEnter2D(Collision2D collision) => TryContactDamage(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => TryContactDamage(collision.collider);
    protected override void OnTriggerEnter2D(Collider2D other) => TryContactDamage(other);
    private void OnTriggerStay2D(Collider2D other) => TryContactDamage(other);

    private void TryContactDamage(Collider2D other)
    {
        if (!IsActive || Time.time < nextContactTime || other == null) return;
        if (!other.CompareTag("Player")) return;
        var health = other.GetComponentInParent<PlayerHealth>();
        if (health == null) return;
        health.TakeDamage(attackDamage);
        nextContactTime = Time.time + contactDamageInterval;
        ContactHit?.Invoke(health);
    }
}
