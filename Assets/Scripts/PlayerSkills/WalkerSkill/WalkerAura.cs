using UnityEngine;

// 걸음 스킬이 켜져 있는 동안 플레이어 발밑에 깔리는 이펙트
//  - 발밑의 납작한 빛 (일렁임) + 테두리 + 발밑에서 피어오르는 불씨 연기
//  - 플레이어(좌우반전 스케일)와 상관없이 월드 좌표로 따라다님
public class WalkerAura : MonoBehaviour
{
    public enum Style { Fire, Nature, Frost }

    private Transform target;
    private SpriteRenderer targetRenderer;
    private Color color;
    private Style style;
    private SpriteRenderer glow;
    private SpriteRenderer ring;
    private float emberTimer;
    private float age;
    private bool closing;
    private float closeTime;

    private const float Width = 2.2f;     // 발밑 빛의 가로 길이
    private const float Flatten = 0.38f;  // 세로 비율 (탑뷰 바닥에 깔린 느낌)
    private const float FadeTime = 0.25f;

    public static WalkerAura Create(Transform target, Color color, int sortingOrder, Style style = Style.Fire)
    {
        var go = new GameObject("WalkerAura");
        var aura = go.AddComponent<WalkerAura>();
        aura.target = target;
        aura.targetRenderer = target.GetComponentInChildren<SpriteRenderer>();
        aura.color = color;
        aura.style = style;

        aura.glow = BossFx.CreateSprite("Glow", BossFx.SoftSprite, go.transform.position, 1f,
                                        new Color(color.r, color.g, color.b, 0f), sortingOrder, go.transform);
        aura.ring = BossFx.CreateSprite("Ring", BossFx.RingSprite, go.transform.position, 1f,
                                        new Color(color.r, color.g, color.b, 0f), sortingOrder, go.transform);
        aura.LateUpdate();
        // 켜지는 순간 발밑에서 퍼지는 파동
        SkillFx.Ring(aura.transform.position, new Color(color.r, color.g, color.b, 0.8f), Width * 0.5f, Width * 2f, 0.4f, sortingOrder + 1, Flatten);
        return aura;
    }

    // 사라지면서 제거
    public void Close()
    {
        if (closing) return;
        closing = true;
        closeTime = 0f;
    }

    private Vector3 Feet
    {
        get
        {
            if (targetRenderer != null)
            {
                var b = targetRenderer.bounds;
                return new Vector3(b.center.x, b.min.y + b.size.y * 0.08f, 0f);
            }
            return target.position;
        }
    }

    void LateUpdate()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        age += Time.deltaTime;
        float appear = Mathf.Clamp01(age / FadeTime);
        if (closing)
        {
            closeTime += Time.deltaTime;
            appear *= 1f - Mathf.Clamp01(closeTime / FadeTime);
            if (closeTime >= FadeTime)
            {
                Destroy(gameObject);
                return;
            }
        }

        transform.position = Feet;

        // 일렁이는 발밑 빛
        float pulse = 1f + 0.07f * Mathf.Sin(age * 9f) + 0.04f * Mathf.Sin(age * 23f);
        glow.transform.localScale = new Vector3(Width * 1.5f * pulse, Width * 1.5f * Flatten * pulse, 1f);
        glow.color = new Color(color.r, color.g, color.b, 0.6f * appear);

        // 천천히 도는 테두리 (납작하게)
        float ringPulse = 1f + 0.05f * Mathf.Sin(age * 6f + 1f);
        ring.transform.localScale = new Vector3(Width * ringPulse, Width * Flatten * ringPulse, 1f);
        ring.color = new Color(color.r, color.g * 1.3f, color.b, 0.55f * appear);

        // 발밑에서 피어오르는 불씨 연기
        if (!closing)
        {
            emberTimer -= Time.deltaTime;
            if (emberTimer <= 0f)
            {
                emberTimer = Random.Range(0.05f, 0.11f);
                Vector3 p = transform.position + new Vector3(Random.Range(-Width * 0.4f, Width * 0.4f), Random.Range(-0.15f, 0.1f), 0f);
                SpawnParticle(p);
            }
        }
    }

    private void SpawnParticle(Vector3 p)
    {
        int order = glow.sortingOrder + 3;
        switch (style)
        {
            case Style.Fire:
            {
                // 불씨 연기가 피어오름
                Color c = Random.value < 0.35f ? new Color(1f, 0.65f, 0.2f, 0.6f) : new Color(color.r, color.g, color.b, 0.55f);
                BossFx.Burst(p, Vector2.up, 1, c, Random.Range(0.18f, 0.32f), Random.Range(0.45f, 0.75f),
                             Random.Range(1.5f, 2.6f), 25f, Random.Range(0.4f, 0.65f), order);
                break;
            }
            case Style.Nature:
            {
                // 나뭇잎 조각이 발밑에서 위로 흩날림
                Color c = Random.value < 0.4f ? new Color(0.75f, 1f, 0.35f, 0.85f) : new Color(color.r, color.g, color.b, 0.8f);
                SkillFx.Shards(p, c, 1, Random.Range(0.14f, 0.22f), Random.Range(1.5f, 2.5f), Random.Range(0.5f, 0.8f), order,
                               Vector2.up, 70f);
                break;
            }
            case Style.Frost:
            {
                // 서리 반짝임 + 차가운 입김
                if (Random.value < 0.5f)
                    SkillFx.Flash(p, new Color(0.85f, 0.95f, 1f, 0.8f), 0.08f, 0.35f, 0.3f, order);
                else
                    BossFx.Burst(p, Vector2.up, 1, new Color(color.r, color.g, color.b, 0.4f), 0.2f, 0.6f,
                                 0.8f, 40f, Random.Range(0.4f, 0.6f), order);
                break;
            }
        }
    }
}
