using UnityEngine;

// 플레이어 사망 연출 (PlayerHealth.Die에서 붙임)
//  - 몸에서 빛이 번쩍인 뒤 위로 살짝 늘어나며 서서히 투명해져 사라짐
//  - 사라지는 동안 몸 곳곳에서 빨강/초록/파랑 에너지 구체가 빠져나와 흔들리며 하늘로 날아가 흩어짐
//  - 충돌/물리/붓끝 이펙트를 꺼서 죽은 몸이 밀리거나 맞지 않게 함
public class PlayerDeathDissolve : MonoBehaviour
{
    const float DissolveTime = 1.1f;   // 몸이 사라지는 시간
    const float EmitTime = 1.3f;       // 에너지가 빠져나오는 시간
    const int OrbCount = 34;
    const int SortingOrder = 160;

    private SpriteRenderer[] renderers;
    private float[] baseAlpha;
    private Transform visual;
    private Vector3 visualScale;
    private Bounds body;
    private float age;
    private float emitAcc;
    private int emitted;
    private bool hidden;

    void Start()
    {
        var col = GetComponent<Collider2D>();
        body = col != null ? col.bounds : new Bounds(transform.position, Vector3.one);
        foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }
        var tip = GetComponent<PlayerBrushTipFx>();
        if (tip != null) tip.enabled = false;

        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseAlpha = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseAlpha[i] = renderers[i].color.a;
        // 그림(PlayerVisual)만 늘림. 없으면 늘리지 않음
        var sg = GetComponentInChildren<UnityEngine.Rendering.SortingGroup>();
        visual = sg != null && sg.transform != transform ? sg.transform : null;
        if (visual != null) visualScale = visual.localScale;

        // 터지는 순간: 하얀 번쩍임 + 3색 번쩍임
        Vector3 c0 = body.center;
        SkillFx.Flash(c0, new Color(1f, 1f, 1f, 0.8f), 0.5f, 3.2f, 0.35f, SortingOrder + 1);
        SkillFx.Flash(c0, new Color(1f, 0.25f, 0.22f, 0.35f), 0.8f, 4.2f, 0.5f, SortingOrder);
        SkillFx.Flash(c0, new Color(0.3f, 0.55f, 1f, 0.3f), 0.8f, 5f, 0.6f, SortingOrder);
        for (int i = 0; i < 9; i++) SpawnOrb(true);
    }

    void Update()
    {
        age += Time.deltaTime;

        // 에너지 구체: 처음에 많이, 점점 적게
        if (emitted < OrbCount && age < EmitTime)
        {
            float rate = (OrbCount - 9) / EmitTime * 2f * (1f - age / EmitTime);
            emitAcc += rate * Time.deltaTime;
            while (emitAcc >= 1f && emitted < OrbCount) { emitAcc -= 1f; SpawnOrb(false); }
        }

        if (hidden) { if (age > EmitTime) Destroy(this); return; }

        // 몸: 위로 늘어나며 투명해짐
        float k = Mathf.Clamp01(age / DissolveTime);
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            var c = r.color;
            c.a = baseAlpha[i] * (1f - k * k);
            r.color = c;
        }
        if (visual != null)
            visual.localScale = new Vector3(visualScale.x * (1f - 0.25f * k), visualScale.y * (1f + 0.3f * k), visualScale.z);

        if (k >= 1f)
        {
            hidden = true;
            foreach (var r in renderers) if (r != null) r.enabled = false;
        }
    }

    private void SpawnOrb(bool burst)
    {
        emitted++;
        Color col;
        float pick = Random.value;
        if (pick < 0.3f) col = MinionEnergyOrb.RedColor;
        else if (pick < 0.6f) col = MinionEnergyOrb.GreenColor;
        else if (pick < 0.9f) col = MinionEnergyOrb.BlueColor;
        else col = new Color(1f, 1f, 1f);

        // 몸 안 아무 곳에서 (사라질수록 위쪽에서)
        float up = Mathf.Clamp01(age / DissolveTime);
        Vector3 pos = new Vector3(
            Random.Range(body.min.x, body.max.x),
            Mathf.Lerp(body.min.y, body.max.y, Random.Range(up * 0.6f, 1f)),
            0f);

        float size = Random.Range(0.4f, 0.8f);
        var core = BossFx.CreateSprite("DeathEnergy", BossFx.DiscSprite, pos, size, new Color(col.r, col.g, col.b, 0.85f), SortingOrder);
        BossFx.CreateSprite("Glow", BossFx.SoftSprite, pos, size * 3.5f, new Color(col.r, col.g, col.b, 0.45f), SortingOrder - 1, core.transform)
              .transform.localPosition = Vector3.zero;

        Vector2 v = burst
            ? new Vector2(Random.Range(-6f, 6f), Random.Range(2f, 7f))
            : new Vector2(Random.Range(-2f, 2f), Random.Range(3f, 5f));
        core.gameObject.AddComponent<RisingEnergyOrb>().Init(v, Random.Range(1.6f, 2.4f));
    }
}

// 하늘로 날아가는 에너지 구체: 점점 빨라지며 흔들리고, 작아지며 사라짐
public class RisingEnergyOrb : MonoBehaviour
{
    private Vector2 velocity;
    private float life, age, seed, baseSize;
    private SpriteRenderer sr, glow;
    private float srA, glowA;

    public void Init(Vector2 velocity, float life)
    {
        this.velocity = velocity;
        this.life = life;
        seed = Random.Range(0f, 100f);
        baseSize = transform.localScale.x;
        sr = GetComponent<SpriteRenderer>();
        glow = transform.childCount > 0 ? transform.GetChild(0).GetComponent<SpriteRenderer>() : null;
        srA = sr.color.a;
        glowA = glow != null ? glow.color.a : 0f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        float k = age / life;
        if (k >= 1f) { Destroy(gameObject); return; }

        // 위로 가속, 옆으로는 감속하며 흔들림
        velocity.y += 14f * dt;
        velocity.x *= Mathf.Exp(-2.5f * dt);
        float sway = Mathf.Sin((age + seed) * 7f) * 1.6f;
        transform.position += (Vector3)((velocity + new Vector2(sway, 0f)) * dt);

        // 위로 갈수록 가늘고 길게, 끝으로 갈수록 작아지며 투명해짐
        float stretch = 1f + Mathf.Clamp01(velocity.y / 12f) * 0.8f;
        float s = baseSize * (1f - k * 0.7f);
        transform.localScale = new Vector3(s / Mathf.Sqrt(stretch), s * stretch, 1f);
        float a = Mathf.Clamp01(age / 0.1f) * (1f - k * k);
        SetAlpha(sr, srA * a);
        if (glow != null) SetAlpha(glow, glowA * a);
    }

    private static void SetAlpha(SpriteRenderer r, float a)
    {
        var c = r.color; c.a = a; r.color = c;
    }
}
