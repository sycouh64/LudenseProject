using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// 보스 흡입 기믹: 플레이어의 색 에너지(R/G/B) 추출
//
// Execute() 호출 (또는 BossAnimManager.PlaySwallow / BossAnimEvent.Swallow)
//  -> Swallow_Pre -> Swallow_jjuap을 suckDuration 동안 반복
//  -> 반복하는 동안 플레이어가 drainRadius 안에 있으면 색 에너지를 초당 drainPerSecond씩 빼앗음
//  -> 빼앗긴 에너지는 플레이어 몸에서 반투명한 작은 구체로 빠져나와 보스 스포이드 끝으로 빨려 들어가 사라짐
//  -> 구체가 스포이드에 들어갈 때마다 빼앗은 에너지 x shieldPerEnergy 만큼 보스 방어막 충전 (체력 회복 아님)
//  -> 흡입이 끝날 때 에너지를 조금이라도 빼앗았으면 방어막을 shieldGain(300)까지 채움
//  -> 방어막이 깨지면: 보스에게서 파동이 퍼져 플레이어를 밀어내고,
//     이어서 색 에너지 구체가 보스에게서 빠져나와 플레이어에게 돌아가 모든 색 에너지를 returnEnergy(50)씩 돌려줌
//
// 사용 조건: 보스 체력이 phaseHPRatio(기본 1/3, HP UI 하단 3색 줄의 빨간 구간) 이하일 때, 전투 중 단 한 번
//  - BossAnimManager.PlaySwallow / BossAnimEvent.Swallow 도 이 컴포넌트를 거치므로 조건을 벗어나면 거부됨
//
// 자동 발동: 3페이즈에서 플레이어가 triggerDistance 안에 있고 에너지가 남아 있으면 흡입
[RequireComponent(typeof(BossAnimationController))]
public class BossSwallowDrain : MonoBehaviour
{
    [Header("사용 조건")]
    [Tooltip("보스 체력 비율이 이 값 이하(3페이즈)일 때만 사용 가능. 전투 중 한 번만 사용")]
    [Range(0f, 1f)]
    [SerializeField] private float phaseHPRatio = 1f / 3f;

    [Header("자동 발동")]
    [SerializeField] private bool autoTrigger = true;
    [Tooltip("플레이어가 이 거리 안에 있으면 흡입")]
    [SerializeField] private float triggerDistance = 8f;

    [Header("방어막")]
    [Tooltip("빼앗은 에너지 1당 차오르는 보스 방어막")]
    [SerializeField] private float shieldPerEnergy = 3.4f;
    [Tooltip("흡입이 끝나면 방어막이 이만큼 차 있도록 채움 (에너지를 조금이라도 빼앗은 경우)")]
    [SerializeField] private float shieldGain = 300f;

    [Header("방어막 파괴")]
    [Tooltip("파동이 퍼지는 최대 반지름. 이 안의 플레이어는 밀려남")]
    [SerializeField] private float waveRadius = 16f;
    [Tooltip("파동이 퍼지는 속도 (초당 월드 단위)")]
    [SerializeField] private float waveSpeed = 30f;
    [SerializeField] private float knockbackSpeed = 26f;
    [SerializeField] private float knockbackDuration = 0.5f;
    [Tooltip("밀려난 뒤 에너지가 돌아오기 시작하기까지")]
    [SerializeField] private float returnDelay = 0.4f;
    [Tooltip("색마다 돌려주는 에너지")]
    [SerializeField] private float returnEnergy = 50f;
    [Tooltip("색마다 돌아오는 구체 수")]
    [SerializeField] private int returnOrbsPerColor = 7;

    [Header("흡입")]
    [Tooltip("Swallow_jjuap 반복 시간")]
    [SerializeField] private float suckDuration = 3f;
    [Tooltip("플레이어가 이 거리 안에 있어야 에너지가 추출됨")]
    [SerializeField] private float drainRadius = 12f;
    [Tooltip("색마다 초당 추출량")]
    [SerializeField] private float drainPerSecond = 10f;
    [Tooltip("추출 판정 간격")]
    [SerializeField] private float tickInterval = 0.07f;

    [Header("스포이드")]
    [Tooltip("스포이드를 쥔 본 (보스 기준 경로)")]
    [SerializeField] private string tipBonePath = "right_leg/right_hand";
    [Tooltip("본 로컬 좌표 기준 스포이드 끝 위치")]
    [SerializeField] private Vector2 tipLocalOffset = new Vector2(1.71f, -2.74f);

