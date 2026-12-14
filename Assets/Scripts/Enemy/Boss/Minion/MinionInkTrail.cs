using System.Collections.Generic;
using UnityEngine;

// BlueEnemy 기믹: 지나간 길에 검은 잉크 자국
//  - 움직이는 동안 발밑에 일정 간격으로 검은 자국을 남김
//  - 자국은 lifetime(15초) 동안 남고, 마지막 fadeTime 동안 서서히 옅어지며 사라짐
//  - 플레이어가 자국을 밟으면 피해. 여러 자국을 동시에 밟아도 피해 간격은 모든 자국이 공유 (중첩 없음)
//  - 거의 다 사라진 자국(옅어지는 후반부)은 피해를 주지 않음
[RequireComponent(typeof(BossMinion))]
public class MinionInkTrail : MonoBehaviour
{
    [Header("자국")]
    [Tooltip("이만큼 움직일 때마다 자국 하나")]
    [SerializeField] private float spacing = 0.45f;
    [Tooltip("자국 지름")]
    [SerializeField] private float size = 1.2f;
    [Tooltip("자국이 남아 있는 시간(초)")]
    [SerializeField] private float lifetime = 15f;
    [Tooltip("사라지기 전 서서히 옅어지는 시간(초, lifetime에 포함)")]
    [SerializeField] private float fadeTime = 3f;
    [SerializeField] private Color inkColor = new Color(0.05f, 0.05f, 0.08f, 0.9f);
    [SerializeField] private int groundOrder = -400;

    [Header("피해")]
    [SerializeField] private float damage = 5f;
    [Tooltip("자국 위에 있는 동안 피해 간격(초). 모든 자국이 공유")]
    [SerializeField] private float damageInterval = 0.6f;

    private BossMinion minion;
    private Collider2D body;
    private Vector2 lastDrop;
    private bool hasLast;

    void Awake()
    {
        minion = GetComponent<BossMinion>();
        body = GetComponent<Collider2D>();
    }

    private Vector2 Feet
    {
        get
        {
            if (body == null) return transform.position;
            var b = body.bounds;
            return new Vector2(b.center.x, b.min.y + b.extents.y * 0.15f);
        }
    }

    void Update()
    {
        if (minion == null || !minion.IsActive)
        {
            hasLast = false;
            return;
        }
        Vector2 f = Feet;
        if (!hasLast)
        {
            lastDrop = f;
            hasLast = true;
            InkPuddle.Spawn(f, size, inkColor, lifetime, fadeTime, groundOrder, damage, damageInterval);
            return;
        }
        // 빨리 움직여도 끊기지 않도록 간격마다 채워 넣음
        float dist = Vector2.Distance(lastDrop, f);
        while (dist >= spacing)
        {
            lastDrop = Vector2.MoveTowards(lastDrop, f, spacing);
            dist -= spacing;
            InkPuddle.Spawn(lastDrop, size, inkColor, lifetime, fadeTime, groundOrder, damage, damageInterval);
        }
    }
}

// 잉크 자국 하나. 피해 판정은 static으로 모아 플레이어 기준 한 번만 처리 (중첩 방지)
public class InkPuddle : MonoBehaviour
{
    const float Flatten = 0.6f;          // 바닥에 깔린 느낌으로 세로를 눌러 줌
    const float HarmUntil = 0.7f;        // 옅어지는 구간의 70%가 지나면 더는 피해 없음

    static readonly List<InkPuddle> active = new List<InkPuddle>();
    static float nextHitTime;
    static int lastCheckFrame = -1;
    static GameObject player;
    static Collider2D playerCollider;
    static PlayerHealth playerHealth;

    private SpriteRenderer sr;
    private SpriteRenderer[] drops;
    private float[] dropAlphas;
    private float life, fade, age, radius, damage, interval, baseAlpha;
    private Vector3 baseScale;

