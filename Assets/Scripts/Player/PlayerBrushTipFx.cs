using UnityEngine;

// 플레이어 머리카락(붓 모양) 끝에 현재 스킬 속성 색 이펙트를 띄움
//
//  - 현재 속성: PlayerElementManager.playerCurrentElement (TAB으로 바꾸는 R/G/B)
//  - 은은하게 숨 쉬는 빛 + 밝은 심지 + 위로 흩날리는 물감 불티 + 가끔 떨어지는 물감 방울
//  - 속성을 바꾸면 그 색으로 번쩍이며 바뀜. 속성이 없으면(None) 서서히 꺼짐
//  - 붓 끝 위치는 PSB 원본 픽셀 좌표(tipPixel)로 지정하고, 몸통 뼈(bone_1)를 따라 달리기 흔들림/기울기에 맞춰 움직임
//    (Pixels Per Unit을 바꿔도 자동으로 맞음)
//  Player 오브젝트에 붙인다. 캐릭터는 자식 PlayerVisual(player.psb)
public class PlayerBrushTipFx : MonoBehaviour
{
    [Header("붓 끝 위치")]
    [Tooltip("player.psb 원본에서 붓 끝의 픽셀 좌표 (PSB 원점 기준)")]
    [SerializeField] private Vector2 tipPixel = new Vector2(118f, 1674f);
    [SerializeField] private string visualName = "PlayerVisual";
    [SerializeField] private string headBoneName = "bone_1";
    [SerializeField] private string headSpriteName = "레이어 4";

    [Header("색")]
    [SerializeField] private Color redColor = new Color(1f, 0.22f, 0.18f, 1f);
    [SerializeField] private Color greenColor = new Color(0.3f, 1f, 0.35f, 1f);
    [SerializeField] private Color blueColor = new Color(0.25f, 0.6f, 1f, 1f);
    [Tooltip("색이 바뀌는 데 걸리는 시간")]
    [SerializeField] private float colorBlendTime = 0.15f;

    [Header("빛")]
    [SerializeField] private float glowSize = 0.9f;
    [SerializeField] private float coreSize = 0.28f;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private int sortingOrder = 7; // 플레이어(SortingGroup 6)보다 앞

    [Header("불티 / 물감 방울")]
    [SerializeField] private float sparkInterval = 0.07f;
    [SerializeField] private float sparkSize = 0.14f;
    [SerializeField] private float dripInterval = 0.55f;
    [SerializeField] private float dripSize = 0.09f;

    private Transform visual;
    private Transform headBone;
    private Vector3 tipInBone;
    private Transform root;
    private SpriteRenderer glow, glowOuter, core;

    // 플레이어 앞뒤 정렬이 바뀔 때(보스 뒤로 지나갈 때) BossDepthSort가 바꿈. 항상 플레이어 바로 앞
    public int SortingOrder
    {
        get => sortingOrder;
        set
        {
            sortingOrder = value;
            if (glowOuter != null) glowOuter.sortingOrder = value;
            if (glow != null) glow.sortingOrder = value;
            if (core != null) core.sortingOrder = value + 1;
        }
    }
    private PlayerElementManager.PlayerElement shownElement = PlayerElementManager.PlayerElement.None;
    private Color color, targetColor;
    private float alpha, sparkTimer, dripTimer;

    void Start()
    {
        visual = transform.Find(visualName);
        headBone = visual != null ? visual.Find(headBoneName) : null;
        if (visual == null || headBone == null)
        {
            Debug.LogWarning($"[PlayerBrushTipFx] {visualName}/{headBoneName}를 찾지 못함");
            enabled = false;
            return;
        }

        // 픽셀 좌표 -> PSB 로컬 좌표 (머리 스프라이트의 Pixels Per Unit 사용) -> 머리 뼈 기준 좌표
        float ppu = 100f;
        var head = visual.Find(headSpriteName);
        var headSr = head != null ? head.GetComponent<SpriteRenderer>() : null;
        if (headSr != null && headSr.sprite != null) ppu = headSr.sprite.pixelsPerUnit;
        Vector3 tipWorld = visual.TransformPoint(tipPixel / ppu);
        tipInBone = headBone.InverseTransformPoint(tipWorld);

        root = new GameObject("BrushTipFx").transform;
        root.position = tipWorld; // 자식(빛)을 붓 끝 기준 (0,0)에 두고 root만 따라 움직임
        glowOuter = BossFx.CreateSprite("GlowOuter", BossFx.SoftSprite, tipWorld, glowSize * 1.8f, Color.clear, sortingOrder, root);
        glow = BossFx.CreateSprite("Glow", BossFx.SoftSprite, tipWorld, glowSize, Color.clear, sortingOrder, root);
        core = BossFx.CreateSprite("Core", BossFx.SoftSprite, tipWorld, coreSize, Color.clear, sortingOrder + 1, root);
    }

