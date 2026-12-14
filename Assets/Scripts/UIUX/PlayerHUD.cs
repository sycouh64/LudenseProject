using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 화면 하단 플레이어 HUD
//
//  - 체력 바: PlayerHealth의 현재/최대 체력. 피격 시 즉시 줄고 밝은 잔상이 잠시 후 따라 줄어듦 + 흔들림
//             체력이 낮으면(lowHPRatio 이하) 체력 칸이 깜빡이며 경고
//  - 색상 에너지 R / G / B: SkillEnergyManager의 redEnergy / greenEnergy / blueEnergy
//             사용하면 잔상이 따라 줄어들고, 얻으면 칸이 반짝임
//             현재 선택된 색(PlayerElementManager.playerCurrentElement)은 크게 + 테두리가 빛남
//             에너지가 0이면 어둡게
//
// UI 구조는 Tools > UI > Build Player HUD 메뉴(PlayerHUDBuilder)로 생성
public class PlayerHUD : MonoBehaviour
{
    [System.Serializable]
    public class EnergySlot
    {
        public RectTransform root;
        public RectTransform fill;
        public RectTransform trail;
        public Image fillImage;
        public Image glow;        // 선택 시 빛나는 테두리
        public Image flash;       // 획득 시 반짝임
        public TMP_Text valueText;
        public CanvasGroup group;

        [HideInInspector] public float lastValue = -1f; // 지난 프레임 값
        [HideInInspector] public float displayRatio;     // 채움 칸이 그리는 비율
        [HideInInspector] public float trailRatio;
        [HideInInspector] public float trailWait;
        [HideInInspector] public float flashTime;
        [HideInInspector] public float select;        // 0~1 선택 연출
        [HideInInspector] public Color baseColor;
    }

    [Header("대상 (비우면 씬에서 자동 검색)")]
    [SerializeField] private PlayerHealth player;

    [Header("체력 UI")]
    [SerializeField] private RectTransform panel;
    [SerializeField] private RectTransform hpFill;
    [SerializeField] private RectTransform hpTrail;
    [SerializeField] private Image hpFillImage;
    [SerializeField] private TMP_Text hpText;

    [Header("색상 에너지 UI (R, G, B 순)")]
    [SerializeField] private EnergySlot[] energy = new EnergySlot[3];
    [Tooltip("에너지 바가 가득 차는 값")]
    [SerializeField] private float maxEnergy = 100f;

    [Header("연출")]
    [SerializeField] private float trailDelay = 0.4f;
    [SerializeField] private float trailSpeed = 0.8f;      // 초당 줄어드는 비율 (전체 = 1)
    [SerializeField] private float energyFillSpeed = 2.5f; // 초당 따라가는 비율
    [SerializeField] private float hitShakeStrength = 7f;
    [SerializeField] private float hitShakeDuration = 0.18f;
    [Range(0f, 1f)]
    [SerializeField] private float lowHPRatio = 0.3f;
    [SerializeField] private Color lowHPColor = new Color(1f, 0.9f, 0.9f, 1f);
    [SerializeField] private float selectedScale = 1.1f;
    [Range(0f, 1f)]
    [SerializeField] private float unselectedAlpha = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float emptyAlpha = 0.4f;

    private SkillEnergyManager energyManager;
    private PlayerElementManager elementManager;
    private Vector2 panelHomePos;
    private float lastHP = -1f;
    private float hpRatio = 1f;
    private float hpTrailRatio = 1f;
    private float hpTrailWait;
    private float shakeTime;
    private Color hpBaseColor;

    void Awake()
    {
        if (panel != null) panelHomePos = panel.anchoredPosition;
        if (hpFillImage != null) hpBaseColor = hpFillImage.color;
        foreach (var s in energy)
            if (s != null && s.fillImage != null) s.baseColor = s.fillImage.color;
    }

    void Update()
    {
        // 싱글톤 접근자는 없으면 새로 만들어 버리므로 씬에서 찾기만 함
        if (player == null) player = FindAnyObjectByType<PlayerHealth>();
        if (energyManager == null) energyManager = FindFirstObjectByType<SkillEnergyManager>();
        if (elementManager == null) elementManager = FindFirstObjectByType<PlayerElementManager>();

        float dt = Time.unscaledDeltaTime;
        UpdateHP(dt);
        UpdateEnergy(dt);
        UpdateShake(dt);
    }

    // ───────────── 체력 ─────────────

