using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 조작법 안내 + 설정(일시정지) 메뉴
//
//  - 우측 하단: 기본 조작법 안내 패널. H 키나 [접기] 버튼으로 접고 펼 수 있음
//  - 우측 상단: 설정(톱니바퀴) 버튼. 누르거나 Esc를 누르면 일시정지 메뉴가 열림
//      계속하기 / 다시 시작 / 게임 종료
//  - 일시정지 중에는 Time.timeScale = 0, 플레이어 입력을 막음
//  - 시작 화면·사망 화면이 떠 있는 동안은 설정 버튼을 숨김
//  - UI는 코드로 만든다 (Canvas 정렬 순서 50: HUD 위, 시작/사망 화면 아래)
public class GameMenuHUD : MonoBehaviour
{
    [Header("조작법 안내")]
    [Tooltip("시작할 때 조작법 패널을 펼친 상태로 보여줌")]
    [SerializeField] private bool showControlsOnStart = true;

    [Header("모양")]
    [SerializeField] private int sortingOrder = 50;
    [SerializeField] private Color panelColor = new Color(0.07f, 0.07f, 0.09f, 0.78f);
    [SerializeField] private Color keyColor = new Color(0.95f, 0.95f, 0.95f, 1f);
    [SerializeField] private Color keyTextColor = new Color(0.1f, 0.1f, 0.12f, 1f);
    [SerializeField] private Color textColor = new Color(0.93f, 0.93f, 0.93f, 1f);
    [SerializeField] private Color accent = new Color(1f, 0.82f, 0.3f, 1f);

    // 일시정지 메뉴가 열려 있는지
    public static bool IsPaused { get; private set; }

    // 마우스가 설정 버튼/메뉴 위에 있으면 true (그 클릭으로 기본 공격이 나가지 않게)
    public static bool PointerOverMenu
    {
        get
        {
            if (instance == null || Mouse.current == null) return false;
            if (IsPaused) return true;
            Vector2 p = Mouse.current.position.ReadValue();
            return instance.Contains(instance.gearRect, p) || instance.Contains(instance.controlsRect, p) || instance.Contains(instance.collapsedRect, p);
        }
    }

    private static GameMenuHUD instance;

    // (키, 설명)
    private static readonly (string[] keys, string desc)[] Controls =
    {
        (new[] { "W", "A", "S", "D" }, "이동"),
        (new[] { "좌클릭" }, "기본 공격 (마우스 방향)"),
        (new[] { "1", "2", "3", "4" }, "스킬 사용"),
        (new[] { "Tab" }, "색(속성) 바꾸기"),
        (new[] { "F" }, "상호작용"),
        (new[] { "M" }, "지도"),
        (new[] { "Esc" }, "일시 정지 / 설정"),
    };

