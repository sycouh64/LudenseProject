using System.Collections;
using TMPro;
using UnityEngine;

// 화면 상단에 크게 표시되는 보스 체력 바
//
//  - 처음에는 숨겨져 있다가, 보스가 피격으로 일어나 움직이기 시작하는 순간(BossAnimManager.onAwakened) 등장
//  - 등장 연출: 위에서 내려오며 페이드 인, 체력이 0에서 현재 값까지 차오름
//  - 피격 시: 체력 칸은 즉시 줄고, 뒤의 밝은 잔상 칸이 잠시 후 따라 줄어듦 + 바가 살짝 흔들림
//  - 보스가 죽으면(오브젝트 파괴/HP 0) 페이드 아웃
//  - 방어막: 체력 칸 위에 반투명 하늘색 칸으로 겹쳐 표시 (보스 최대 체력 기준 비율), 수치는 체력 옆에 표시
//
// UI 구조는 Tools > Boss > Build Boss HP Bar 메뉴(BossHPBarBuilder)로 생성
[RequireComponent(typeof(CanvasGroup))]
public class BossHPBar : MonoBehaviour
{
    [Header("대상 (비우면 씬에서 자동 검색)")]
    [SerializeField] private BossScript boss;
    [SerializeField] private string bossDisplayName = "ANTI COLOR BOT";

    [Header("UI 참조")]
    [SerializeField] private RectTransform panel;     // 등장/흔들림 연출용 전체 묶음
    [SerializeField] private RectTransform fill;      // 현재 체력 칸
    [SerializeField] private RectTransform trail;     // 피격 잔상 칸
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text hpText;

    [Header("연출")]
    [SerializeField] private float appearDuration = 0.5f;
    [SerializeField] private float appearSlideDistance = 60f;
    [SerializeField] private float introFillDuration = 1.0f;
    [SerializeField] private float trailDelay = 0.4f;
    [SerializeField] private float trailSpeed = 0.6f;   // 초당 줄어드는 비율 (전체 = 1)
    [SerializeField] private float hitShakeStrength = 8f;
    [SerializeField] private float hitShakeDuration = 0.15f;
    [SerializeField] private float disappearDuration = 0.6f;

    [Header("방어막")]
    [SerializeField] private Color shieldColor = new Color(0.4f, 0.8f, 1f, 0.72f);
    [SerializeField] private Color shieldEdgeColor = new Color(0.9f, 0.98f, 1f, 0.95f);
    [SerializeField] private string shieldTextColor = "#4FCFFF";