    [Header("에너지 구체")]
    [Tooltip("판정마다 색 하나당 구체가 나올 확률")]
    [Range(0f, 1f)]
    [SerializeField] private float orbChance = 0.7f;
    [SerializeField] private Vector2 orbSize = new Vector2(0.3f, 0.55f);
    [Range(0f, 1f)]
    [SerializeField] private float orbAlpha = 0.55f;
    [Tooltip("플레이어 몸에서 구체가 나오는 범위")]
    [SerializeField] private float orbSpawnJitter = 0.55f;
    [Tooltip("처음 튀어나오는 속도")]
    [SerializeField] private float orbStartSpeed = 3.5f;
    [SerializeField] private float orbMaxSpeed = 18f;
    [SerializeField] private float orbAcceleration = 24f;
    [Tooltip("목표(스포이드 끝)로 방향을 트는 정도")]
    [SerializeField] private float orbSteer = 5f;
    [SerializeField] private Color redColor = new Color(1f, 0.25f, 0.22f);
    [SerializeField] private Color greenColor = new Color(0.3f, 1f, 0.35f);
    [SerializeField] private Color blueColor = new Color(0.3f, 0.55f, 1f);

    [Header("디버그")]
    [SerializeField] private bool drawTipGizmo = true;

    [Header("이벤트")]
    public UnityEvent onSuckStart;          // 흡입 반복 시작
    public UnityEvent<float> onDrain;       // 이번 판정에 빼앗은 총 에너지
    public UnityEvent<float> onShield;      // 보스 방어막 충전량
    public UnityEvent onSuckEnd;            // 흡입 끝 (Idle 복귀 또는 끊김)

    public bool IsSucking { get; private set; }
    public float TotalDrained { get; private set; } // 이번 흡입에서 빼앗은 총량
    public float TotalShielded { get; private set; } // 이번 흡입으로 충전한 방어막 총량
    public bool Used { get; private set; }          // 이미 사용함 (다시 사용 불가)
    public bool InPhase => boss != null && boss.MaxHP > 0f && !boss.IsDead && boss.CurrentHP / boss.MaxHP <= phaseHPRatio;

    private BossAnimationController anim;
    private Transform tipBone;
    private PlayerHealth player;
    private Collider2D playerCollider;
    private SkillEnergyManager energy;
    private BossScript boss;
    private bool activeRun; // Execute()로 시작한 흡입만 추출/회복 처리
    private float nextTick;
    private int orbSortingOrder = 200;
    private bool attacking;

    void Awake()
    {
        anim = GetComponent<BossAnimationController>();
        boss = GetComponent<BossScript>();
        tipBone = transform.Find(tipBonePath);
        if (tipBone == null)
            Debug.LogWarning($"[BossSwallowDrain] 스포이드 본을 찾지 못함: {tipBonePath}. 보스 위치로 흡입");

        // 구체는 보스 위에 그려서 스포이드로 들어가는 모습이 보이게
        int max = int.MinValue;
        foreach (var r in GetComponentsInChildren<SpriteRenderer>(true)) max = Mathf.Max(max, r.sortingOrder);
        if (max != int.MinValue) orbSortingOrder = Mathf.Min(max + 2, 190);
    }

    void OnEnable()
    {
        anim.OnStateEntered += HandleStateEntered;
        if (boss != null) boss.OnShieldBroken += HandleShieldBroken;
    }

    void OnDisable()
    {
        anim.OnStateEntered -= HandleStateEntered;
        if (boss != null) boss.OnShieldBroken -= HandleShieldBroken;
    }

    // ───────────── 외부 호출 ─────────────

    // 흡입 시작. 3페이즈가 아니거나 이미 사용했거나 대기/걷기 중이 아니면 false
    public bool Execute()
    {
        if (Used || !InPhase || !anim.IsAwake || anim.IsBusy) return false;
        // 보스는 좌우반전하지 않음 (원본 방향 유지). 구체는 스포이드가 어느 쪽에 있든 따라감
        if (!anim.PlaySwallow(suckDuration)) return false;
        Used = true;
        activeRun = true;
        return true;
    }

    // 스포이드 끝 월드 좌표
    public Vector3 TipPosition => tipBone != null ? tipBone.TransformPoint(tipLocalOffset) : transform.position;

