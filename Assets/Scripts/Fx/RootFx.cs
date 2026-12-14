using System.Collections.Generic;
using UnityEngine;

// 덩굴 속박 이펙트: 묶인 적의 몸을 초록 덩굴 고리가 감싸고, 끝나면 덩굴이 끊어지며 사라짐
//  - 적의 자식이 아닌 별도 오브젝트 (적의 SortingGroup·좌우 반전에 영향받지 않음)
//  - 같은 적이 다시 묶이면 기존 이펙트의 끝나는 시각만 늘림
public class RootFx : MonoBehaviour
{
    static readonly Dictionary<EnemyScript, RootFx> active = new Dictionary<EnemyScript, RootFx>();

    static readonly Color VineDark = new Color(0.12f, 0.32f, 0.08f, 1f);
    static readonly Color VineLight = new Color(0.35f, 0.75f, 0.2f, 1f);
    static readonly Color LeafColor = new Color(0.45f, 0.9f, 0.3f, 1f);
    const int Order = 140; // 적 위, 투사체(150)·HP바보다 아래

    EnemyScript target;
    float endTime;
    float age;
    Collider2D body;
    readonly List<SpriteRenderer> rings = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> leaves = new List<SpriteRenderer>();
    readonly List<float> ringY = new List<float>();
    Vector2 size = Vector2.one;
    bool ending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnLaunch() => active.Clear();

    public static void Attach(EnemyScript enemy, float until)
    {
        if (enemy == null) return;
        if (active.TryGetValue(enemy, out var fx) && fx != null)
        {
            fx.endTime = Mathf.Max(fx.endTime, until);
            return;
        }
        var go = new GameObject("RootFx");
        fx = go.AddComponent<RootFx>();
        fx.target = enemy;
        fx.endTime = until;
        fx.Build();
        active[enemy] = fx;
    }

    void Build()
    {
        body = target.GetComponent<Collider2D>();
        Bounds b = body != null ? body.bounds : new Bounds(target.transform.position, Vector3.one);
        size = new Vector2(Mathf.Max(0.6f, b.size.x), Mathf.Max(0.6f, b.size.y));

        // 아래쪽부터 위로 덩굴 고리 3개 (발목·무릎·허리 느낌)
        float[] ys = { 0.12f, 0.36f, 0.6f };
        for (int i = 0; i < ys.Length; i++)
        {
            var dark = BossFx.CreateSprite("VineRingOut", BossFx.RingSprite, transform.position, 1f, VineDark, Order, transform);
            var light = BossFx.CreateSprite("VineRing", BossFx.RingSprite, transform.position, 1f, VineLight, Order + 1, transform);
            rings.Add(dark); rings.Add(light);
            ringY.Add(ys[i]); ringY.Add(ys[i]);
        }
        // 고리에 붙은 잎
        for (int i = 0; i < 5; i++)
        {
            var leaf = BossFx.CreateSprite("VineLeaf", BossFx.DiscSprite, transform.position, 1f, LeafColor, Order + 2, transform);
            leaves.Add(leaf);
        }
        Follow();
        // 묶이는 순간 흙먼지 + 잎 조각
        Vector3 feet = FeetPos();
        SkillFx.Shards(feet, LeafColor, 8, 0.16f, 5f, 0.4f, Order + 3);
        SkillFx.Ring(feet, VineLight, 0.4f, size.x * 1.6f, 0.3f, Order + 1, 0.45f);
    }

    Vector3 FeetPos()
    {
        if (target == null) return transform.position;
        if (body != null) return new Vector3(body.bounds.center.x, body.bounds.min.y, 0f);
        return target.transform.position;
    }

    void Follow()
    {
        if (target == null) return;
        Bounds b = body != null ? body.bounds : new Bounds(target.transform.position, size);
        transform.position = new Vector3(b.center.x, b.min.y, 0f);
        size = new Vector2(Mathf.Max(0.6f, b.size.x), Mathf.Max(0.6f, b.size.y));
    }

    void Update()
    {
        age += Time.deltaTime;
        bool targetGone = target == null || !target.gameObject.activeInHierarchy;
        if (!ending && (targetGone || Time.time >= endTime || !target.IsRooted))
        {
            ending = true;
            age = 0f;
            if (!targetGone) // 덩굴이 끊어지며 조각이 튐
                SkillFx.Shards(transform.position + Vector3.up * size.y * 0.35f, VineLight, 10, 0.14f, 6f, 0.4f, Order + 3);
        }
        if (!targetGone) Follow();

        // 나타날 때: 아래 고리부터 차례로 조여듦 / 끝날 때: 커지며 흐려짐
        float fade = ending ? 1f - Mathf.Clamp01(age / 0.25f) : 1f;
        for (int i = 0; i < rings.Count; i++)
        {
            float delay = (i / 2) * 0.06f;
            float t = ending ? 1f : Mathf.Clamp01((age - delay) / 0.18f);
            float pop = 1f + (1f - t) * 0.8f + (ending ? (1f - fade) * 0.5f : 0f);
            float squeeze = 1f + Mathf.Sin(Time.time * 6f + i) * 0.03f;
            float w = size.x * 0.95f * pop * squeeze * (i % 2 == 0 ? 1.08f : 1f);
            var sr = rings[i];
            sr.transform.localPosition = new Vector3(0f, size.y * ringY[i], 0f);
            sr.transform.localScale = new Vector3(w, w * 0.38f, 1f);
            Color c = sr.color; c.a = t * fade; sr.color = c;
        }
        for (int i = 0; i < leaves.Count; i++)
        {
            float a = i * 2.4f + 0.6f;
            float ry = ringY[(i % 3) * 2];
            float t = ending ? 1f : Mathf.Clamp01((age - 0.15f - i * 0.03f) / 0.15f);
            var sr = leaves[i];
            sr.transform.localPosition = new Vector3(Mathf.Cos(a) * size.x * 0.5f, size.y * ry + Mathf.Sin(a) * size.x * 0.17f, 0f);
            float s = 0.22f * t;
            sr.transform.localScale = new Vector3(s * 1.5f, s, 1f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            Color c = sr.color; c.a = t * fade; sr.color = c;
        }

        if (ending && fade <= 0f)
        {
            if (target != null && active.TryGetValue(target, out var fx) && fx == this) active.Remove(target);
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        if (target != null && active.TryGetValue(target, out var fx) && fx == this) active.Remove(target);
    }
}
