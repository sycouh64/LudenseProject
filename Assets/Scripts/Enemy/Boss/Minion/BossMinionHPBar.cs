using UnityEngine;

// 적 머리 위 체력 바 (스프라이트로 그림, 좌우반전 영향 없음)
// Show()로 나타나기 전까지는 숨김
public class BossMinionHPBar : MonoBehaviour
{
    [SerializeField] private EnemyScript target;
    [SerializeField] private float width = 1.6f;
    [SerializeField] private float height = 0.18f;
    [SerializeField] private float border = 0.04f;
    [SerializeField] private Color fillColor = new Color(0.86f, 0.15f, 0.2f, 1f);
    [SerializeField] private Color trailColor = new Color(1f, 0.85f, 0.45f, 1f);
    [SerializeField] private Color backColor = new Color(0.06f, 0.06f, 0.08f, 0.9f);
    [SerializeField] private int sortingOrder = 150;
    [SerializeField] private float fadeTime = 0.25f;
    [Tooltip("그림 맨 위에서 이만큼 위에 표시 (애니메이션으로 키가 바뀌어도 따라감)")]
    [SerializeField] private float headOffset = 0.3f;
    [SerializeField] private float followSmoothTime = 0.12f;

    private SpriteRenderer back, trail, fill;
    private float shown;      // 0~1 표시 정도
    private float showTarget; // 0 또는 1
    private float trailRatio = 1f;
    private float trailDelay;
    private float lastRatio = 1f;
    private Renderer[] bodyRenderers;
    private float smoothY, smoothVel;
    private bool hasY;

    void Awake()
    {
        if (target == null) target = GetComponentInParent<EnemyScript>();
        back = Create("Back", backColor, sortingOrder);
        trail = Create("Trail", trailColor, sortingOrder + 1);
        fill = Create("Fill", fillColor, sortingOrder + 2);
        back.transform.localScale = new Vector3(width + border * 2f, height + border * 2f, 1f);
        Apply(1f, 1f);
        SetAlpha(0f);

        // 체력 바 자신을 제외한 그림 렌더러
        var list = new System.Collections.Generic.List<Renderer>();
        var root = target != null ? target.transform : transform.parent;
        if (root != null)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(transform)) list.Add(r);
        bodyRenderers = list.ToArray();
    }

    // 그림 범위의 위쪽 가운데 (월드)
    private bool TryGetHeadPoint(out Vector2 point)
    {
        point = default;
        bool found = false;
        Bounds b = default;
        foreach (var r in bodyRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!found) { b = r.bounds; found = true; }
            else b.Encapsulate(r.bounds);
        }
        if (found) point = new Vector2(b.center.x, b.max.y);
        return found;
    }

    public void Show() { showTarget = 1f; }
    public void Hide() { showTarget = 0f; shown = 0f; SetAlpha(0f); }

    void LateUpdate()
    {
        // 부모가 좌우반전돼도 바는 정방향 유지
        var lossy = transform.lossyScale;
        if (lossy.x < 0f) transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, 1f);

        // 머리 위 따라가기 (걷는 동안 높이가 출렁이지 않게 부드럽게)
        if (TryGetHeadPoint(out var head))
        {
            float targetY = head.y + headOffset;
            if (!hasY || shown <= 0f) { smoothY = targetY; smoothVel = 0f; hasY = true; }
            else smoothY = Mathf.SmoothDamp(smoothY, targetY, ref smoothVel, followSmoothTime);
            var root = target != null ? target.transform.position : transform.parent.position;
            transform.position = new Vector3(root.x, smoothY, transform.position.z);
        }

        if (!Mathf.Approximately(shown, showTarget))
        {
            shown = Mathf.MoveTowards(shown, showTarget, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            SetAlpha(shown);
        }

        float ratio = 1f;
        if (target != null && target.MaxHP > 0f) ratio = Mathf.Clamp01(target.CurrentHP / target.MaxHP);
        if (ratio < lastRatio) trailDelay = 0.35f;
        lastRatio = ratio;

        if (trailRatio > ratio)
        {
            trailDelay -= Time.deltaTime;
            if (trailDelay <= 0f) trailRatio = Mathf.MoveTowards(trailRatio, ratio, Time.deltaTime * 1.2f);
        }
        else trailRatio = ratio;

        Apply(ratio, trailRatio);
    }

    private void Apply(float ratio, float trailR)
    {
        Place(fill, ratio);
        Place(trail, trailR);
    }

    // 왼쪽 기준으로 늘어나는 막대
    private void Place(SpriteRenderer sr, float ratio)
    {
        float w = width * ratio;
        sr.transform.localScale = new Vector3(Mathf.Max(0.0001f, w), height, 1f);
        sr.transform.localPosition = new Vector3(-width * 0.5f + w * 0.5f, 0f, 0f);
        sr.enabled = ratio > 0.001f;
    }

    private SpriteRenderer Create(string name, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = BossFx.SquareSprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    private void SetAlpha(float k)
    {
        Tint(back, backColor, k);
        Tint(trail, trailColor, k);
        Tint(fill, fillColor, k);
    }

    private static void Tint(SpriteRenderer sr, Color c, float k)
    {
        if (sr == null) return;
        c.a *= k;
        sr.color = c;
    }
}
