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

    public static BossLaunchStrike Spawn(Vector2 position, Settings settings)
    {
        var go = new GameObject("BossLaunchStrike");
        go.transform.position = position;
        var strike = go.AddComponent<BossLaunchStrike>();
        strike.s = settings;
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
        var orb = BossFx.CreateSprite("FallingOrb", BossFx.OrbSprite, start, s.orbDiameter * 1.35f, Color.white, s.orbSortingOrder);

        t = 0f;
        while (t < s.fallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / s.fallTime);
            orb.transform.position = Vector3.LerpUnclamped(start, target, k * k); // 가속 낙하
            orb.transform.localScale = Vector3.one * s.orbDiameter * Mathf.Lerp(1.35f, 1f, k);
            float blink = 0.75f + 0.25f * Mathf.Sin(t * 40f);
            SetAlpha(warnFill, fillColor.a * blink);
            yield return null;
        }

        // 3) 착지: 피해 판정 + 이펙트
        bool hit = DamagePlayer(target);
        Destroy(orb.gameObject);
        BossFx.Burst(target, Vector2.up, 10, new Color(0.08f, 0.08f, 0.1f, 0.9f), s.orbDiameter * 0.5f, s.orbDiameter * 1.3f,
                     s.radius * 4f, 360f, 0.45f, s.orbSortingOrder);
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