    private static readonly string[] FontCandidates = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "NanumGothic", "Noto Sans CJK KR" };

    private Font font;
    private Canvas canvas;
    private RectTransform gearRect, controlsRect, collapsedRect, menuPanel;
    private CanvasGroup menuGroup;
    private Image gearImage;
    private bool controlsOpen;
    private bool gearHover;
    private float menuT;
    private float prevTimeScale = 1f;
    private UnityEngine.InputSystem.PlayerInput disabledInput;

    private static Sprite roundSprite, gearSprite;

    void Awake()
    {
        instance = this;
        IsPaused = false;
    }

    void Start()
    {
        font = PickFont();
        Build();
        SetControlsOpen(showControlsOnStart);
        SetMenuVisible(false, true);
    }

    void OnDestroy()
    {
        if (IsPaused) Resume();
        if (instance == this) instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    // ───────────── 일시정지 ─────────────

    public void Pause()
    {
        if (IsPaused || !CanPause) return;
        IsPaused = true;
        prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        PlayerMove.inputVec = Vector2.zero;
        var pi = FindAnyObjectByType<UnityEngine.InputSystem.PlayerInput>();
        if (pi != null && pi.enabled) { pi.enabled = false; disabledInput = pi; }
        EnsureEventSystem();
        SetMenuVisible(true, false);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = prevTimeScale;
        if (disabledInput != null) disabledInput.enabled = true;
        disabledInput = null;
        SetMenuVisible(false, false);
    }

    public void Restart()
    {
        IsPaused = false;
        disabledInput = null;
        PlayerDeathScreen.RestartGame();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 사망 화면에서도 메뉴를 열 수 있음 (다시 시작 / 게임 종료)
    private static bool CanPause => !GameStartScreen.IsShowing;

    // ───────────── 매 프레임 ─────────────

    void Update()
    {
        if (canvas == null) return;
        float dt = Time.unscaledDeltaTime;

        // 시작 화면/사망 화면 동안 설정 버튼 숨김
        bool showGear = CanPause || IsPaused;
        if (gearRect.gameObject.activeSelf != showGear) gearRect.gameObject.SetActive(showGear);
        // 시작 화면·사망 화면 동안 조작법 패널은 숨김
        bool showControls = !PlayerDeathScreen.IsShowing && !GameStartScreen.IsShowing;
        if (controlsRect.gameObject.activeSelf != (showControls && controlsOpen)) controlsRect.gameObject.SetActive(showControls && controlsOpen);
        if (collapsedRect.gameObject.activeSelf != (showControls && !controlsOpen)) collapsedRect.gameObject.SetActive(showControls && !controlsOpen);

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (IsPaused) Resume(); else Pause();
            }
            if (kb.hKey.wasPressedThisFrame && !GameStartScreen.IsShowing) SetControlsOpen(!controlsOpen);
        }

        // 톱니바퀴: 마우스를 올리면 커지고, 메뉴가 열려 있으면 돌아감
        float target = gearHover ? 1.12f : 1f;
        gearRect.localScale = Vector3.Lerp(gearRect.localScale, Vector3.one * target, 1f - Mathf.Exp(-dt * 14f));
        if (IsPaused || gearHover) gearImage.rectTransform.Rotate(0f, 0f, -(IsPaused ? 40f : 90f) * dt);

        // 메뉴 나타나기/사라지기
        float goal = IsPaused ? 1f : 0f;
        menuT = Mathf.MoveTowards(menuT, goal, dt / 0.15f);
        menuGroup.alpha = menuT;
        float e = 1f - (1f - menuT) * (1f - menuT);
        menuPanel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
        bool visible = menuT > 0.001f;
        if (menuGroup.gameObject.activeSelf != visible) menuGroup.gameObject.SetActive(visible);
    }

    private void SetMenuVisible(bool on, bool instant)
    {
        if (menuGroup == null) return;
        menuGroup.interactable = on;
        menuGroup.blocksRaycasts = on;
        if (on) menuGroup.gameObject.SetActive(true);
        if (instant) { menuT = on ? 1f : 0f; menuGroup.alpha = menuT; menuGroup.gameObject.SetActive(on); }
    }

    private void SetControlsOpen(bool open)
    {
        controlsOpen = open;
        if (controlsRect != null) controlsRect.gameObject.SetActive(open);
        if (collapsedRect != null) collapsedRect.gameObject.SetActive(!open);
    }

    private bool Contains(RectTransform r, Vector2 screenPos)
    {
        return r != null && r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, screenPos, null);
    }

    // ───────────── UI 만들기 ─────────────

    private void Build()
    {
        var cgo = new GameObject("GameMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Mathf.Max(sortingOrder, 115); // 사망 화면(110) 위, 시작 화면은 버튼을 숨김
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildControls(cgo.transform);
        BuildGear(cgo.transform);
        BuildMenu(cgo.transform);
        EnsureEventSystem();
    }

    // 우측 하단 조작법 패널
    private void BuildControls(Transform parent)
    {
        const float rowH = 40f, padX = 18f, top = 54f;
        float h = top + Controls.Length * rowH + 14f;
        controlsRect = MakeImage("Controls", parent, RoundSprite, panelColor).rectTransform;
        controlsRect.anchorMin = controlsRect.anchorMax = controlsRect.pivot = new Vector2(1f, 0f);
        controlsRect.anchoredPosition = new Vector2(-24f, 24f);
        controlsRect.sizeDelta = new Vector2(420f, h);

        var title = MakeText("Title", controlsRect, "조작법", 24, FontStyle.Bold, accent, TextAnchor.MiddleLeft);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(padX, -10f), new Vector2(200f, 36f));

        var fold = MakeButton("Fold", controlsRect, "H  접기", 16, new Color(1f, 1f, 1f, 0.12f), textColor, () => SetControlsOpen(false));
        Place(fold, new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(92f, 30f), new Vector2(1f, 1f));

        for (int i = 0; i < Controls.Length; i++)
        {
            float y = -top - i * rowH;
            float x = padX;
            foreach (var k in Controls[i].keys)
            {
                float w = Mathf.Max(32f, 14f + k.Length * (k.Length > 2 ? 12f : 16f));
                if (k == "좌클릭") w = 72f;
                var cap = MakeImage("Key_" + k, controlsRect, RoundSprite, keyColor).rectTransform;
                Place(cap, new Vector2(0f, 1f), new Vector2(x, y - 2f), new Vector2(w, 32f));
                var kt = MakeText("T", cap, k, 17, FontStyle.Bold, keyTextColor, TextAnchor.MiddleCenter);
                Stretch(kt.rectTransform);
                // 키 아래 그림자처럼 보이는 두께
                var sh = cap.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                sh.effectDistance = new Vector2(0f, -3f);
                x += w + 5f;
            }
            var desc = MakeText("Desc", controlsRect, Controls[i].desc, 19, FontStyle.Normal, textColor, TextAnchor.MiddleLeft);
            Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(Mathf.Max(x + 10f, 178f), y - 2f), new Vector2(200f, 32f));
        }

        // 접혔을 때 보이는 작은 버튼
        collapsedRect = MakeButton("ControlsCollapsed", parent, "H  조작법", 18, panelColor, accent, () => SetControlsOpen(true));
        collapsedRect.anchorMin = collapsedRect.anchorMax = collapsedRect.pivot = new Vector2(1f, 0f);
        collapsedRect.anchoredPosition = new Vector2(-24f, 24f);
        collapsedRect.sizeDelta = new Vector2(130f, 40f);
    }

    // 우측 상단 설정 버튼
    private void BuildGear(Transform parent)
    {
        var bg = MakeImage("SettingsButton", parent, RoundSprite, panelColor);
        gearRect = bg.rectTransform;
        gearRect.anchorMin = gearRect.anchorMax = gearRect.pivot = new Vector2(1f, 1f);
        gearRect.anchoredPosition = new Vector2(-24f, -24f);
        gearRect.sizeDelta = new Vector2(64f, 64f);
        var btn = bg.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => { if (IsPaused) Resume(); else Pause(); });
        var trig = bg.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trig, EventTriggerType.PointerEnter, () => gearHover = true);
        AddTrigger(trig, EventTriggerType.PointerExit, () => gearHover = false);

        gearImage = MakeImage("Gear", gearRect, GearSprite, textColor);
        gearImage.raycastTarget = false;
        Stretch(gearImage.rectTransform, 10f);
    }

    // 일시정지 메뉴
    private void BuildMenu(Transform parent)
    {
        var dim = MakeImage("PauseMenu", parent, null, new Color(0f, 0f, 0f, 0.6f));
        Stretch(dim.rectTransform);
        menuGroup = dim.gameObject.AddComponent<CanvasGroup>();
        // 설정 버튼이 메뉴 위에 오도록 (열린 상태에서 다시 눌러 닫기)
        dim.transform.SetSiblingIndex(gearRect.GetSiblingIndex());

        menuPanel = MakeImage("Panel", dim.transform, RoundSprite, new Color(0.1f, 0.1f, 0.12f, 0.96f)).rectTransform;
        menuPanel.anchorMin = menuPanel.anchorMax = menuPanel.pivot = new Vector2(0.5f, 0.5f);
        menuPanel.sizeDelta = new Vector2(460f, 420f);

        // 위쪽 색 줄 (빨강·초록·파랑)
        Color[] cols = { new Color(1f, 0.3f, 0.26f), new Color(0.32f, 0.9f, 0.38f), new Color(0.32f, 0.56f, 1f) };
        for (int i = 0; i < 3; i++)
        {
            var s = MakeImage("Stripe", menuPanel, null, cols[i]).rectTransform;
            s.anchorMin = new Vector2(i / 3f, 1f); s.anchorMax = new Vector2((i + 1) / 3f, 1f);
            s.pivot = new Vector2(0.5f, 1f);
            s.offsetMin = new Vector2(i == 0 ? 22f : 0f, -10f); s.offsetMax = new Vector2(i == 2 ? -22f : 0f, -4f);
        }

        var title = MakeText("Title", menuPanel, "일시 정지", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(400f, 60f), new Vector2(0.5f, 1f));

        float y = -120f;
        void Add(string label, Color c, Color tc, UnityEngine.Events.UnityAction a)
        {
            var b = MakeButton(label, menuPanel, label, 26, c, tc, a, true);
            Place(b, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(320f, 64f), new Vector2(0.5f, 1f));
            y -= 82f;
        }
        Add("계속하기", new Color(0.97f, 0.97f, 0.97f), new Color(0.1f, 0.1f, 0.12f), Resume);
        Add("다시 시작", new Color(1f, 1f, 1f, 0.14f), Color.white, Restart);
        Add("게임 종료", new Color(0.85f, 0.25f, 0.22f, 0.9f), Color.white, QuitGame);

        var hint = MakeText("Hint", menuPanel, "Esc : 계속하기", 16, FontStyle.Normal, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleCenter);
        Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(300f, 28f), new Vector2(0.5f, 0f));
    }

    // ───────────── 보조 ─────────────

    private RectTransform MakeButton(string name, Transform parent, string label, int size, Color bg, Color fg, UnityEngine.Events.UnityAction onClick, bool hoverScale = false)
    {
        var img = MakeImage(name, parent, RoundSprite, bg);
        var btn = img.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.fadeDuration = 0.06f;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        var t = MakeText("Label", img.transform, label, size, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        if (hoverScale)
        {
            var r = img.rectTransform;
            var trig = img.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trig, EventTriggerType.PointerEnter, () => r.localScale = Vector3.one * 1.05f);
            AddTrigger(trig, EventTriggerType.PointerExit, () => r.localScale = Vector3.one);
        }
        return img.rectTransform;
    }

    private static void AddTrigger(EventTrigger t, EventTriggerType type, System.Action a)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(_ => a());
        t.triggers.Add(e);
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null && sprite == roundSprite) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2f; }
        return img;
    }

    private Text MakeText(string name, Transform parent, string text, int size, FontStyle style, Color color, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot ?? new Vector2(0f, 1f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r, float inset = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static Font PickFont()
    {
        var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
        foreach (var name in FontCandidates)
            if (installed.Contains(name)) return Font.CreateDynamicFontFromOSFont(name, 32);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // 모서리가 둥근 사각형 (9-slice)
    private static Sprite RoundSprite
    {
        get
        {
            if (roundSprite != null) return roundSprite;
            const int s = 64, r = 20;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                }
            tex.Apply();
            roundSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return roundSprite;
        }
    }

    // 톱니바퀴 아이콘 (톱니 8개 + 가운데 구멍)
    private static Sprite GearSprite
    {
        get
        {
            if (gearSprite != null) return gearSprite;
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float c = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    // 톱니: 각도에 따라 바깥 반지름이 바뀜 (사다리꼴 모양)
                    float tooth = Mathf.Clamp01((Mathf.Cos(ang * 8f) - 0.1f) * 2.2f);
                    float outer = Mathf.Lerp(44f, 60f, tooth);
                    float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - 18f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            gearSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            return gearSprite;
        }
    }
}
