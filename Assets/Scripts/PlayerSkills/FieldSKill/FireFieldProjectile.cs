using UnityEngine;

// 불바다: 조준 지점에 반투명한 네모난 빨간 장판이 깔림
//  - 안쪽은 일렁이는 반투명 빨강, 테두리는 조금 더 진하게
//  - 장판 안에서 작은 불씨 연기가 피어오름
//  - 피해/디버프 판정은 ElementFieldSkill 그대로 (콜라이더를 네모 크기에 맞춤)
public class FireFieldProjectile : ElementFieldSkill
{
    [Header("모양")]
    [Tooltip("장판 한 변 길이 (월드 단위)")]
    [SerializeField] private float size = 5f;
    [SerializeField] private Color fillColor = new Color(1f, 0.12f, 0.08f, 0.3f);
    [SerializeField] private Color borderColor = new Color(1f, 0.25f, 0.12f, 0.75f);
    [SerializeField] private float borderWidth = 0.12f;
    [SerializeField] private Color emberColor = new Color(1f, 0.3f, 0.12f, 0.5f);

    private SpriteRenderer fill;
    private SpriteRenderer[] borders;
    private float age;
    private float emberTimer;

    private const float FadeIn = 0.2f;
    private const float FadeOut = 0.4f;

    protected override void Awake()
    {
        base.Awake();

        // 기존 가로로 긴 불바다 스프라이트 대신 네모 장판으로 표시
        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        if (anim != null) anim.enabled = false;

        float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        float local = size / scale;

        fill = BossFx.CreateSprite("FireFieldFill", BossFx.SquareSprite, transform.position, 1f, fillColor, 0, transform);
        fill.transform.localPosition = Vector3.zero;
        fill.transform.localScale = new Vector3(local, local, 1f);

        // 테두리 4변
        float w = borderWidth / scale;
        borders = new SpriteRenderer[4];
        for (int i = 0; i < 4; i++)
        {
            var b = BossFx.CreateSprite("FireFieldBorder", BossFx.SquareSprite, transform.position, 1f, borderColor, 1, transform);
            bool horizontal = i < 2;
            float sign = i % 2 == 0 ? 1f : -1f;
            b.transform.localPosition = horizontal ? new Vector3(0f, sign * (local - w) * 0.5f, 0f) : new Vector3(sign * (local - w) * 0.5f, 0f, 0f);
            b.transform.localScale = horizontal ? new Vector3(local, w, 1f) : new Vector3(w, local, 1f);
            borders[i] = b;
        }

        // 판정 범위를 네모에 맞춤
        var box = GetComponent<BoxCollider2D>();
        if (box != null)
        {
            box.offset = Vector2.zero;
            box.size = new Vector2(local, local);
        }

        SetAlpha(0f);
    }

    void Start()
    {
        // 생성 직후 SkillExecutor가 정렬 순서를 한꺼번에 지정하므로, 테두리가 안쪽보다 위에 오도록 다시 맞춤
        foreach (var b in borders) b.sortingOrder = fill.sortingOrder + 1;
    }

    void Update()
    {
        age += Time.deltaTime;
        float a = Mathf.Clamp01(age / FadeIn);
        float remain = skillDestroyTime - age;
        if (remain < FadeOut) a *= Mathf.Clamp01(remain / FadeOut);

        // 일렁임
        float flicker = 0.85f + 0.1f * Mathf.Sin(age * 7f) + 0.05f * Mathf.Sin(age * 19f);
        SetAlpha(a, flicker);

        // 장판 안에서 피어오르는 불씨 연기
        if (remain > FadeOut)
        {
            emberTimer -= Time.deltaTime;
            if (emberTimer <= 0f)
            {
                emberTimer = Random.Range(0.06f, 0.14f);
                Vector3 p = transform.position + new Vector3(Random.Range(-0.45f, 0.45f) * size, Random.Range(-0.45f, 0.45f) * size, 0f);
                BossFx.Burst(p, Vector2.up, 1, emberColor, Random.Range(0.25f, 0.45f), Random.Range(0.7f, 1.1f),
                             Random.Range(1f, 2f), 30f, Random.Range(0.4f, 0.7f), fill.sortingOrder + 2);
            }
        }
    }

    private void SetAlpha(float a, float flicker = 1f)
    {
        if (fill == null) return;
        fill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * a * flicker);
        foreach (var b in borders)
            b.color = new Color(borderColor.r, borderColor.g, borderColor.b, borderColor.a * a);
    }
}
