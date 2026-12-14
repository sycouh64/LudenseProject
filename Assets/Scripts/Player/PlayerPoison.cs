using UnityEngine;

// 플레이어 독 상태 (GreenEnemy 접촉 등)
//
//  PlayerPoison.Apply(player, 지속시간, 틱당 피해, 틱 간격)
//  - 중첩되지 않음: 이미 독에 걸려 있으면 피해량은 그대로, 남은 시간만 새 지속시간으로 다시 채움(더 길 때만)
//  - tickInterval마다 tickDamage 피해 (방어력 적용은 PlayerHealth.TakeDamage가 처리)
//  이펙트
//  - 걸리는 순간: 초록 독 물보라 + 번쩍임
//  - 걸려 있는 동안: 몸이 초록빛으로 맥박치듯 물들고, 몸에서 독 거품이 보글보글 올라오며 독 방울이 떨어짐
//  - 피해가 들어갈 때마다: 몸에서 초록 거품이 톡 터짐
//  - 끝나면 원래 색으로 돌아감
public class PlayerPoison : MonoBehaviour
{
    public static readonly Color PoisonColor = new Color(0.45f, 1f, 0.2f);
    const int FxOrder = 158;

    public bool IsPoisoned => remaining > 0f;
    public float Remaining => remaining;

    private PlayerHealth health;
    private Collider2D body;
    private float remaining;
    private float tickDamage, tickInterval, tickTimer;
    private float bubbleTimer, dripTimer, age;
    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private SpriteRenderer aura;

    // 독 걸기 (중첩 없음). 실제로 새로 걸렸으면 true
    public static bool Apply(GameObject player, float duration, float tickDamage, float tickInterval)
    {
        if (player == null) return false;
        var health = player.GetComponent<PlayerHealth>();
        if (health == null || health.IsDead) return false;

        var p = player.GetComponent<PlayerPoison>();
        if (p == null) p = player.AddComponent<PlayerPoison>();
        return p.Begin(duration, tickDamage, tickInterval);
    }

    private bool Begin(float duration, float damage, float interval)
    {
        bool fresh = !IsPoisoned;
        if (fresh)
        {
            health = GetComponent<PlayerHealth>();
            body = GetComponent<Collider2D>();
            tickDamage = damage;
            tickInterval = Mathf.Max(0.1f, interval);
            tickTimer = tickInterval;
            age = 0f;
            CaptureColors();
            aura = BossFx.CreateSprite("PoisonAura", BossFx.SoftSprite, Center, 1.6f, Color.clear, FxOrder - 1);

            // 걸리는 순간
            SkillFx.Flash(Center, new Color(PoisonColor.r, PoisonColor.g, PoisonColor.b, 0.6f), 0.4f, 2.4f, 0.35f, FxOrder);
            SkillFx.Shards(Center, new Color(0.35f, 0.85f, 0.15f, 0.9f), 10, 0.16f, 4f, 0.45f, FxOrder, Vector2.up, 240f, 9f);
        }
        // 중첩하지 않고 시간만 다시 채움
        remaining = Mathf.Max(remaining, duration);
        enabled = true;
        return fresh;
    }

    private Vector3 Center => body != null ? (Vector3)body.bounds.center : transform.position;

