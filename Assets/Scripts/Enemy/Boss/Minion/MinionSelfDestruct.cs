using System.Collections;
using UnityEngine;

// RedEnemy 기믹: 자폭
//
//  플레이어가 triggerDistance 안에 들어오면
//   1) 그 자리에 멈춰 서고 (대기 애니메이션)
//   2) 예고 (fuseTime 동안)
//      - 바닥에 폭발 범위를 보여 주는 붉은 원 (테두리가 깜빡이고, 안쪽이 시간에 맞춰 가득 차오름)
//      - 몸이 점점 부풀고 떨리며, 몸에서 붉은 빛이 점점 빠르게 깜빡임, 불꽃이 튐
//   3) 폭발: 범위 안의 플레이어에게 피해, 섬광 + 충격파 + 불꽃/연기/파편 + 화면 흔들림
//   4) 적은 사라짐 (자폭으로 죽으면 에너지 보상 없음, 예고 중에 플레이어가 잡으면 보상 있음)
[RequireComponent(typeof(BossMinion))]
public class MinionSelfDestruct : MonoBehaviour
{
    [Header("발동")]
    [Tooltip("플레이어(중심)와 이 거리 안이면 멈추고 자폭 준비")]
    [SerializeField] private float triggerDistance = 3.2f;
    [Tooltip("멈춘 뒤 폭발까지 시간")]
    [SerializeField] private float fuseTime = 1.4f;

    [Header("폭발")]
    [SerializeField] private float blastRadius = 3f;
    [SerializeField] private float damage = 25f;
    [SerializeField] private float shakeStrength = 0.35f;

    [Header("모양")]
    [SerializeField] private Color warnColor = new Color(1f, 0.15f, 0.1f);
    [SerializeField] private Color fireColor = new Color(1f, 0.55f, 0.15f);
    [Tooltip("몸이 최대 이 배율까지 부풂")]
    [SerializeField] private float swell = 1.3f;
    [Tooltip("바닥 원 정렬 순서 (캐릭터 아래)")]
    [SerializeField] private int groundOrder = -400;
    [SerializeField] private int fxOrder = 150;

    public bool IsArmed { get; private set; }

    private BossMinion minion;
    private Transform zone;
    private SpriteRenderer zoneRing, zoneBase, zoneGrow;
    private SpriteRenderer glow;
    private SpriteRenderer[] bodyRenderers;
    private Color[] bodyColors;
    private Vector3 visualPos;
    private Vector3 visualScale;

    void Awake() => minion = GetComponent<BossMinion>();

    void OnDestroy() => Cleanup();

    void Update()
    {
        if (IsArmed || minion == null || !minion.IsActive || minion.Player == null) return;
        if (PlayerHealthDead()) return;

        Vector3 target = minion.PlayerCollider != null ? minion.PlayerCollider.bounds.center : minion.Player.position;
        if (Vector2.Distance(minion.BodyCenter, target) <= triggerDistance)
            StartCoroutine(Detonate());
    }

    private bool PlayerHealthDead()
    {
        var h = minion.Player.GetComponent<PlayerHealth>();
        return h != null && h.IsDead;
    }

    private IEnumerator Detonate()
    {
        IsArmed = true;
        minion.MovementLocked = true;
        minion.PlayIdle();

        Vector3 center = minion.BodyCenter;
        BuildWarning(center);

        float t = 0f;
        float nextSpark = 0f;
        while (t < fuseTime)
        {
            if (minion == null) yield break;
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fuseTime);
            center = minion.BodyCenter;
            UpdateWarning(center, k, t);

            // 불꽃: 점점 자주
            if (t >= nextSpark)
            {
                BossFx.Burst(center, Vector2.up, 2, new Color(fireColor.r, fireColor.g, fireColor.b, 0.7f), 0.35f, 0.05f, 3.5f, 360f, 0.35f, fxOrder);
                nextSpark = t + Mathf.Lerp(0.25f, 0.05f, k);
            }
            yield return null;
        }