    private void FindTargets()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerHealth>();
            if (player != null) playerCollider = player.GetComponent<Collider2D>();
        }
        // 싱글톤 접근자는 없으면 새로 만들어버리므로 직접 찾음
        if (energy == null) energy = FindFirstObjectByType<SkillEnergyManager>();
    }

    private Vector3 PlayerCenter => playerCollider != null ? playerCollider.bounds.center : player.transform.position;

    private float TotalEnergy => energy == null ? 0f : Mathf.Max(0f, energy.redEnergy) + Mathf.Max(0f, energy.greenEnergy) + Mathf.Max(0f, energy.blueEnergy);

    // ───────────── 진행 ─────────────

    private void HandleStateEntered(string state)
    {
        if (!activeRun) return;
        if (state == BossAnimStates.SwallowCharge)
        {
            attacking = true;
            TotalDrained = 0f;
            TotalShielded = 0f;
        }
        else if (state == BossAnimStates.SwallowSuck)
        {
            attacking = true;
            if (!IsSucking)
            {
                IsSucking = true;
                nextTick = Time.time;
                onSuckStart?.Invoke();
            }
        }
        else if (attacking)
        {
            attacking = false;
            IsSucking = false;
            activeRun = false;
            // 흡입이 끝나면 방어막을 shieldGain까지 채움 (아직 날아오는 구체는 최대치를 넘지 못함)
            if (TotalDrained > 0f && boss != null && boss.Shield < shieldGain)
                AddShield(shieldGain - boss.Shield);
            onSuckEnd?.Invoke();
        }
    }

    void Update()
    {
        // 3페이즈 도달 후 조건이 맞는 순간 한 번 발동 (보스가 다른 행동 중이면 끝날 때까지 재시도)
        if (autoTrigger && !Used && CanAutoSwallow())
        {
            Execute();
        }

        if (!IsSucking) return;
        while (Time.time >= nextTick)
        {
            nextTick += tickInterval;
            Tick();
        }
    }

    public bool CanAutoSwallow()
    {
        if (Used || !InPhase || !anim.IsAwake || anim.IsBusy) return false;
        FindTargets();
        if (player == null || energy == null) return false;
        if (TotalEnergy <= 0f) return false;
        return Vector2.Distance(TipPosition, PlayerCenter) <= triggerDistance;
    }

    private void Tick()
    {
        FindTargets();
        if (player == null || energy == null) return;

        Vector3 from = PlayerCenter;
        if (Vector2.Distance(from, TipPosition) > drainRadius) return;

        float amount = drainPerSecond * tickInterval;
        float drained = 0f;
        drained += DrainColor(ref energy.redEnergy, amount, redColor, from);
        drained += DrainColor(ref energy.greenEnergy, amount, greenColor, from);
        drained += DrainColor(ref energy.blueEnergy, amount, blueColor, from);

        if (drained > 0f)
        {
            TotalDrained += drained;
            onDrain?.Invoke(drained);
        }
    }

    private float DrainColor(ref float value, float amount, Color color, Vector3 from)
    {
        if (value <= 0f) return 0f;
        float taken = Mathf.Min(value, amount);
        value -= taken;
        float shield = taken * shieldPerEnergy;
        // 구체가 나오면 스포이드에 들어갈 때 충전, 안 나오면 바로 충전
        if (Random.value <= orbChance) SpawnOrb(from, color, shield);
        else AddShield(shield);
        return taken;
    }

    // 구체가 스포이드에 들어갔을 때 (BossDrainOrb에서 호출)
    public void Absorb(float shield, Color color)
    {
        AddShield(shield);
        // 스포이드 끝에서 작게 반짝
        BossFx.Burst(TipPosition, Vector2.up, 1, new Color(color.r, color.g, color.b, orbAlpha * 0.8f),
                     orbSize.x * 0.8f, orbSize.y * 1.6f, 0.5f, 360f, 0.25f, orbSortingOrder);
    }

    private void AddShield(float amount)
    {
        if (boss == null || amount <= 0f || boss.IsDead) return;
        float added = boss.AddShield(amount);
        if (added <= 0f) return;
        TotalShielded += added;
        onShield?.Invoke(added);
    }

    private void SpawnOrb(Vector3 from, Color color, float heal)
    {
        Vector3 pos = from + (Vector3)(Random.insideUnitCircle * orbSpawnJitter);
        float size = Random.Range(orbSize.x, orbSize.y);

        var core = BossFx.CreateSprite("DrainOrb", BossFx.DiscSprite, pos, size,
                                       new Color(color.r, color.g, color.b, orbAlpha), orbSortingOrder);
        // 은은한 빛 번짐
        BossFx.CreateSprite("Glow", BossFx.SoftSprite, pos, 1.9f,
                            new Color(color.r, color.g, color.b, orbAlpha * 0.6f), orbSortingOrder - 1, core.transform)
              .transform.localPosition = Vector3.zero;

        // 플레이어 몸에서 사방으로 살짝 튀어나온 뒤 스포이드 쪽으로 휘어 들어감
        Vector2 toTip = ((Vector2)(TipPosition - pos)).normalized;
        Vector2 outward = Random.insideUnitCircle.normalized;
        Vector2 v = (outward * 0.8f - toTip * 0.2f).normalized * orbStartSpeed * Random.Range(0.6f, 1.2f);

        var orb = core.gameObject.AddComponent<BossDrainOrb>();
        orb.Init(this, color, heal, v, orbMaxSpeed * Random.Range(0.85f, 1.15f), orbAcceleration, orbSteer * Random.Range(0.8f, 1.25f));
    }

    // ───────────── 방어막 파괴: 파동 + 에너지 반환 ─────────────

    private void HandleShieldBroken()
    {
        if (boss == null || boss.IsDead) return;
        StartCoroutine(ShieldBreakSequence());
    }

    private Vector3 BossCenter
    {
        get
        {
            var c = boss != null ? boss.GetComponent<Collider2D>() : null;
            return c != null ? c.bounds.center : transform.position;
        }
    }

    private IEnumerator ShieldBreakSequence()
    {
        FindTargets();
        Vector3 center = BossCenter;

        // 파동 (겹친 고리 두 개 + 번쩍임)
        float life = waveRadius / waveSpeed;
        Color sc = BossShieldFx.ShieldColor;
        SkillFx.Flash(center, new Color(1f, 1f, 1f, 0.55f), 2f, waveRadius * 0.8f, 0.25f, orbSortingOrder);
        SkillFx.Ring(center, new Color(1f, 1f, 1f, 0.9f), 2f, waveRadius * 2f, life, orbSortingOrder);
        SkillFx.Ring(center, new Color(sc.r, sc.g, sc.b, 0.7f), 1f, waveRadius * 1.7f, life * 1.2f, orbSortingOrder);

        // 파동이 플레이어에게 닿는 순간 밀어냄
        bool pushed = false;
        float radius = 0f;
        while (radius < waveRadius && !pushed)
        {
            radius += waveSpeed * Time.deltaTime;
            if (player != null && !player.IsDead)
            {
                Vector2 to = (Vector2)(PlayerCenter - center);
                if (to.magnitude <= radius)
                {
                    pushed = true;
                    Vector2 dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.down;
                    var move = player.GetComponent<PlayerMove>();
                    if (move != null) move.Knockback(dir * knockbackSpeed, knockbackDuration);
                    SkillFx.Flash(PlayerCenter, new Color(1f, 1f, 1f, 0.6f), 1f, 2.6f, 0.2f, orbSortingOrder);
                }
            }
            yield return null;
        }

        yield return new WaitForSeconds(returnDelay);

        // 보스에게서 색 에너지가 빠져나와 플레이어에게 돌아감
        int n = Mathf.Max(1, returnOrbsPerColor);
        float per = returnEnergy / n;
        var colors = new[] { (SkillElement.Red, redColor), (SkillElement.Green, greenColor), (SkillElement.Blue, blueColor) };
        for (int i = 0; i < n; i++)
        {
            foreach (var (element, color) in colors)
            {
                Vector3 from = BossCenter + (Vector3)(Random.insideUnitCircle * 1.2f);
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(5f, 9f);
                var e = element;
                var c = color;
                BossReturnOrb.Spawn(from, c, Random.Range(0.38f, 0.6f), 0.85f, orbSortingOrder,
                    () => player != null ? PlayerCenter : from,
                    () => GiveEnergy(e, per, c),
                    v, Random.Range(20f, 26f), 30f, Random.Range(5f, 7f));
            }
            yield return new WaitForSeconds(0.06f);
        }
    }

    private void GiveEnergy(SkillElement element, float amount, Color color)
    {
        if (energy == null) energy = FindFirstObjectByType<SkillEnergyManager>();
        if (energy != null) energy.AddEnergy(element, amount);
        if (player != null)
            SkillFx.Flash(PlayerCenter, new Color(color.r, color.g, color.b, 0.45f), 0.6f, 1.8f, 0.2f, orbSortingOrder);
    }

    void OnDrawGizmosSelected()
    {
        if (!drawTipGizmo) return;
        var bone = tipBone != null ? tipBone : transform.Find(tipBonePath);
        Vector3 tip = bone != null ? bone.TransformPoint(tipLocalOffset) : transform.position;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(tip, 0.25f);
        Gizmos.color = new Color(1f, 0f, 1f, 0.25f);
        Gizmos.DrawWireSphere(tip, drainRadius);
    }
}