    private CanvasGroup group;
    private BossAnimManager bossAnim;
    private Vector2 panelHomePos;
    private bool shown;
    private bool intro;
    private bool dead;
    private float lastHP = -1f;
    private float displayRatio;   // fill 칸이 그리는 비율
    private float trailRatio;     // trail 칸이 그리는 비율
    private float trailWait;
    private float shakeTime;
    private RectTransform shieldBar;
    private float shieldDisplay;
    private float lastShield;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (panel != null) panelHomePos = panel.anchoredPosition;
        CreateShieldBar();
        HideImmediate();
    }

    void Start()
    {
        if (boss == null) boss = FindAnyObjectByType<BossScript>();
        if (boss == null)
        {
            Debug.LogWarning("[BossHPBar] 씬에서 BossScript를 찾지 못함");
            return;
        }

        bossAnim = boss.GetComponent<BossAnimManager>();
        if (nameText != null) nameText.text = bossDisplayName;

        if (bossAnim != null)
        {
            bossAnim.onAwakened.AddListener(Show);
            // 이미 깨어난 상태로 시작한 경우 (battleStartOnPlay 등)
            if (bossAnim.IsAwake) Show();
        }
        else
        {
            Show();
        }
    }

    void OnDestroy()
    {
        if (bossAnim != null) bossAnim.onAwakened.RemoveListener(Show);
    }

    // ───────────── 표시/숨김 ─────────────

    public void Show()
    {
        if (shown || dead) return;
        shown = true;
        StartCoroutine(AppearRoutine());
    }

    private void HideImmediate()
    {
        shown = false;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        SetRatio(fill, 0f);
        SetRatio(trail, 0f);
    }

    private IEnumerator AppearRoutine()
    {
        intro = true;
        displayRatio = 0f;
        trailRatio = 0f;
        SetRatio(fill, 0f);
        SetRatio(trail, 0f);

        // 위에서 내려오며 페이드 인
        for (float t = 0f; t < appearDuration; t += Time.deltaTime)
        {
            float k = EaseOutCubic(t / appearDuration);
            group.alpha = k;
            SetPanelOffset(new Vector2(0f, appearSlideDistance * (1f - k)));
            yield return null;
        }
        group.alpha = 1f;
        SetPanelOffset(Vector2.zero);

        // 체력이 0 -> 현재 값까지 차오름
        for (float t = 0f; t < introFillDuration; t += Time.deltaTime)
        {
            float target = CurrentRatio();
            displayRatio = target * EaseOutCubic(t / introFillDuration);
            trailRatio = displayRatio;
            ApplyBars();
            yield return null;
        }

        displayRatio = trailRatio = CurrentRatio();
        lastHP = boss != null ? boss.CurrentHP : 0f;
        ApplyBars();
        intro = false;
    }

    private IEnumerator DisappearRoutine()
    {
        // 잔상까지 0으로 줄어든 뒤 페이드 아웃
        yield return new WaitForSeconds(trailDelay);
        float startTrail = trailRatio;
        float startAlpha = group.alpha;
        for (float t = 0f; t < disappearDuration; t += Time.deltaTime)
        {
            float k = t / disappearDuration;
            trailRatio = Mathf.Lerp(startTrail, 0f, Mathf.Min(1f, k * 2f));
            group.alpha = Mathf.Lerp(startAlpha, 0f, k);
            ApplyBars();
            yield return null;
        }
        group.alpha = 0f;
        gameObject.SetActive(false);
    }

    // ───────────── 갱신 ─────────────

    void Update()
    {
        if (!shown || dead) return;

        // 보스 파괴(사망) 감지
        if (boss == null || boss.IsDead)
        {
            dead = true;
            StopAllCoroutines(); // 등장 연출 중이었다면 중단
            intro = false;
            displayRatio = 0f;
            shieldDisplay = 0f;
            UpdateHPText(0f);
            ApplyBars();
            StartCoroutine(DisappearRoutine());
            return;
        }

        if (intro) return;

        float hp = boss.CurrentHP;
        if (!Mathf.Approximately(hp, lastHP))
        {
            if (hp < lastHP)
            {
                trailWait = trailDelay;
                shakeTime = hitShakeDuration;
            }
            else
            {
                trailRatio = CurrentRatio(); // 회복은 잔상 없이 즉시
            }
            lastHP = hp;
            displayRatio = CurrentRatio();
        }

        // 방어막: 깎이면 살짝 흔들림, 칸은 부드럽게 따라감
        float shield = boss.Shield;
        if (shield < lastShield - 0.01f && shakeTime <= 0f) shakeTime = hitShakeDuration * 0.6f;
        lastShield = shield;
        shieldDisplay = Mathf.MoveTowards(shieldDisplay, ShieldRatio(), Time.deltaTime * 1.5f);

        // 잔상: 잠시 대기 후 현재 체력까지 줄어듦
        if (trailRatio > displayRatio)
        {
            if (trailWait > 0f) trailWait -= Time.deltaTime;
            else trailRatio = Mathf.Max(displayRatio, trailRatio - trailSpeed * Time.deltaTime);
        }

        // 피격 흔들림
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float k = Mathf.Clamp01(shakeTime / hitShakeDuration);
            SetPanelOffset(Random.insideUnitCircle * hitShakeStrength * k);
        }
        else
        {
            SetPanelOffset(Vector2.zero);
        }

        ApplyBars();
    }

    private void ApplyBars()
    {
        SetRatio(fill, displayRatio);
        SetRatio(trail, Mathf.Max(trailRatio, displayRatio));
        if (shieldBar != null)
        {
            SetRatio(shieldBar, shieldDisplay);
            shieldBar.gameObject.SetActive(shieldDisplay > 0.0005f);
        }
        UpdateHPText(boss != null ? boss.CurrentHP : 0f);
    }

    private void UpdateHPText(float hp)
    {
        if (hpText == null || boss == null) return;
        string text = $"{Mathf.CeilToInt(Mathf.Max(0f, hp))} / {Mathf.CeilToInt(boss.MaxHP)}";
        float shield = boss.IsDead ? 0f : boss.Shield;
        if (shield > 0f) text = $"<b><color={shieldTextColor}>SHIELD {Mathf.CeilToInt(shield)}</color></b>   " + text;
        hpText.text = text;
    }

    private float CurrentRatio()
    {
        if (boss == null || boss.MaxHP <= 0f) return 0f;
        return Mathf.Clamp01(boss.CurrentHP / boss.MaxHP);
    }

    private float ShieldRatio()
    {
        if (boss == null || boss.MaxHP <= 0f || boss.IsDead) return 0f;
        return Mathf.Clamp01(boss.Shield / boss.MaxHP);
    }

    // 체력 칸(Fill) 바로 위에 방어막 칸을 만듦 (눈금보다는 아래)
    private void CreateShieldBar()
    {
        if (fill == null || fill.parent == null) return;
        var go = new GameObject("Shield", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        shieldBar = go.GetComponent<RectTransform>();
        shieldBar.SetParent(fill.parent, false);
        shieldBar.SetSiblingIndex(fill.GetSiblingIndex() + 1);
        var img = go.GetComponent<UnityEngine.UI.Image>();
        img.color = shieldColor;
        img.raycastTarget = false;

        // 위쪽 밝은 띠 + 오른쪽 끝 하이라이트
        var edge = new GameObject("Edge", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
        edge.SetParent(shieldBar, false);
        edge.anchorMin = new Vector2(0f, 0.78f);
        edge.anchorMax = new Vector2(1f, 1f);
        edge.offsetMin = edge.offsetMax = Vector2.zero;
        var ei = edge.GetComponent<UnityEngine.UI.Image>();
        ei.color = shieldEdgeColor;
        ei.raycastTarget = false;

        var tip = new GameObject("Tip", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
        tip.SetParent(shieldBar, false);
        tip.anchorMin = new Vector2(1f, 0f);
        tip.anchorMax = new Vector2(1f, 1f);
        tip.pivot = new Vector2(1f, 0.5f);
        tip.sizeDelta = new Vector2(4f, 0f);
        tip.anchoredPosition = Vector2.zero;
        var ti = tip.GetComponent<UnityEngine.UI.Image>();
        ti.color = shieldEdgeColor;
        ti.raycastTarget = false;

        SetRatio(shieldBar, 0f);
        go.SetActive(false);
    }

    // 칸 너비를 앵커로 조절 (스프라이트 없이도 동작)
    private static void SetRatio(RectTransform bar, float ratio)
    {
        if (bar == null) return;
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        bar.offsetMin = Vector2.zero;
        bar.offsetMax = Vector2.zero;
    }

    private void SetPanelOffset(Vector2 offset)
    {
        if (panel != null) panel.anchoredPosition = panelHomePos + offset;
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    [ContextMenu("Test/Show")] void TestShow() => Show();
}
