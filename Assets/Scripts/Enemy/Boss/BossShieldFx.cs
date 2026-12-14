using UnityEngine;

// 보스 방어막 표시 (BossScript.AddShield 때 자동으로 붙음)
//  - 방어막이 있는 동안 보스를 감싸는 푸르스름한 막 + 테두리. 남은 양이 많을수록 진함
//  - 충전될 때: 막이 살짝 부풀며 밝아짐
//  - 막아낼 때: 테두리가 번쩍
//  - 깨질 때: 막이 터지며 파편이 흩어짐
public class BossShieldFx : MonoBehaviour
{
    public static readonly Color ShieldColor = new Color(0.55f, 0.88f, 1f);
    const int Order = 120;

    private BossScript boss;
    private Collider2D body;
    private SpriteRenderer fill, rim, glow;
    private float pulse;      // 충전 반짝임
    private float hitFlash;   // 피격 반짝임
    private float shown;      // 표시 정도 (부드럽게)
    private float age;

    void Awake()
    {
        boss = GetComponent<BossScript>();
        body = GetComponent<Collider2D>();
        glow = BossFx.CreateSprite("BossShieldGlow", BossFx.SoftSprite, Center, 1f, Color.clear, Order - 1);
        fill = BossFx.CreateSprite("BossShieldFill", BossFx.SoftSprite, Center, 1f, Color.clear, Order);
        rim = BossFx.CreateSprite("BossShieldRim", BossFx.RingSprite, Center, 1f, Color.clear, Order + 1);
    }

    private Vector3 Center => body != null ? body.bounds.center : transform.position;

    private float Diameter
    {
        get
        {
            if (body == null) return 4f;
            var e = body.bounds.extents;
            return Mathf.Max(e.x, e.y) * 2f * 1.25f;
        }
    }

    private float Ratio => boss != null && boss.MaxShield > 0f ? Mathf.Clamp01(boss.Shield / boss.MaxShield) : 0f;

    public void Charge() { pulse = 1f; }

    public void Hit()
    {
        hitFlash = 1f;
        SkillFx.Ring(Center, new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.6f), Diameter * 0.9f, Diameter * 1.05f, 0.18f, Order + 2);
    }

    public void Break()
    {
        Vector3 c = Center;
        float d = Diameter;
        SkillFx.Flash(c, new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.7f), d * 0.8f, d * 1.4f, 0.3f, Order + 2);
        SkillFx.Ring(c, new Color(1f, 1f, 1f, 0.9f), d * 0.9f, d * 1.6f, 0.35f, Order + 2);
        SkillFx.Shards(c, new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.95f), 26, 0.22f, 9f, 0.6f, Order + 2);
        shown = 0f;
        hitFlash = 0f;
        pulse = 0f;
        Apply();
    }

    void LateUpdate()
    {
        if (boss == null || boss.IsDead)
        {
            Destroy(this);
            return;
        }
        float dt = Time.deltaTime;
        age += dt;
        pulse = Mathf.Max(0f, pulse - dt * 2.5f);
        hitFlash = Mathf.Max(0f, hitFlash - dt * 6f);
        float target = boss.Shield > 0f ? 1f : 0f;
        shown = Mathf.MoveTowards(shown, target, dt * 4f);
        Apply();
    }

    private void Apply()
    {
        if (fill == null) return;
        Vector3 c = Center;
        float d = Diameter * (1f + 0.06f * pulse + 0.015f * Mathf.Sin(age * 3f));
        float strength = shown * Mathf.Lerp(0.45f, 1f, Ratio); // 남은 양이 적으면 옅어짐
        float shimmer = 0.85f + 0.15f * Mathf.Sin(age * 5f);

        Place(glow, c, d * 1.25f, 0.18f * strength + 0.25f * pulse * shown);
        Place(fill, c, d, (0.2f * shimmer + 0.15f * pulse + 0.25f * hitFlash) * strength);
        Place(rim, c, d, (0.55f * shimmer + 0.35f * hitFlash + 0.3f * pulse) * strength);
        rim.color = Color.Lerp(rim.color, new Color(1f, 1f, 1f, rim.color.a), hitFlash);
    }

    private static void Place(SpriteRenderer sr, Vector3 c, float d, float alpha)
    {
        sr.transform.position = c;
        sr.transform.localScale = Vector3.one * d;
        sr.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, Mathf.Clamp01(alpha));
    }

    void OnDestroy()
    {
        if (fill != null) Destroy(fill.gameObject);
        if (rim != null) Destroy(rim.gameObject);
        if (glow != null) Destroy(glow.gameObject);
    }
}