        Explode(center);
    }

    // ───────────── 예고 ─────────────

    private void BuildWarning(Vector3 center)
    {
        // 바닥 폭발 범위: 옅은 바탕 + 차오르는 안쪽 + 깜빡이는 테두리
        zone = new GameObject("SelfDestructZone").transform;
        zone.position = center;
        float d = blastRadius * 2f;
        zoneBase = BossFx.CreateSprite("Base", BossFx.DiscSprite, center, d, new Color(warnColor.r, warnColor.g, warnColor.b, 0.12f), groundOrder, zone);
        zoneGrow = BossFx.CreateSprite("Fill", BossFx.DiscSprite, center, 0.01f, new Color(warnColor.r, warnColor.g, warnColor.b, 0.28f), groundOrder + 1, zone);
        zoneRing = BossFx.CreateSprite("Ring", BossFx.RingSprite, center, d, new Color(warnColor.r, warnColor.g, warnColor.b, 0.9f), groundOrder + 2, zone);

        // 몸에서 나는 붉은 빛
        glow = BossFx.CreateSprite("SelfDestructGlow", BossFx.SoftSprite, center, 1f, Color.clear, fxOrder);

        // 몸 그림 (색을 붉게 물들이고, 부풀리고, 떨게 함)
        var vis = minion.Visual;
        if (vis != null)
        {
            visualPos = vis.localPosition;
            visualScale = vis.localScale;
            bodyRenderers = vis.GetComponentsInChildren<SpriteRenderer>();
            bodyColors = new Color[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++) bodyColors[i] = bodyRenderers[i].color;
        }

        SkillFx.Ring(center, new Color(warnColor.r, warnColor.g, warnColor.b, 0.8f), d * 0.2f, d, 0.35f, groundOrder + 3);
    }

    private void UpdateWarning(Vector3 center, float k, float t)
    {
        float d = blastRadius * 2f;
        // 깜빡임: 점점 빨라짐 (3Hz -> 14Hz)
        float freq = Mathf.Lerp(3f, 14f, k * k);
        float blink = 0.5f + 0.5f * Mathf.Sin(t * freq * Mathf.PI * 2f);

        if (zone != null)
        {
            zone.position = center;
            zoneGrow.transform.localScale = Vector3.one * d * Mathf.Max(0.01f, k);
            SetAlpha(zoneRing, Mathf.Lerp(0.45f, 1f, blink));
            SetAlpha(zoneBase, Mathf.Lerp(0.08f, 0.2f, blink));
        }

        if (glow != null)
        {
            glow.transform.position = center;
            float size = Mathf.Lerp(1.2f, 3.2f, k) * (0.85f + 0.3f * blink);
            glow.transform.localScale = Vector3.one * size;
            glow.color = new Color(warnColor.r, warnColor.g * 0.6f, warnColor.b, Mathf.Lerp(0.25f, 0.85f, k) * (0.4f + 0.6f * blink));
        }

        var vis = minion.Visual;
        if (vis != null)
        {
            // 부풀며 떨림 (가로로 조금 더)
            float s = Mathf.Lerp(1f, swell, k * k) * (1f + 0.04f * blink);
            vis.localScale = new Vector3(visualScale.x * s * 1.05f, visualScale.y * s, visualScale.z);
            float shake = Mathf.Lerp(0.01f, 0.08f, k);
            vis.localPosition = visualPos + (Vector3)(Random.insideUnitCircle * shake);
        }
        if (bodyRenderers != null)
        {
            // 붉게 물듦 (깜빡임에 맞춰)
            float tint = Mathf.Lerp(0.15f, 0.7f, k) * blink;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] == null) continue;
                var c = Color.Lerp(bodyColors[i], new Color(1f, 0.2f, 0.15f, bodyColors[i].a), tint);
                bodyRenderers[i].color = c;
            }
        }
    }

    // ───────────── 폭발 ─────────────

    private void Explode(Vector3 center)
    {
        Cleanup();
        float d = blastRadius * 2f;

        // 섬광 + 불덩이 + 충격파
        SkillFx.Flash(center, new Color(1f, 1f, 0.9f, 1f), d * 0.3f, d * 1.1f, 0.18f, fxOrder + 3);
        SkillFx.Flash(center, new Color(fireColor.r, fireColor.g, fireColor.b, 0.95f), d * 0.4f, d * 1.25f, 0.4f, fxOrder + 2);
        SkillFx.Flash(center, new Color(warnColor.r, warnColor.g, warnColor.b, 0.7f), d * 0.5f, d * 1.5f, 0.6f, fxOrder + 1);
        SkillFx.Ring(center, new Color(1f, 0.85f, 0.6f, 0.9f), d * 0.3f, d * 1.3f, 0.35f, fxOrder + 2);
        SkillFx.Ring(center, new Color(warnColor.r, warnColor.g, warnColor.b, 0.6f), d * 0.2f, d * 1.6f, 0.55f, fxOrder + 1);
        // 불꽃, 연기, 파편
        BossFx.Burst(center, Vector2.up, 14, new Color(fireColor.r, fireColor.g, fireColor.b, 0.9f), 1.2f, 0.2f, blastRadius * 3f, 360f, 0.45f, fxOrder + 1);
        BossFx.Burst(center, Vector2.up, 12, new Color(0.25f, 0.22f, 0.22f, 0.55f), 1.4f, 2.6f, blastRadius * 1.2f, 360f, 1.1f, fxOrder);
        SkillFx.Shards(center, new Color(1f, 0.35f, 0.2f, 1f), 16, 0.22f, blastRadius * 4f, 0.6f, fxOrder + 2);
        // 바닥 그을음
        var scorch = BossFx.CreateSprite("Scorch", BossFx.SoftSprite, center, d * 0.9f, new Color(0.1f, 0.05f, 0.05f, 0.45f), groundOrder);
        scorch.gameObject.AddComponent<SkillFxScaleFade>().Init(d * 0.8f, d * 0.95f, 2.5f, 1f, 0f);

        CameraShake.Shake(shakeStrength, 0.3f);

        // 범위 안의 플레이어 피해
        var pc = minion.PlayerCollider;
        var player = minion.Player;
        if (player != null)
        {
            Vector2 closest = pc != null ? pc.ClosestPoint(center) : (Vector2)player.position;
            if (Vector2.Distance(closest, center) <= blastRadius)
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(damage);
            }
        }

        minion.DieWithoutReward();
    }

    private void Cleanup()
    {
        if (zone != null) Destroy(zone.gameObject);
        if (glow != null) Destroy(glow.gameObject);
        zone = null;
        glow = null;
    }

    private static void SetAlpha(SpriteRenderer r, float a)
    {
        if (r == null) return;
        var c = r.color; c.a = a; r.color = c;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, triggerDistance);
        Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, blastRadius);
    }
}

// 간단한 화면 흔들림: 메인 카메라를 잠깐 흔들고 원래 자리로 (카메라가 플레이어를 따라가도 동작하도록 LateUpdate에서 오프셋만 더함)
public class CameraShake : MonoBehaviour
{
    private float strength, time, duration;
    private Vector3 applied;

    public static void Shake(float strength, float duration)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var s = cam.GetComponent<CameraShake>();
        if (s == null) s = cam.gameObject.AddComponent<CameraShake>();
        s.strength = Mathf.Max(s.time < s.duration ? s.strength * (1f - s.time / s.duration) : 0f, strength);
        s.duration = duration;
        s.time = 0f;
    }

    void LateUpdate()
    {
        transform.localPosition -= applied;
        applied = Vector3.zero;
        if (time >= duration) return;
        time += Time.deltaTime;
        float k = 1f - Mathf.Clamp01(time / duration);
        applied = (Vector3)(Random.insideUnitCircle * strength * k);
        transform.localPosition += applied;
    }
}
