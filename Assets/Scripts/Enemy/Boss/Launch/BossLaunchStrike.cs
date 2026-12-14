using System;
using System.Collections;
using UnityEngine;

// 낙하 공격 1회: 붉은 위험 표시가 작은 원에서 커지고 -> 최대 크기 도달 후 하늘에서 검은 구체가 떨어짐 -> 착지 시 범위 안 플레이어에게 피해
// 보스가 죽어도 이미 시작된 낙하는 끝까지 진행되도록 별도 오브젝트로 동작
public class BossLaunchStrike : MonoBehaviour
{
    [Serializable]
    public struct Settings
    {
        public float radius;          // 피해/위험 표시 반지름
        public float damage;
        public float warnStartScale;  // 위험 표시 시작 크기 (최종 크기 대비)
        public float warnGrowTime;    // 위험 표시가 최대 크기까지 커지는 시간
        public float fallTime;        // 구체가 화면 위에서 떨어지는 시간
        public float orbDiameter;
        public Color warnColor;
        public int groundSortingOrder; // 위험 표시
        public int orbSortingOrder;    // 떨어지는 구체, 착지 이펙트
    }

    public event Action<BossLaunchStrike, bool> OnImpact; // (strike, 플레이어 명중 여부)

    private Settings s;
    private SpriteRenderer warnFill;
    private SpriteRenderer warnRing;

    // 플레이어 스킬(메테오) 등에서 재사용할 때 쓰는 옵션
    private Func<Vector2, bool> customDamage; // 지정하면 플레이어 대신 이 함수로 피해 처리
    private Color? orbColor;                   // 지정하면 검은 구체 대신 이 색의 빛나는 구체
    private Color? impactColor;                // 착지 연기 색

    public static BossLaunchStrike Spawn(Vector2 position, Settings settings)
    {
        return Spawn(position, settings, null, null, null);
    }

    public static BossLaunchStrike Spawn(Vector2 position, Settings settings, Func<Vector2, bool> damage, Color? orbColor, Color? impactColor)
    {
        var go = new GameObject("BossLaunchStrike");
        go.transform.position = position;
        var strike = go.AddComponent<BossLaunchStrike>();
        strike.s = settings;
        strike.customDamage = damage;
        strike.orbColor = orbColor;
        strike.impactColor = impactColor;
        strike.StartCoroutine(strike.Run());
        return strike;
    }

    private IEnumerator Run()
    {
        float diameter = s.radius * 2f;
        Color fillColor = s.warnColor;
        Color ringColor = new Color(s.warnColor.r, s.warnColor.g, s.warnColor.b, Mathf.Clamp01(s.warnColor.a * 1.6f));

        // 최종 범위를 알려주는 테두리 + 안쪽에서 커지는 원
        warnRing = BossFx.CreateSprite("WarnRing", BossFx.RingSprite, transform.position, diameter,
                                       new Color(ringColor.r, ringColor.g, ringColor.b, 0f), s.groundSortingOrder, transform);
        warnFill = BossFx.CreateSprite("WarnFill", BossFx.DiscSprite, transform.position, diameter * s.warnStartScale,
                                       fillColor, s.groundSortingOrder, transform);

        // 1) 위험 표시 확대
        float t = 0f;
        while (t < s.warnGrowTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / s.warnGrowTime);
            float ease = k * k * (3f - 2f * k);
            warnFill.transform.localScale = Vector3.one * diameter * Mathf.Lerp(s.warnStartScale, 1f, ease);
            SetAlpha(warnRing, ringColor.a * Mathf.Clamp01(k * 3f));
            yield return null;
        }
        warnFill.transform.localScale = Vector3.one * diameter;

