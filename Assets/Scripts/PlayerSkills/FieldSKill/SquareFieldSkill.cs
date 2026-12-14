using UnityEngine;

// 네모난 반투명 장판 공용 (불바다/독무/블리자드)
//  - 기존 가로로 긴 스프라이트 대신 반투명 네모 + 진한 테두리로 표시, 판정 콜라이더도 네모에 맞춤
//  - 장판 안에서 주기적으로 SpawnParticle() 호출 (자식 클래스가 색/모양 결정)
//  - 피해/디버프 판정은 ElementFieldSkill 그대로
public abstract class SquareFieldSkill : ElementFieldSkill
{
    [Header("장판 모양")]
    [Tooltip("장판 한 변 길이 (월드 단위)")]
    [SerializeField] protected float size = 5f;
    [SerializeField] protected Color fillColor = new Color(1f, 1f, 1f, 0.3f);
    [SerializeField] protected Color borderColor = new Color(1f, 1f, 1f, 0.75f);
    [SerializeField] protected float borderWidth = 0.12f;
    [Tooltip("장판 안 입자 생성 간격 (최소~최대)")]
    [SerializeField] protected Vector2 particleInterval = new Vector2(0.06f, 0.14f);

    protected SpriteRenderer fill;
    private SpriteRenderer[] borders;
    protected float age;
    private float particleTimer;

    private const float FadeIn = 0.2f;
    private const float FadeOut = 0.4f;

    protected int FxOrder => fill != null ? fill.sortingOrder + 2 : 0;

    protected override void Awake()
    {
        base.Awake();

        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        if (anim != null) anim.enabled = false;

        float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        float local = size / scale;

        fill = BossFx.CreateSprite("FieldFill", BossFx.SquareSprite, transform.position, 1f, fillColor, 0, transform);
        fill.transform.localPosition = Vector3.zero;
        fill.transform.localScale = new Vector3(local, local, 1f);

        float w = borderWidth / scale;
        borders = new SpriteRenderer[4];
        for (int i = 0; i < 4; i++)
        {
            var b = BossFx.CreateSprite("FieldBorder", BossFx.SquareSprite, transform.position, 1f, borderColor, 1, transform);
            bool horizontal = i < 2;
            float sign = i % 2 == 0 ? 1f : -1f;
            b.transform.localPosition = horizontal ? new Vector3(0f, sign * (local - w) * 0.5f, 0f) : new Vector3(sign * (local - w) * 0.5f, 0f, 0f);
            b.transform.localScale = horizontal ? new Vector3(local, w, 1f) : new Vector3(w, local, 1f);
            borders[i] = b;
        }

        var box = GetComponent<BoxCollider2D>();
        if (box != null)
        {
            box.offset = Vector2.zero;
            box.size = new Vector2(local, local);
        }

        SetAlpha(0f);
    }

    protected virtual void Start()
    {
        // 생성 직후 SkillExecutor가 정렬 순서를 한꺼번에 지정하므로, 테두리가 안쪽보다 위에 오도록 다시 맞춤
        foreach (var b in borders) b.sortingOrder = fill.sortingOrder + 1;
        OnSpawn();
    }

    protected virtual void Update()
    {
        age += Time.deltaTime;
        float a = Mathf.Clamp01(age / FadeIn);
        float remain = skillDestroyTime - age;
        if (remain < FadeOut) a *= Mathf.Clamp01(remain / FadeOut);

        float flicker = 0.85f + 0.1f * Mathf.Sin(age * 7f) + 0.05f * Mathf.Sin(age * 19f);
        SetAlpha(a, flicker);

        if (remain > FadeOut)
        {
            particleTimer -= Time.deltaTime;
            if (particleTimer <= 0f)
            {
                particleTimer = Random.Range(particleInterval.x, particleInterval.y);
                SpawnParticle(RandomPointInside());
            }
        }
    }

    protected Vector3 RandomPointInside(float margin = 0.45f)
    {
        return transform.position + new Vector3(Random.Range(-margin, margin) * size, Random.Range(-margin, margin) * size, 0f);
    }

    // 깔리는 순간 한 번 (테두리가 퍼지는 파동)
    protected virtual void OnSpawn()
    {
        SkillFx.Ring(transform.position, new Color(borderColor.r, borderColor.g, borderColor.b, 0.6f), size * 0.6f, size * 1.5f, 0.45f, FxOrder);
    }

    protected abstract void SpawnParticle(Vector3 pos);

    private void SetAlpha(float a, float flicker = 1f)
    {
        if (fill == null) return;
        fill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * a * flicker);
        foreach (var b in borders)
            b.color = new Color(borderColor.r, borderColor.g, borderColor.b, borderColor.a * a);
    }
}