    public static void Spawn(Vector2 pos, float size, Color color, float life, float fade, int order, float damage, float interval)
    {
        // 진로에서 살짝 벗어나게 흩뿌려 줄줄이 이어진 느낌을 없앰
        pos += Random.insideUnitCircle * size * 0.18f;
        float d = size * Random.Range(0.75f, 1.2f);

        // 본체: 불투명한 잉크 (겹쳐도 얼룩덜룩한 마디가 생기지 않게 alpha 1)
        var core = new Color(color.r, color.g, color.b, 1f);
        var sr = BossFx.CreateSprite("InkPuddle", BossFx.DiscSprite, pos, d, core, order);
        var p = sr.gameObject.AddComponent<InkPuddle>();
        p.sr = sr;
        p.life = life;
        p.fade = Mathf.Clamp(fade, 0.1f, life);
        p.radius = d * 0.5f;
        p.damage = damage;
        p.interval = interval;
        p.baseAlpha = color.a;

        var parts = new List<SpriteRenderer>();
        var alphas = new List<float>();
        void Add(SpriteRenderer r, float a) { r.transform.SetParent(sr.transform, true); parts.Add(r); alphas.Add(a); }

        // 번진 가장자리: 부드러운 그림자 (아래 층)
        Add(BossFx.CreateSprite("InkBleed", BossFx.SoftSprite, pos, d * 1.7f, new Color(color.r, color.g, color.b, 0.5f), order - 1), 0.5f);

        // 모양을 불규칙하게: 본체에 붙은 작은 덩어리들
        int lobes = Random.Range(2, 4);
        for (int i = 0; i < lobes; i++)
        {
            Vector2 off = Random.insideUnitCircle.normalized * d * Random.Range(0.25f, 0.4f);
            Add(BossFx.CreateSprite("InkLobe", BossFx.DiscSprite, pos + off, d * Random.Range(0.45f, 0.65f), core, order), 1f);
        }
        // 주변에 튄 잉크 방울
        int n = Random.Range(1, 4);
        for (int i = 0; i < n; i++)
        {
            Vector2 off = Random.insideUnitCircle.normalized * d * Random.Range(0.65f, 0.95f);
            Add(BossFx.CreateSprite("InkDrop", BossFx.DiscSprite, pos + off, d * Random.Range(0.1f, 0.2f), core, order), 1f);
        }
        p.drops = parts.ToArray();
        p.dropAlphas = alphas.ToArray();

        // 바닥에 철퍽 떨어지듯 살짝 커졌다 자리잡음
        p.baseScale = sr.transform.localScale;
        p.baseScale.y *= Flatten;
        sr.transform.localScale = p.baseScale * 0.6f;
    }

    void OnEnable() { active.Add(this); }
    void OnDisable() { active.Remove(this); }

    private float FadeK => Mathf.Clamp01((age - (life - fade)) / fade); // 0: 진함, 1: 사라짐
    private bool Harmful => FadeK < HarmUntil;

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life)
        {
            Destroy(gameObject);
            return;
        }

        // 철퍽: 0.15초 동안 0.6 → 1.08 → 1
        float pop = age < 0.15f ? Mathf.Lerp(0.6f, 1.08f, age / 0.15f)
                  : age < 0.3f ? Mathf.Lerp(1.08f, 1f, (age - 0.15f) / 0.15f) : 1f;
        transform.localScale = baseScale * pop;

        // 페이드 아웃: 옅어지면서 살짝 말라 줄어듦
        float k = FadeK;
        float a = 1f - k * k * (3f - 2f * k); // smooth
        SetAlpha(a);
        if (k > 0f) transform.localScale = baseScale * Mathf.Lerp(1f, 0.85f, k);

        CheckPlayer();
    }

    // 전체를 한 덩어리로 보이게 같은 비율로 옅게
    private void SetAlpha(float a)
    {
        var c = sr.color; c.a = baseAlpha * a; sr.color = c;
        if (drops == null) return;
        for (int i = 0; i < drops.Length; i++)
        {
            if (drops[i] == null) continue;
            var dc = drops[i].color; dc.a = dropAlphas[i] * baseAlpha * a; drops[i].color = dc;
        }
    }

    // 프레임당 한 번, 모든 자국을 대상으로 플레이어 판정 (피해 쿨타임 공유)
    private static void CheckPlayer()
    {
        if (lastCheckFrame == Time.frameCount) return;
        lastCheckFrame = Time.frameCount;
        if (Time.time < nextHitTime) return;

        if (player == null)
        {
            player = GameObject.FindWithTag("Player");
            if (player == null) return;
            playerCollider = player.GetComponent<Collider2D>();
            playerHealth = player.GetComponent<PlayerHealth>();
        }
        if (playerHealth == null || playerHealth.IsDead || playerCollider == null || !playerCollider.enabled) return;

        // 발밑 기준: 콜라이더 아래쪽 띠
        var b = playerCollider.bounds;
        Vector2 feet = new Vector2(b.center.x, b.min.y + b.extents.y * 0.2f);
        float footHalfW = b.extents.x * 0.8f;

        foreach (var p in active)
        {
            if (p == null || !p.Harmful) continue;
            Vector2 c = p.transform.position;
            float rx = p.radius + footHalfW;
            float ry = p.radius * Flatten + b.extents.y * 0.25f;
            float dx = (feet.x - c.x) / rx, dy = (feet.y - c.y) / ry;
            if (dx * dx + dy * dy > 1f) continue;

            playerHealth.TakeDamage(p.damage);
            nextHitTime = Time.time + p.interval;
            HitFx(feet, b.center);
            return;
        }
    }

    private static void HitFx(Vector2 feet, Vector3 center)
    {
        // 발밑에서 검은 잉크가 튀어오르고, 몸에 어두운 번쩍임
        SkillFx.Shards(feet, new Color(0.05f, 0.05f, 0.09f, 0.95f), 7, 0.14f, 3.2f, 0.4f, 157, Vector2.up, 110f, 9f);
        SkillFx.Flash(center, new Color(0.1f, 0.1f, 0.2f, 0.45f), 0.4f, 1.6f, 0.22f, 157);
        SkillFx.Ring(feet, new Color(0.1f, 0.1f, 0.18f, 0.6f), 0.3f, 1.3f, 0.3f, 157, 0.55f);
    }
}