        // 2) 하늘에서 구체 낙하 (위험 표시는 깜빡이며 강조)
        Vector3 target = transform.position;
        Vector3 start = new Vector3(target.x, Mathf.Max(BossFx.CameraTopY(s.orbDiameter + 1f), target.y + 12f), 0f);
        SpriteRenderer orb;
        if (orbColor.HasValue)
        {
            // 색 구체: 밝은 원 + 주변 빛 번짐
            Color c = orbColor.Value;
            orb = BossFx.CreateSprite("FallingOrb", BossFx.DiscSprite, start, s.orbDiameter * 1.35f, c, s.orbSortingOrder);
            var glow = BossFx.CreateSprite("Glow", BossFx.SoftSprite, start, 2f, new Color(c.r, c.g, c.b, 0.55f), s.orbSortingOrder - 1, orb.transform);
            glow.transform.localPosition = Vector3.zero;
            var core = BossFx.CreateSprite("Core", BossFx.SoftSprite, start, 0.75f, new Color(1f, 0.95f, 0.7f, 0.9f), s.orbSortingOrder + 1, orb.transform);
            core.transform.localPosition = Vector3.zero;
        }
        else
        {
            orb = BossFx.CreateSprite("FallingOrb", BossFx.OrbSprite, start, s.orbDiameter * 1.35f, Color.white, s.orbSortingOrder);
        }
        float trailTimer = 0f;

        t = 0f;
        while (t < s.fallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / s.fallTime);
            orb.transform.position = Vector3.LerpUnclamped(start, target, k * k); // 가속 낙하
            orb.transform.localScale = Vector3.one * s.orbDiameter * Mathf.Lerp(1.35f, 1f, k);
            float blink = 0.75f + 0.25f * Mathf.Sin(t * 40f);
            SetAlpha(warnFill, fillColor.a * blink);

            // 색 구체는 떨어지면서 연기 꼬리를 남김
            if (impactColor.HasValue)
            {
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.02f;
                    BossFx.Burst(orb.transform.position, Vector2.up, 1, impactColor.Value, s.orbDiameter * 0.6f, s.orbDiameter * 1.4f,
                                 1.5f, 50f, 0.35f, s.orbSortingOrder - 2);
                }
            }
            yield return null;
        }

        // 3) 착지: 피해 판정 + 이펙트
        bool hit = customDamage != null ? customDamage(target) : DamagePlayer(target);
        Destroy(orb.gameObject);
        BossFx.Burst(target, Vector2.up, 10, new Color(0.08f, 0.08f, 0.1f, 0.9f), s.orbDiameter * 0.5f, s.orbDiameter * 1.3f,
                     s.radius * 4f, 360f, 0.45f, s.orbSortingOrder);
        if (impactColor.HasValue)
        {
            BossFx.Burst(target, Vector2.up, 14, impactColor.Value, s.orbDiameter * 0.6f, diameter * 0.9f,
                         s.radius * 3.5f, 360f, 0.55f, s.orbSortingOrder + 1);
        }
        BossFx.Burst(target, Vector2.up, 6, new Color(1f, 1f, 1f, 0.55f), s.orbDiameter * 0.6f, diameter * 1.1f,
                     s.radius * 2.5f, 360f, 0.6f, s.orbSortingOrder - 1);
        OnImpact?.Invoke(this, hit);

        // 4) 위험 표시 퇴장 (살짝 퍼지며 사라짐)
        t = 0f;
        const float fadeTime = 0.3f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeTime);
            warnFill.transform.localScale = Vector3.one * diameter * (1f + 0.15f * k);
            SetAlpha(warnFill, fillColor.a * (1f - k));
            SetAlpha(warnRing, ringColor.a * (1f - k));
            yield return null;
        }
        Destroy(gameObject);
    }

    private bool DamagePlayer(Vector3 center)
    {
        bool hit = false;
        // 콜라이더가 범위에 걸치면 명중
        foreach (var col in Physics2D.OverlapCircleAll(center, s.radius))
        {
            var health = col.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(s.damage);
                return true;
            }
        }
        // 플레이어에 콜라이더가 없거나 트리거 레이어 문제일 때를 대비해 위치로도 확인
        var player = FindAnyObjectByType<PlayerHealth>();
        if (player != null && Vector2.Distance(player.transform.position, center) <= s.radius)
        {
            player.TakeDamage(s.damage);
            hit = true;
        }
        return hit;
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        var c = sr.color;
        c.a = a;
        sr.color = c;
    }
}
