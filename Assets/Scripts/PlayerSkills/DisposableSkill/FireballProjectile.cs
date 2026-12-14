using UnityEngine;
using static SkillList;

// 파이어볼: 빨갛게 빛나는 구체가 날아가며 빨간 연기 꼬리를 남김. 적에게 맞으면 붉은 연기가 터짐
public class FireballProjectile : DisposableProjectile
{
    [Header("모양")]
    [SerializeField] private float orbDiameter = 0.8f;
    [SerializeField] private Color orbColor = new Color(1f, 0.22f, 0.12f, 1f);
    [SerializeField] private Color coreColor = new Color(1f, 0.85f, 0.55f, 0.9f);

    [Header("연기")]
    [SerializeField] private Color smokeColor = new Color(0.95f, 0.15f, 0.1f, 0.55f);
    [Tooltip("연기 퍼프 생성 간격")]
    [SerializeField] private float smokeInterval = 0.025f;
    [SerializeField] private int sortingOrder = 150;

    private Transform orb;
    private float smokeTimer;

    void Update()
    {
        transform.Translate(Vector2.right * projectileSpeed * Time.deltaTime); // 지정 방향으로 이동

        // 날아가는 뒤쪽으로 연기 꼬리
        smokeTimer -= Time.deltaTime;
        if (smokeTimer <= 0f)
        {
            smokeTimer = smokeInterval;
            BossFx.Burst(transform.position, -direction, 1, smokeColor, orbDiameter * 0.7f, orbDiameter * 1.6f,
                         2f, 70f, 0.4f, sortingOrder - 2);
        }

        // 구체가 살짝 일렁이게
        if (orb != null)
        {
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 30f);
            orb.localScale = Vector3.one * pulse;
        }
    }

    protected override void OnFire()
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        // 기존 파이어볼 스프라이트 대신 구체로 표시 (콜라이더/이동은 그대로)
        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        if (anim != null) anim.enabled = false;

        // 부모 크기와 상관없이 월드 기준 지름이 orbDiameter가 되도록
        var root = new GameObject("FireOrb").transform;
        root.SetParent(transform, false);
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        root.localScale = Vector3.one;
        orb = root;

        Add(BossFx.SoftSprite, orbDiameter * 2.2f / parentScale, new Color(orbColor.r, orbColor.g, orbColor.b, 0.5f), sortingOrder - 1);
        Add(BossFx.DiscSprite, orbDiameter / parentScale, orbColor, sortingOrder);
        Add(BossFx.SoftSprite, orbDiameter * 0.75f / parentScale, coreColor, sortingOrder + 1);
    }

    private void Add(Sprite sprite, float localDiameter, Color color, int order)
    {
        var sr = BossFx.CreateSprite("Part", sprite, transform.position, 1f, color, order, orb);
        sr.transform.localPosition = Vector3.zero;
        sr.transform.localScale = Vector3.one * localDiameter;
    }

    protected override void OnHit()
    {
        // 맞은 자리에서 붉은 연기가 터짐
        BossFx.Burst(transform.position, Vector2.up, 8, smokeColor, orbDiameter * 0.8f, orbDiameter * 2.6f,
                     5f, 360f, 0.45f, sortingOrder + 2);
        BossFx.Burst(transform.position, Vector2.up, 3, new Color(coreColor.r, coreColor.g, coreColor.b, 0.7f),
                     orbDiameter * 0.6f, orbDiameter * 1.8f, 2f, 360f, 0.25f, sortingOrder + 3);
    }
}
