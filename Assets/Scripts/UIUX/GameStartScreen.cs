using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 게임 시작 화면
//
//  - Play 하면 게임이 멈춘 상태(Time.timeScale = 0)로 시작 화면이 뜬다. 플레이어 입력도 막아 둔다
//  - START 버튼(또는 Enter / Space)을 누르면 화면이 서서히 사라지고 게임이 시작된다
//  - UI는 코드로 만든다 (Canvas 정렬 순서 100, 모든 HUD 위)
//  씬의 아무 오브젝트에 붙이면 된다. 테스트 중에 건너뛰려면 showOnPlay를 끈다
public class GameStartScreen : MonoBehaviour
{
    [Header("동작")]
    [Tooltip("Play 시 시작 화면 표시. 끄면 바로 게임 시작")]
    [SerializeField] private bool showOnPlay = true;
    [SerializeField] private float fadeOutTime = 0.35f;

    [Header("문구")]
    [SerializeField] private string title = "LUDENSE";
    [SerializeField] private string subtitle = "";
    [SerializeField] private string buttonText = "START";
    [SerializeField] private string hintText = "ENTER / SPACE";

    [Header("모양")]
    [Tooltip("비우면 TextMeshPro 기본 폰트 중 Bangers, 없으면 기본 폰트")]
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("시작 화면 배경색. 불투명(알파 1)이라 뒤의 게임 화면이 보이지 않음")]
    [SerializeField] private Color dimColor = new Color(0.06f, 0.06f, 0.08f, 1f);
    [SerializeField] private Color buttonColor = new Color(0.97f, 0.97f, 0.97f, 1f);
    [SerializeField] private Color buttonTextColor = new Color(0.1f, 0.1f, 0.12f, 1f);
    [SerializeField] private Color red = new Color(1f, 0.25f, 0.22f);
    [SerializeField] private Color green = new Color(0.3f, 1f, 0.35f);
    [SerializeField] private Color blue = new Color(0.3f, 0.55f, 1f);

    public static bool IsShowing { get; private set; }

    // 다시 시작(씬 재로드) 때 시작 화면을 건너뛰기 위한 값. 한 번 쓰면 꺼짐
    public static bool SkipOnce;

    private Canvas canvas;
    private CanvasGroup group;
    private RectTransform buttonRect, titleRect;
    private Image[] blobs;
    private Image[] stripes;
    private PlayerInput playerInput;
    private bool hovered, starting;
    private float fadeT, prevTimeScale = 1f;

    private static Sprite roundedSprite;

    void Start()
    {
        if (SkipOnce)
        {
            SkipOnce = false;
            return;
        }
        if (!showOnPlay) return;
        Build();
        Show();
    }

    void OnDestroy()
    {
        if (IsShowing) Resume();
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Show()
    {
        IsShowing = true;
        prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        playerInput = FindAnyObjectByType<PlayerInput>();
        if (playerInput != null) playerInput.enabled = false;

        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private void Resume()
    {
        IsShowing = false;
        Time.timeScale = prevTimeScale;
        if (playerInput != null) playerInput.enabled = true;
    }

    // START 버튼
    public void StartGame()
    {
        if (starting || canvas == null) return;
        starting = true;
        group.interactable = false;
        Resume(); // 사라지는 동안 게임은 이미 움직이기 시작
    }

    void Update()
    {
        if (canvas == null) return;
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        if (starting)
        {
            fadeT += dt / Mathf.Max(0.01f, fadeOutTime);
            group.alpha = 1f - fadeT;
            titleRect.localScale = Vector3.one * (1f + fadeT * 0.15f);
            if (fadeT >= 1f) Destroy(canvas.gameObject);
            return;
        }

        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
        {
            StartGame();
            return;
        }

        // 버튼: 숨 쉬듯 살짝 커졌다 작아짐, 마우스를 올리면 더 커짐
        float pulse = 1f + Mathf.Sin(t * 3f) * 0.03f;
        float target = (hovered ? 1.1f : 1f) * pulse;
        buttonRect.localScale = Vector3.Lerp(buttonRect.localScale, Vector3.one * target, 1f - Mathf.Exp(-dt * 14f));

        // 제목 뒤 물감 얼룩이 천천히 떠다님
        for (int i = 0; i < blobs.Length; i++)
        {
            float a = t * 0.5f + i * 2.1f;
            blobs[i].rectTransform.anchoredPosition = BlobBase(i) + new Vector2(Mathf.Cos(a) * 18f, Mathf.Sin(a * 1.3f) * 12f);
            blobs[i].rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(a * 0.8f) * 0.06f);
        }
        // 색 줄이 차례로 반짝임
        for (int i = 0; i < stripes.Length; i++)
        {
            float k = 0.75f + 0.25f * Mathf.Sin(t * 2.5f - i * 0.9f);
            var c = stripes[i].color; c.a = k; stripes[i].color = c;
        }
    }

    private static Vector2 BlobBase(int i) => new Vector2(-190f + i * 190f, 150f + (i == 1 ? 30f : 0f));

    // ───────────── UI 만들기 ─────────────

    private void Build()
    {
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Bangers SDF");
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var go = new GameObject("GameStartScreen", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        group = go.AddComponent<CanvasGroup>();

        var root = (RectTransform)go.transform;

        // 어두운 배경 (뒤의 게임 화면이 비침)
        var dim = MakeImage("Dim", root, null, dimColor);
        Stretch(dim.rectTransform);

        // 제목 뒤 R/G/B 물감 얼룩
        Color[] cols = { red, green, blue };
        blobs = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var b = MakeImage("Blob" + i, root, BossFx.SoftSprite, new Color(cols[i].r, cols[i].g, cols[i].b, 0.45f));
            b.rectTransform.sizeDelta = new Vector2(520f, 520f);
            b.rectTransform.anchoredPosition = BlobBase(i);
            b.raycastTarget = false;
            blobs[i] = b;
        }

        // 제목
        var titleText = MakeText("Title", root, title, 170f, Color.white);
        titleText.outlineWidth = 0.18f;
        titleText.outlineColor = new Color32(20, 20, 26, 255);
        titleText.characterSpacing = 6f;
        titleRect = titleText.rectTransform;
        titleRect.sizeDelta = new Vector2(1600f, 220f);
        titleRect.anchoredPosition = new Vector2(0f, 150f);

        // 제목 아래 R/G/B 색 줄
        stripes = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var s = MakeImage("Stripe" + i, root, RoundedSprite, cols[i]);
            s.type = Image.Type.Sliced;
            s.rectTransform.sizeDelta = new Vector2(150f, 14f);
            s.rectTransform.anchoredPosition = new Vector2(-170f + i * 170f, 40f);
            s.raycastTarget = false;
            stripes[i] = s;
        }

        if (!string.IsNullOrEmpty(subtitle))
        {
            var sub = MakeText("Subtitle", root, subtitle, 40f, new Color(1f, 1f, 1f, 0.85f));
            sub.rectTransform.sizeDelta = new Vector2(1400f, 60f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -10f);
        }

        // START 버튼
        var btnImg = MakeImage("StartButton", root, RoundedSprite, buttonColor);
        btnImg.type = Image.Type.Sliced;
        buttonRect = btnImg.rectTransform;
        buttonRect.sizeDelta = new Vector2(380f, 110f);
        buttonRect.anchoredPosition = new Vector2(0f, -160f);
        var outline = btnImg.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.08f, 0.08f, 0.1f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);

        var btn = btnImg.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.95f, 0.75f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        btn.onClick.AddListener(StartGame);

        var hover = btnImg.gameObject.AddComponent<EventTrigger>();
        AddTrigger(hover, EventTriggerType.PointerEnter, () => hovered = true);
        AddTrigger(hover, EventTriggerType.PointerExit, () => hovered = false);

        var label = MakeText("Label", buttonRect, buttonText, 72f, buttonTextColor);
        label.characterSpacing = 8f;
        Stretch(label.rectTransform);

        // 키 안내
        var hint = MakeText("Hint", root, hintText, 30f, new Color(1f, 1f, 1f, 0.55f));
        hint.characterSpacing = 4f;
        hint.rectTransform.sizeDelta = new Vector2(800f, 50f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, -260f);
    }

    private static void AddTrigger(EventTrigger t, EventTriggerType type, System.Action a)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(_ => a());
        t.triggers.Add(e);
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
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

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    // 모서리가 둥근 사각형 (9-slice)
    private static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite != null) return roundedSprite;
            const int size = 64, radius = 22;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
                }
            tex.SetPixels(px);
            tex.Apply();
            roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                          SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            roundedSprite.name = "RoundedRect";
            return roundedSprite;
        }
    }
}
