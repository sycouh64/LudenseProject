using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 보스가 그로기(Lay) 중 소환하는 적 (RedEnemy / GreenEnemy / BlueEnemy)
//
//  - 소환 직후: 휴면 상태. 보스 몸 뒤(정렬 순서 아래)에 숨어 있고, 피격 판정/체력 바 없음
//  - Activate(): 앞으로 나와 체력 바 표시, Walk 애니메이션을 재생하며 플레이어를 추적
//  - 씬에 직접 배치하면 바로 활성 상태로 시작
//
// 플레이어 공격은 EnemyScript를 찾아 TakeDamage를 호출하므로 EnemyScript를 상속한다.
// (EnemyScript의 좌우 랜덤 이동/점프 로직은 쓰지 않음: 탑뷰 추적으로 대체)
public class BossMinion : EnemyScript
{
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

    [Header("접촉 피해")]
    [SerializeField] private float contactDamageInterval = 1f;

    [Header("정렬")]
    [SerializeField] private int activeSortingOrder = 9;

    [Header("등장 연출")]
    [SerializeField] private float emergeTime = 0.35f;

    public bool IsActive { get; private set; }
    public bool IsDormant { get; private set; }

    private Collider2D[] colliders;
    private Collider2D body;
    private Transform player;
    private Collider2D playerCollider;
    private float nextContactTime;
    private Vector3 visualBaseScale = Vector3.one;
    private bool dormantRequested;

    private void CacheRefs()
    {
        if (colliders == null) colliders = GetComponentsInChildren<Collider2D>(true);
        if (body == null)
            foreach (var c in colliders)
                if (!c.isTrigger) { body = c; break; }
        if (visual != null && visualBaseScale == Vector3.one) visualBaseScale = visual.localScale;
    }

    // 소환 직후 호출: 숨은 상태로 대기
    public void EnterDormant(int hiddenSortingOrder)
    {
        CacheRefs();
        dormantRequested = true;
        IsDormant = true;
        IsActive = false;

        foreach (var c in colliders) c.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (sortingGroup != null) sortingGroup.sortingOrder = hiddenSortingOrder;
        if (hpBar != null) hpBar.Hide();
        PlayState(idleStateName);
        StartCoroutine(ScaleIn());
    }

    // 앞으로 나와 플레이어 추적 시작
    public void Activate()
    {
        CacheRefs();
        IsDormant = false;
        IsActive = true;

        foreach (var c in colliders) c.enabled = true;
        if (sortingGroup != null) sortingGroup.sortingOrder = activeSortingOrder;
        if (hpBar != null) hpBar.Show();
        PlayState(walkStateName);
        StartCoroutine(Pop());
    }

    public void IgnoreCollisionWith(Collider2D[] others)
    {
        CacheRefs();
        foreach (var mine in colliders)
            foreach (var other in others)
                if (mine != null && other != null) Physics2D.IgnoreCollision(mine, other, true);
    }

    protected override void Start()
    {
        CacheRefs();
        // 씬에 직접 배치된 경우 바로 활성화
        if (!dormantRequested && !IsActive) Activate();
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
        if (!IsActive || player == null)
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

        Vector2 toPlayer = (Vector2)player.position - rb.position;
        float dist = toPlayer.magnitude;
        if (dist < 0.01f)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 dir = toPlayer / dist;
        rb.linearVelocity = dir * currentSpeed;

        if (flipToMoveDirection && visual != null && Mathf.Abs(dir.x) > 0.05f)
        {
            float facing = artFacesRight ? 1f : -1f;
            float sign = Mathf.Sign(dir.x) * facing;
            visual.localScale = new Vector3(Mathf.Abs(visualBaseScale.x) * sign, visualBaseScale.y, visualBaseScale.z);
        }
    }

    private void PlayState(string state)
    {
        if (visualAnimator == null || string.IsNullOrEmpty(state)) return;
        visualAnimator.Play(state, 0, Random.value); // 여러 마리가 같은 박자로 걷지 않게
    }

    // 몸 뒤에서 생겨나는 동안 작게 시작해 커짐
    private IEnumerator ScaleIn()
    {
        if (visual == null) yield break;
        float t = 0f;
        while (t < emergeTime && IsDormant)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / emergeTime);
            float s = Mathf.Lerp(0.5f, 1f, 1f - (1f - k) * (1f - k));
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x) * Mathf.Abs(visualBaseScale.x) * s, visualBaseScale.y * s, visualBaseScale.z);
            yield return null;
        }
    }

    // 활성화 순간 살짝 튀어나오는 연출
    private IEnumerator Pop()
    {
        if (visual == null) yield break;
        float t = 0f;
        const float dur = 0.25f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float s = 1f + 0.18f * Mathf.Sin(k * Mathf.PI);
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x) * Mathf.Abs(visualBaseScale.x) * s, visualBaseScale.y * s, visualBaseScale.z);
            yield return null;
        }
        visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x) * Mathf.Abs(visualBaseScale.x), visualBaseScale.y, visualBaseScale.z);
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
    }
}