// 추출된 색 에너지 구체: 스포이드 끝을 따라가다 닿으면 작아지며 사라짐
public class BossDrainOrb : MonoBehaviour
{
    private BossSwallowDrain owner;
    private Color color;
    private float heal;
    private bool delivered;
    private Vector2 velocity;
    private float maxSpeed, acceleration, steer;
    private float speed;
    private float baseSize;
    private float age;
    private SpriteRenderer sr;
    private SpriteRenderer glow;
    private float baseAlpha, glowAlpha;
    private float wobbleSeed;
    private bool absorbing;
    private float absorbTime;

    private const float MaxLifetime = 4f;
    private const float ArriveDistance = 0.25f;
    private const float AbsorbDuration = 0.1f;

    public void Init(BossSwallowDrain owner, Color color, float heal, Vector2 velocity, float maxSpeed, float acceleration, float steer)
    {
        this.owner = owner;
        this.color = color;
        this.heal = heal;
        this.velocity = velocity;
        this.maxSpeed = maxSpeed;
        this.acceleration = acceleration;
        this.steer = steer;
        speed = velocity.magnitude;
        baseSize = transform.localScale.x;
        sr = GetComponent<SpriteRenderer>();
        glow = transform.childCount > 0 ? transform.GetChild(0).GetComponent<SpriteRenderer>() : null;
        baseAlpha = sr.color.a;
        glowAlpha = glow != null ? glow.color.a : 0f;
        wobbleSeed = Random.Range(0f, 100f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (owner == null || age > MaxLifetime)
        {
            Deliver(); // 도착 못 해도 회복량은 잃지 않음
            Destroy(gameObject);
            return;
        }

        Vector3 target = owner.TipPosition;

        if (absorbing)
        {
            // 스포이드 끝에 붙어서 쪼그라들며 사라짐
            absorbTime += Time.deltaTime;
            float k = absorbTime / AbsorbDuration;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = Vector3.Lerp(transform.position, target, 0.6f);
            transform.localScale = Vector3.one * baseSize * 0.45f * (1f - k);
            return;
        }

        Vector2 pos = transform.position;
        Vector2 toTarget = (Vector2)target - pos;
        float dist = toTarget.magnitude;

        // 처음엔 느리게 튀어나오고 점점 빨라지며 목표로 방향을 틈
        speed = Mathf.Min(maxSpeed, speed + acceleration * Time.deltaTime);
        Vector2 desired = toTarget / Mathf.Max(dist, 0.0001f) * speed;
        velocity = Vector2.Lerp(velocity, desired, 1f - Mathf.Exp(-steer * Time.deltaTime));

        // 살짝 흔들리며 날아감
        Vector2 perp = new Vector2(-velocity.y, velocity.x).normalized;
        float wobble = Mathf.Sin((age + wobbleSeed) * 14f) * 0.6f * Mathf.Clamp01(dist / 3f);

        Vector2 step = (velocity + perp * wobble) * Time.deltaTime;
        if (step.magnitude >= dist || dist <= ArriveDistance)
        {
            transform.position = target;
            absorbing = true;
            Deliver();
            return;
        }
        transform.position = pos + step;

        // 스포이드에 가까워질수록 작아지고 진해짐
        float near = Mathf.Clamp01(dist / 2.5f);
        transform.localScale = Vector3.one * baseSize * Mathf.Lerp(0.45f, 1f, near);
        float appear = Mathf.Clamp01(age / 0.12f);
        SetAlpha(sr, baseAlpha * appear);
        if (glow != null) SetAlpha(glow, glowAlpha * appear * near);
    }

    private void Deliver()
    {
        if (delivered || owner == null) return;
        delivered = true;
        owner.Absorb(heal, color);
    }

    private static void SetAlpha(SpriteRenderer r, float a)
    {
        var c = r.color;
        c.a = a;
        r.color = c;
    }
}