    private void CaptureColors()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
    }

    void Update()
    {
        if (!IsPoisoned) return;
        if (health == null || health.IsDead)
        {
            End();
            return;
        }

        float dt = Time.deltaTime;
        age += dt;
        remaining -= dt;

        // 피해
        tickTimer -= dt;
        if (tickTimer <= 0f)
        {
            tickTimer += tickInterval;
            health.TakeDamage(tickDamage);
            Vector3 c = Center;
            SkillFx.Flash(c, new Color(PoisonColor.r, PoisonColor.g, PoisonColor.b, 0.45f), 0.3f, 1.4f, 0.25f, FxOrder);
            BossFx.Burst(c + Vector3.up * 0.2f, Vector2.up, 4, new Color(0.4f, 0.9f, 0.15f, 0.7f), 0.3f, 0.05f, 2f, 180f, 0.4f, FxOrder);
            if (health.IsDead) { End(); return; }
        }

        // 몸 색: 초록빛으로 맥박
        float pulse = 0.5f + 0.5f * Mathf.Sin(age * 7f);
        float fadeOut = Mathf.Clamp01(remaining / 0.4f); // 끝날 때 서서히 원래 색으로
        float tint = Mathf.Lerp(0.35f, 0.65f, pulse) * fadeOut;
        if (renderers != null)
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                var b = baseColors[i];
                var g = new Color(b.r * 0.45f, Mathf.Min(1f, b.g * 1.05f), b.b * 0.35f, renderers[i].color.a);
                var c = Color.Lerp(b, g, tint);
                c.a = renderers[i].color.a; // 투명도는 다른 연출(사망 등)에 맡김
                renderers[i].color = c;
            }

        if (aura != null)
        {
            aura.transform.position = Center;
            aura.transform.localScale = Vector3.one * (1.5f + 0.3f * pulse);
            aura.color = new Color(PoisonColor.r, PoisonColor.g, PoisonColor.b, 0.3f * fadeOut * (0.6f + 0.4f * pulse));
        }

        // 독 거품: 몸에서 보글보글 올라옴
        bubbleTimer -= dt;
        if (bubbleTimer <= 0f)
        {
            bubbleTimer = Random.Range(0.06f, 0.14f);
            SpawnBubble();
        }
        // 독 방울: 가끔 아래로 떨어짐
        dripTimer -= dt;
        if (dripTimer <= 0f)
        {
            dripTimer = Random.Range(0.25f, 0.45f);
            Vector3 p = Center + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.2f), 0f);
            SkillFx.Shards(p, new Color(0.3f, 0.75f, 0.1f, 0.9f), 1, 0.13f, 0.6f, 0.6f, FxOrder, Vector2.down, 40f, 8f);
        }

        if (remaining <= 0f) End();
    }

    private void SpawnBubble()
    {
        Bounds b = body != null ? body.bounds : new Bounds(transform.position, Vector3.one);
        Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.center.y + b.extents.y * 0.6f), 0f);
        float size = Random.Range(0.12f, 0.26f);
        bool ring = Random.value < 0.5f;
        var sr = BossFx.CreateSprite("PoisonBubble", ring ? BossFx.RingSprite : BossFx.DiscSprite, p, size,
                                     new Color(PoisonColor.r * Random.Range(0.6f, 1f), PoisonColor.g, PoisonColor.b * 0.5f, 0.85f), FxOrder);
        sr.gameObject.AddComponent<PoisonBubble>().Init(Random.Range(0.5f, 0.9f));
    }

    private void End()
    {
        remaining = 0f;
        if (renderers != null)
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                var c = baseColors[i];
                c.a = renderers[i].color.a;
                renderers[i].color = c;
            }
        if (aura != null) Destroy(aura.gameObject);
        aura = null;
        enabled = false;
    }

    void OnDestroy()
    {
        if (aura != null) Destroy(aura.gameObject);
    }
}

// 독 거품: 흔들리며 위로 떠오르다 커지며 톡 터짐
public class PoisonBubble : MonoBehaviour
{
    private float life, age, seed, baseSize;
    private SpriteRenderer sr;
    private float alpha;

    public void Init(float life)
    {
        this.life = life;
        seed = Random.Range(0f, 10f);
        baseSize = transform.localScale.x;
        sr = GetComponent<SpriteRenderer>();
        alpha = sr.color.a;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = age / life;
        if (k >= 1f)
        {
            // 터질 때 작은 고리
            SkillFx.Ring(transform.position, new Color(sr.color.r, sr.color.g, sr.color.b, 0.6f), baseSize, baseSize * 2.2f, 0.15f, sr.sortingOrder);
            Destroy(gameObject);
            return;
        }
        transform.position += new Vector3(Mathf.Sin((age + seed) * 9f) * 0.4f, 1.1f, 0f) * Time.deltaTime;
        transform.localScale = Vector3.one * baseSize * (1f + 0.5f * k);
        var c = sr.color;
        c.a = alpha * Mathf.Clamp01(age / 0.08f) * (k > 0.8f ? (1f - k) / 0.2f : 1f);
        sr.color = c;
    }
}
