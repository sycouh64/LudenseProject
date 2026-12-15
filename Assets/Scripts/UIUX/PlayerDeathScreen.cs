using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 플레이어 사망 화면
//
//  플레이어가 죽으면 (PlayerHealth.OnPlayerDied)
//   1) 화면 색이 천천히 빠지며 회색으로 변하고 어두워짐 (URP 후처리: 채도 -100, 노출 감소, 비네트)
//   2) 화면 가운데를 가로지르는 어두운 띠가 깔리고
//   3) 그 위로 검붉은 세리프체 "YOU DIED"가 천천히 떠오르며 아주 조금씩 커짐
//   4) 잠시 머문 뒤 글자가 사라지고, 다시 시작 안내가 뜸 (Enter / Space / R -> 씬 다시 불러오기)
//  다른 화면 UI(HUD 등)는 같이 서서히 사라진다.
//  게임은 멈추지 않고 플레이어 조작만 막는다.
//  씬의 아무 오브젝트에 붙이면 된다.
public class PlayerDeathScreen : MonoBehaviour
{
    [Header("문구")]
    [SerializeField] private string deathText = "YOU DIED";
    [SerializeField] private string retryText = "PRESS ENTER OR CLICK TO RETRY";

    [Header("글자")]
    [Tooltip("비우면 설치된 세리프 글꼴(Optimus Princeps / Trajan Pro / Cinzel / Times New Roman 순)을 찾아 씀")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color textColor = new Color(0.55f, 0.07f, 0.06f, 1f);
    [SerializeField] private float fontSize = 150f;
    [SerializeField] private float letterSpacing = 4f;
    [Tooltip("다시 시작 안내 글자 크기")]
    [SerializeField] private float retryFontSize = 60f;

    [Header("띠")]
    [SerializeField] private Color bandColor = new Color(0f, 0f, 0f, 0.85f);
    [SerializeField] private float bandHeight = 230f;

    [Header("화면 색")]
    [Tooltip("채도 (-100이면 완전 회색)")]
    [SerializeField] private float saturation = -100f;
    [SerializeField] private float exposure = -0.6f;
    [SerializeField] private float vignette = 0.45f;

    [Header("타이밍 (초, 실제 시간)")]
    [Tooltip("죽은 뒤 회색이 시작되기까지 (그동안 플레이어가 사라지며 에너지가 하늘로 흩어짐)")]
    [SerializeField] private float startDelay = 1.6f;
    [SerializeField] private float grayTime = 1.8f;
    [SerializeField] private float textFadeIn = 2.2f;
    [SerializeField] private float textHold = 2.6f;
    [SerializeField] private float textFadeOut = 1.4f;
    [Tooltip("죽은 뒤 이 시간이 지나면 연출 중이라도 Enter/Space/R로 바로 다시 시작할 수 있음")]
    [SerializeField] private float minRetryDelay = 1.2f;
    [Tooltip("글자가 처음 크기에서 이만큼 커짐")]
    [SerializeField] private float textGrow = 0.12f;

    public static bool IsShowing { get; private set; }

    private Canvas canvas;
    private Image band;
    private TextMeshProUGUI title, retry;
    private Volume volume;
    private ColorAdjustments colorAdj;
    private Vignette vig;
    private UniversalAdditionalCameraData camData;
    private bool camPostWasOn;
    private bool canRetry;      // 다시 시작 안내가 떠 있음 (마우스 클릭도 받음)
    private bool retrying;
    private float diedAt;
    private readonly System.Collections.Generic.List<CanvasGroup> hudGroups = new System.Collections.Generic.List<CanvasGroup>();

    private static TMP_FontAsset osFont;

    void OnEnable() => PlayerHealth.OnPlayerDied += HandleDied;
    void OnDisable() => PlayerHealth.OnPlayerDied -= HandleDied;

    void OnDestroy()
    {
        IsShowing = false;
        if (camData != null) camData.renderPostProcessing = camPostWasOn;
        if (volume != null) Destroy(volume.gameObject);
        if (colorAdj != null) Destroy(colorAdj);
        if (vig != null) Destroy(vig);
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void HandleDied(PlayerHealth player)
    {
        if (IsShowing) return;
        IsShowing = true;
        diedAt = Time.unscaledTime;
        LockPlayer(player);
        StartCoroutine(Sequence());
    }

    // 플레이어 조작 막기 (게임은 계속 진행)
    private static void LockPlayer(PlayerHealth player)
    {
        var input = player.GetComponent<PlayerInput>();
        if (input != null) input.enabled = false;
        PlayerMove.inputVec = Vector2.zero;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private IEnumerator Sequence()
    {
        BuildGray();
        CollectHUD();
        BuildUI();

        yield return Wait(startDelay);

        // 1) 회색으로
        StartCoroutine(Tween(grayTime, k =>
        {
            float e = Smooth(k);
            if (volume != null) volume.weight = e;
            foreach (var g in hudGroups) if (g != null) g.alpha = 1f - e;
        }));

        // 2) 띠
        yield return Tween(1.0f, k => SetAlpha(band, bandColor.a * Smooth(k)));

        // 3) YOU DIED: 천천히 떠오르며 조금씩 커짐 (사라질 때까지 계속)
        float total = textFadeIn + textHold + textFadeOut;
        StartCoroutine(Tween(total, k =>
            title.rectTransform.localScale = Vector3.one * (1f + textGrow * Mathf.Sin(k * Mathf.PI * 0.5f))));
        yield return Tween(textFadeIn, k => SetAlpha(title, Smooth(k)));
        // 글자가 다 떠오르면 바로 다시 시작 안내 (예전엔 글자가 사라진 뒤에야 받아서 한참 동안 입력이 안 먹었음)
        canRetry = true;
        StartCoroutine(BlinkRetry());
        yield return Wait(textHold);

        // 4) 글자와 띠가 사라지고 다시 시작 안내
        yield return Tween(textFadeOut, k =>
        {
            SetAlpha(title, 1f - Smooth(k));
            SetAlpha(band, bandColor.a * (1f - Smooth(k) * 0.6f));
        });
    }

    private IEnumerator BlinkRetry()
    {
        float t = 0f;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(retry, Mathf.Clamp01(t / 0.8f) * (0.55f + 0.3f * Mathf.Sin(t * 2.2f)));
            yield return null;
        }
    }

    void Update()
    {
        if (!IsShowing || retrying || GameMenuHUD.IsPaused) return;
        if (!canRetry && Time.unscaledTime - diedAt < minRetryDelay) return;
        var kb = Keyboard.current;
        bool key = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame);
        // 마우스 클릭은 안내가 뜬 뒤에만 (죽는 순간 공격하던 클릭으로 바로 넘어가지 않게)
        bool click = canRetry && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !GameMenuHUD.PointerOverMenu;
        if (key || click) Retry();
    }

    // 씬 다시 불러오기 (시작 화면은 건너뜀)
    //  플레이어와 스킬/에너지 관리자들은 DontDestroyOnLoad라 씬을 다시 불러와도 남아 있고,
    //  새 씬의 플레이어는 중복으로 판단돼 지워진다. 그래서 남아 있는 것들을 지금 씬으로 옮겨 함께 사라지게 한다.
    public void Retry()
    {
        if (retrying) return;
        retrying = true;
        canRetry = false;
        RestartGame();
    }

    // 게임 처음부터 다시 시작 (사망 화면 / 설정 메뉴의 다시 시작에서 사용)
    public static void RestartGame()
    {
        Time.timeScale = 1f;
        PlayerMove.inputVec = Vector2.zero;
        PlayerStats.modifiers.Clear(); // 걸음 스킬 등 버프가 static 목록에 남아 다음 판으로 넘어가던 문제

        // 남아 있는 플레이어(카메라 포함)와 관리자들을 지금 씬으로 옮겨, 씬을 다시 불러올 때 함께 사라지게 함.
        //  예전에는 여기서 바로 DestroyImmediate 했는데, 설정 메뉴 버튼처럼 프레임 도중에 호출되면
        //  새 씬이 불러와지기 전 같은 프레임에서 다른 스크립트가 관리자(Instance)를 찾다가 없으니 새로 만들어 버렸고,
        //  그 때문에 새 씬의 플레이어가 '중복'으로 판단돼 지워져 카메라도 없어졌음 (No cameras rendering).
        var active = SceneManager.GetActiveScene();
        var persistent = new System.Collections.Generic.HashSet<GameObject>();
        void Collect<T>() where T : Component
        {
            foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var root = c.transform.root.gameObject;
                if (root.scene.name == "DontDestroyOnLoad") persistent.Add(root);
            }
        }
        Collect<PlayerHealth>();
        Collect<SkillExecutor>();
        Collect<SkillArbiter>();
        Collect<SkillSlotAllocater>();
        Collect<SkillEnergyManager>();
        Collect<PlayerStats>();
        Collect<PlayerElementManager>();
        foreach (var go in persistent) SceneManager.MoveGameObjectToScene(go, active);

        GameStartScreen.SkipOnce = true;
        SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
    }