    void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    void OnDisable()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (root != null) root.gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        if (headBone == null || root == null) return;
        Vector3 tip = headBone.TransformPoint(tipInBone);
        root.position = tip;

        // 현재 속성 색으로 전환
        var mgr = PlayerElementManager.PlayerElementManager_Instance;
        var element = mgr != null ? mgr.playerCurrentElement : PlayerElementManager.PlayerElement.None;
        if (element != shownElement)
        {
            bool wasOff = shownElement == PlayerElementManager.PlayerElement.None;
            shownElement = element;
            if (element != PlayerElementManager.PlayerElement.None)
            {
                targetColor = ColorOf(element);
                if (wasOff) color = targetColor;
                SkillFx.Flash(tip, targetColor, glowSize * 0.4f, glowSize * 1.6f, 0.25f, sortingOrder + 1);
                BossFx.Burst(tip, Vector2.up, 7, Fade(targetColor, 0.9f), sparkSize * 1.3f, 0.02f, 2.2f, 360f, 0.35f, sortingOrder + 1);
            }
        }

        bool on = shownElement != PlayerElementManager.PlayerElement.None;
        alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, Time.deltaTime * 4f);
        color = Color.Lerp(color, targetColor, colorBlendTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / colorBlendTime * 3f) : 1f);

        // 숨 쉬는 빛
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
        glowOuter.color = Fade(color, (0.35f + 0.15f * pulse) * alpha);
        glowOuter.transform.localScale = Vector3.one * glowSize * (1.7f + 0.25f * pulse);
        glow.color = Fade(color, (0.85f + 0.15f * pulse) * alpha);
        glow.transform.localScale = Vector3.one * glowSize * (0.9f + 0.2f * pulse);
        core.color = Fade(Color.Lerp(color, Color.white, 0.45f), alpha);
        core.transform.localScale = Vector3.one * coreSize * (0.9f + 0.2f * pulse);

        if (alpha <= 0.01f) return;

        // 위로 흩날리는 불티
        sparkTimer -= Time.deltaTime;
        if (sparkTimer <= 0f)
        {
            sparkTimer = sparkInterval * Random.Range(0.7f, 1.3f);
            BossFx.Burst(tip + (Vector3)(Random.insideUnitCircle * coreSize * 0.5f), Vector2.up, 1,
                         Fade(Color.Lerp(color, Color.white, 0.25f), 0.85f * alpha), sparkSize, 0.01f, 1.4f, 70f, 0.5f, sortingOrder);
        }

        // 붓 끝에서 떨어지는 물감 방울
        dripTimer -= Time.deltaTime;
        if (dripTimer <= 0f)
        {
            dripTimer = dripInterval * Random.Range(0.7f, 1.4f);
            var drop = BossFx.CreateSprite("PaintDrip", BossFx.DiscSprite, tip, dripSize, Fade(color, alpha), sortingOrder);
            drop.gameObject.AddComponent<PaintDrip>().Init(dripSize, 0.55f);
        }
    }

    private Color ColorOf(PlayerElementManager.PlayerElement e)
    {
        switch (e)
        {
            case PlayerElementManager.PlayerElement.Red: return redColor;
            case PlayerElementManager.PlayerElement.Green: return greenColor;
            case PlayerElementManager.PlayerElement.Blue: return blueColor;
            default: return Color.white;
        }
    }

    private static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

    // 붓 끝에서 똑 떨어지는 물감 방울: 살짝 늘어났다가 떨어지며 작아지고 사라짐
    private class PaintDrip : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float size, life, t, vy;
        private Color baseColor;

        public void Init(float size, float life)
        {
            this.size = size;
            this.life = life;
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr.color;
            vy = -0.2f;
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            if (k >= 1f) { Destroy(gameObject); return; }
            vy -= 9f * Time.deltaTime;
            transform.position += new Vector3(0f, vy * Time.deltaTime, 0f);
            float stretch = 1f + Mathf.Min(1f, -vy * 0.35f);
            transform.localScale = new Vector3(size * (1f - 0.4f * k), size * stretch * (1f - 0.3f * k), 1f);
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - k * k));
        }
    }
}