    private void UpdateHP(float dt)
    {
        if (player == null) return;
        float max = Mathf.Max(1f, player.MaxHP);
        float hp = Mathf.Max(0f, player.CurrentHP);

        if (lastHP >= 0f && hp < lastHP)
        {
            hpTrailWait = trailDelay;
            shakeTime = hitShakeDuration;
        }
        lastHP = hp;

        hpRatio = Mathf.Clamp01(hp / max);
        if (hpTrailRatio < hpRatio) hpTrailRatio = hpRatio;
        else if (hpTrailRatio > hpRatio)
        {
            if (hpTrailWait > 0f) hpTrailWait -= dt;
            else hpTrailRatio = Mathf.MoveTowards(hpTrailRatio, hpRatio, trailSpeed * dt);
        }

        SetRatio(hpFill, hpRatio);
        SetRatio(hpTrail, hpTrailRatio);
        if (hpText != null) hpText.text = $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(max)}";

        // 체력이 낮으면 깜빡임
        if (hpFillImage != null)
        {
            if (hpRatio > 0f && hpRatio <= lowHPRatio)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                hpFillImage.color = Color.Lerp(hpBaseColor, lowHPColor, k * 0.6f);
            }
            else hpFillImage.color = hpBaseColor;
        }
    }

    // ───────────── 색상 에너지 ─────────────

    private void UpdateEnergy(float dt)
    {
        if (energy == null) return;
        int selected = elementManager != null ? (int)elementManager.playerCurrentElement - 1 : -1; // Red=0, Green=1, Blue=2

        for (int i = 0; i < energy.Length; i++)
        {
            var s = energy[i];
            if (s == null || s.root == null) continue;

            float value = ReadEnergy(i);
            if (s.lastValue < 0f) { s.lastValue = value; s.displayRatio = s.trailRatio = Ratio(value); }

            // 사용: 잔상 / 획득: 반짝
            if (value < s.lastValue - 0.01f) s.trailWait = trailDelay;
            else if (value > s.lastValue + 0.01f) s.flashTime = 0.35f;
            s.lastValue = value;

            // 줄어들 때는 즉시, 늘어날 때는 차오르듯
            float target = Ratio(value);
            s.displayRatio = target < s.displayRatio ? target : Mathf.MoveTowards(s.displayRatio, target, energyFillSpeed * dt);
            float cur = s.displayRatio;

            if (s.trailRatio < cur) s.trailRatio = cur;
            else if (s.trailRatio > cur)
            {
                if (s.trailWait > 0f) s.trailWait -= dt;
                else s.trailRatio = Mathf.MoveTowards(s.trailRatio, cur, trailSpeed * dt);
            }

            SetRatio(s.fill, cur);
            SetRatio(s.trail, s.trailRatio);
            if (s.valueText != null) s.valueText.text = Mathf.FloorToInt(Mathf.Max(0f, value)).ToString();

            // 획득 반짝임
            if (s.flash != null)
            {
                s.flashTime = Mathf.Max(0f, s.flashTime - dt);
                var fc = s.flash.color;
                fc.a = s.flashTime / 0.35f * 0.7f;
                s.flash.color = fc;
            }

            // 선택 연출
            bool isSel = i == selected;
            s.select = Mathf.MoveTowards(s.select, isSel ? 1f : 0f, dt * 8f);
            float pulse = isSel ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
            s.root.localScale = Vector3.one * Mathf.Lerp(1f, selectedScale, s.select);
            if (s.glow != null)
            {
                var gc = s.baseColor;
                gc.a = s.select * pulse;
                s.glow.color = gc;
            }

            if (s.group != null)
            {
                float alpha = value <= 0f ? emptyAlpha : Mathf.Lerp(unselectedAlpha, 1f, s.select);
                if (selected < 0) alpha = value <= 0f ? emptyAlpha : 1f; // 아무것도 선택 안 했으면 모두 밝게
                s.group.alpha = alpha;
            }
        }
    }

    private float ReadEnergy(int i)
    {
        if (energyManager == null) return 0f;
        switch (i)
        {
            case 0: return energyManager.redEnergy;
            case 1: return energyManager.greenEnergy;
            case 2: return energyManager.blueEnergy;
        }
        return 0f;
    }

    private float Ratio(float v) => maxEnergy > 0f ? Mathf.Clamp01(v / maxEnergy) : 0f;

    // ───────────── 공통 ─────────────

    private void UpdateShake(float dt)
    {
        if (panel == null) return;
        if (shakeTime > 0f)
        {
            shakeTime -= dt;
            float k = Mathf.Clamp01(shakeTime / hitShakeDuration);
            panel.anchoredPosition = panelHomePos + Random.insideUnitCircle * hitShakeStrength * k;
        }
        else panel.anchoredPosition = panelHomePos;
    }

    private static void SetRatio(RectTransform bar, float ratio)
    {
        if (bar == null) return;
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
    }
}