    // ───────────── 회색 화면 (URP 후처리) ─────────────

    private void BuildGray()
    {
        var cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out camData))
        {
            camPostWasOn = camData.renderPostProcessing;
            camData.renderPostProcessing = true;
        }

        var go = new GameObject("DeathGrayVolume");
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1000f;
        volume.weight = 0f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile = profile;

        colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.saturation.Override(saturation);
        colorAdj.postExposure.Override(exposure);
        colorAdj.contrast.Override(10f);

        vig = profile.Add<Vignette>(true);
        vig.intensity.Override(vignette);
        vig.smoothness.Override(0.5f);
        vig.color.Override(Color.black);
    }

    // 화면에 겹쳐 그려지는 다른 UI(HUD, 보스 체력바 등)를 모아 둠
    private void CollectHUD()
    {
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace || !c.gameObject.activeInHierarchy) continue;
            if (c.GetComponentInParent<GameMenuHUD>() != null) continue; // 설정 버튼은 사망 화면에서도 보이게
            var g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            hudGroups.Add(g);
        }
    }

    // ───────────── UI ─────────────

    private void BuildUI()
    {
        if (font == null) font = FindSerifFont();

        var go = new GameObject("PlayerDeathScreen", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)go.transform;

        // 가운데 가로 띠: 위아래 끝은 부드럽게 흐려짐
        band = new GameObject("Band", typeof(RectTransform)).AddComponent<Image>();
        band.transform.SetParent(root, false);
        band.sprite = BandSprite;
        band.color = new Color(bandColor.r, bandColor.g, bandColor.b, 0f);
        band.raycastTarget = false;
        var br = band.rectTransform;
        br.anchorMin = new Vector2(0f, 0.5f);
        br.anchorMax = new Vector2(1f, 0.5f);
        br.sizeDelta = new Vector2(0f, bandHeight);
        br.anchoredPosition = new Vector2(0f, -10f);

        title = MakeText("YouDied", root, deathText, fontSize, textColor);
        title.characterSpacing = letterSpacing;
        title.rectTransform.sizeDelta = new Vector2(1800f, 260f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -10f);
        SetAlpha(title, 0f);

        retry = MakeText("Retry", root, retryText, retryFontSize, new Color(0.85f, 0.82f, 0.75f, 1f));
        retry.characterSpacing = 8f;
        retry.rectTransform.sizeDelta = new Vector2(1800f, retryFontSize * 1.6f);
        retry.rectTransform.anchoredPosition = new Vector2(0f, -170f);
        SetAlpha(retry, 0f);
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    // 설치된 세리프 글꼴로 TMP 폰트를 즉석에서 만듦
    private static TMP_FontAsset FindSerifFont()
    {
        if (osFont != null) return osFont;
        string[] families = { "Optimus Princeps", "OptimusPrinceps", "Trajan Pro", "Cinzel", "Times New Roman" };
        var installed = new System.Collections.Generic.HashSet<string>(Font.GetOSInstalledFontNames());
        foreach (var f in families)
        {
            if (!installed.Contains(f)) continue;
            try
            {
                osFont = TMP_FontAsset.CreateFontAsset(f, "Regular", 90);
                if (osFont != null) return osFont;
            }
            catch { }
        }
        return TMP_Settings.defaultFontAsset;
    }

    // 세로로 가운데가 진하고 위아래가 흐려지는 띠
    private static Sprite bandSprite;
    private static Sprite BandSprite
    {
        get
        {
            if (bandSprite != null) return bandSprite;
            const int h = 64;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float d = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f; // 0(가운데) ~ 1(끝)
                tex.SetPixel(0, y, new Color(1f, 1f, 1f, 1f - Smooth(Mathf.InverseLerp(0.55f, 1f, d))));
            }
            tex.Apply();
            bandSprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f));
            return bandSprite;
        }
    }

    // ───────────── 도우미 ─────────────

    private static float Smooth(float k) => k * k * (3f - 2f * k);

    private static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null;
    }

    private static IEnumerator Tween(float duration, System.Action<float> step)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            step(Mathf.Clamp01(t / duration));
            yield return null;
        }
        step(1f);
    }

    private static void SetAlpha(Graphic g, float a)
    {
        var c = g.color;
        c.a = a;
        g.color = c;
    }
}
