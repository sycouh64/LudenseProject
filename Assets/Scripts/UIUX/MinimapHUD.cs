using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// M키로 여닫는 미니맵 (화면 오른쪽 위, 설정 버튼 아래)
//  - 내 위치를 가운데에 두고 주변을 보여줌. 격자가 움직여서 이동 방향을 알 수 있음
//  - 보스 위치를 빨간 점으로 표시. 보스가 멀면 지도가 자동으로 넓어져서 함께 보이게 함
//  - 바닥(경기장) 경계선과 보스까지의 거리도 표시
//  - InputManager.OnMap(M키)에서 Toggle() 호출. 이미지 에셋 없이 코드로 만듦
public class MinimapHUD : MonoBehaviour
{
    public static MinimapHUD Instance { get; private set; }

    [Header("크기 / 위치 (1920x1080 기준 픽셀)")]
    [SerializeField] private float panelSize = 300f;
    [SerializeField] private Vector2 margin = new Vector2(24f, 104f);
    [SerializeField] private int canvasSortingOrder = 58;

    [Header("지도 범위 (월드 단위, 가운데에서 가장자리까지)")]
    [Tooltip("보스가 가까울 때 보여주는 최소 범위")]
    [SerializeField] private float minRange = 22f;
    [Tooltip("보스가 아무리 멀어도 이 이상 넓히지 않음 (넘으면 가장자리에 붙여 표시)")]
    [SerializeField] private float maxRange = 90f;
    [SerializeField] private float gridStep = 10f;

    [Header("색")]
    [SerializeField] private Color panelColor = new Color(0.07f, 0.07f, 0.09f, 0.88f);
    [SerializeField] private Color mapColor = new Color(0.16f, 0.16f, 0.19f, 0.95f);
    [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.07f);
    [SerializeField] private Color borderColor = new Color(1f, 0.85f, 0.4f, 0.75f);
    [SerializeField] private Color bossColor = new Color(1f, 0.2f, 0.16f, 1f);

    private static readonly string[] FontCandidates = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "NanumGothic", "Noto Sans CJK KR" };

    private Canvas canvas;
    private CanvasGroup group;
    private RectTransform panel, view;
    private Text distText;
    private RectTransform playerMark, playerRing, bossMark, bossPulse, bossLabel;
    private Image playerRingImg;
    private readonly List<RectTransform> gridV = new List<RectTransform>();
    private readonly List<RectTransform> gridH = new List<RectTransform>();
    private RectTransform[] fieldEdges = new RectTransform[4];
    private Bounds field;
    private bool hasField;

    private Transform player;
    private Collider2D playerCol;
    private BossScript boss;
    private Collider2D bossCol;
    private PlayerElementManager elements;
    private float nextFind;

    private bool open;
    private float showT;
    private float range;

    private static Sprite roundSprite, dotSprite, ringSprite;

    void Awake() => Instance = this;

    void Start()
    {
        range = minRange;
        var floor = GameObject.Find("FieldFloor");
        if (floor != null && floor.TryGetComponent<Renderer>(out var r)) { field = r.bounds; hasField = true; }
        Build();
        group.alpha = 0f;
        canvas.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    public void Toggle()
    {
        if (GameStartScreen.IsShowing || PlayerDeathScreen.IsShowing || GameMenuHUD.IsPaused) return;
        open = !open;
    }

    void Update()
    {
        if (canvas == null) return;
        float dt = Time.unscaledDeltaTime;
        bool show = open && !GameStartScreen.IsShowing && !PlayerDeathScreen.IsShowing;
        showT = Mathf.MoveTowards(showT, show ? 1f : 0f, dt / 0.15f);
        bool active = showT > 0.001f;
        if (canvas.gameObject.activeSelf != active) canvas.gameObject.SetActive(active);
        if (!active) return;
        group.alpha = showT;
        float e = 1f - (1f - showT) * (1f - showT);
        panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);

        FindTargets();
        if (player == null) return;

        Vector2 me = playerCol != null ? (Vector2)playerCol.bounds.center : (Vector2)player.position;
        bool hasBoss = boss != null && boss.isActiveAndEnabled;
        Vector2 bossPos = hasBoss ? (bossCol != null ? (Vector2)bossCol.bounds.center : (Vector2)boss.transform.position) : me;
        Vector2 toBoss = bossPos - me;

        // 보스가 함께 보이도록 범위를 부드럽게 조절
        float want = Mathf.Clamp(hasBoss ? Mathf.Max(Mathf.Abs(toBoss.x), Mathf.Abs(toBoss.y)) * 1.3f : minRange, minRange, maxRange);
        range = Mathf.Lerp(range, want, 1f - Mathf.Exp(-dt * 3f));

        float half = view.rect.width * 0.5f;
        float scale = half / range; // 픽셀 / 월드 단위

        DrawGrid(me, scale, half);
        DrawField(me, scale, half);

        // 나
        Color ec = ElementColor();
        playerRingImg.color = ec;
        playerRing.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 4f));

        // 보스
        bossMark.gameObject.SetActive(hasBoss);
        if (hasBoss)
        {
            Vector2 p = toBoss * scale;
            float edge = half - 12f;
            bool clamped = Mathf.Abs(p.x) > edge || Mathf.Abs(p.y) > edge;
            if (clamped) p *= edge / Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            bossMark.anchoredPosition = p;
            float k = Mathf.Repeat(Time.unscaledTime * 1.2f, 1f);
            bossPulse.localScale = Vector3.one * Mathf.Lerp(1f, 2.2f, k);
            bossPulse.GetComponent<Image>().color = new Color(bossColor.r, bossColor.g, bossColor.b, 0.6f * (1f - k));
            // 이름표는 지도 밖으로 나가지 않게 아래/위로
            bossLabel.anchoredPosition = new Vector2(0f, p.y > edge - 28f ? -22f : 22f);
            distText.text = $"보스까지 {toBoss.magnitude:0}m";
        }
        else distText.text = "보스 없음";
    }

    private void FindTargets()
    {
        if ((player != null && (boss != null || Time.unscaledTime < nextFind))) return;
        nextFind = Time.unscaledTime + 0.5f;
        if (player == null)
        {
            var ph = FindFirstObjectByType<PlayerHealth>();
            if (ph != null) { player = ph.transform; playerCol = ph.GetComponent<Collider2D>(); }
        }
        if (boss == null)
        {
            boss = FindFirstObjectByType<BossScript>();
            if (boss != null) bossCol = boss.GetComponent<Collider2D>();
        }
        if (elements == null) elements = FindFirstObjectByType<PlayerElementManager>();
    }

    private Color ElementColor()
    {
        if (elements == null) return Color.white;
        switch (elements.playerCurrentElement)
        {
            case PlayerElementManager.PlayerElement.Red: return new Color(1f, 0.32f, 0.28f);
            case PlayerElementManager.PlayerElement.Green: return new Color(0.35f, 0.95f, 0.35f);
            case PlayerElementManager.PlayerElement.Blue: return new Color(0.35f, 0.65f, 1f);
        }
        return Color.white;
    }

    // 월드 격자 (내가 움직이면 반대로 흘러감)
    private void DrawGrid(Vector2 me, float scale, float half)
    {
        float step = gridStep;
        while (step * scale < 18f) step *= 2f; // 너무 촘촘하면 간격을 넓힘
        int need = Mathf.CeilToInt(half * 2f / (step * scale)) + 2;
        EnsureLines(gridV, need, true);
        EnsureLines(gridH, need, false);

        float startX = Mathf.Floor((me.x - half / scale) / step) * step;
        float startY = Mathf.Floor((me.y - half / scale) / step) * step;
        for (int i = 0; i < gridV.Count; i++)
        {
            bool on = i < need;
            gridV[i].gameObject.SetActive(on);
            if (on) gridV[i].anchoredPosition = new Vector2((startX + i * step - me.x) * scale, 0f);
        }
        for (int i = 0; i < gridH.Count; i++)
        {
            bool on = i < need;
            gridH[i].gameObject.SetActive(on);
            if (on) gridH[i].anchoredPosition = new Vector2(0f, (startY + i * step - me.y) * scale);
        }
    }

    private void EnsureLines(List<RectTransform> list, int count, bool vertical)
    {
        while (list.Count < count)
        {
            var l = MakeImage(vertical ? "GridV" : "GridH", view, null, gridColor).rectTransform;
            l.SetSiblingIndex(0);
            if (vertical) { l.anchorMin = new Vector2(0.5f, 0f); l.anchorMax = new Vector2(0.5f, 1f); l.sizeDelta = new Vector2(1.5f, 0f); }
            else { l.anchorMin = new Vector2(0f, 0.5f); l.anchorMax = new Vector2(1f, 0.5f); l.sizeDelta = new Vector2(0f, 1.5f); }
            list.Add(l);
        }
    }

    // 경기장 경계선
    private void DrawField(Vector2 me, float scale, float half)
    {
        if (!hasField) return;
        float l = (field.min.x - me.x) * scale, r = (field.max.x - me.x) * scale;
        float b = (field.min.y - me.y) * scale, t = (field.max.y - me.y) * scale;
        const float w = 3f;
        Place(fieldEdges[0], new Vector2((l + r) * 0.5f, t), new Vector2(r - l + w, w));
        Place(fieldEdges[1], new Vector2((l + r) * 0.5f, b), new Vector2(r - l + w, w));
        Place(fieldEdges[2], new Vector2(l, (b + t) * 0.5f), new Vector2(w, t - b + w));
        Place(fieldEdges[3], new Vector2(r, (b + t) * 0.5f), new Vector2(w, t - b + w));
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // ───────────── UI 만들기 ─────────────

    private void Build()
    {
        var font = PickFont();
        var go = new GameObject("MinimapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        panel = MakeImage("Minimap", go.transform, RoundSprite, panelColor).rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = new Vector2(-margin.x, -margin.y);
        panel.sizeDelta = new Vector2(panelSize, panelSize + 62f);

        var title = MakeText("Title", panel, font, "지도", 20, FontStyle.Bold, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleLeft);
        Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(120f, 30f));
        var hint = MakeText("Hint", panel, font, "M 닫기", 15, FontStyle.Normal, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleRight);
        Anchor(hint.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -6f), new Vector2(120f, 30f), new Vector2(1f, 1f));

        // 지도 영역 (밖으로 나간 선·점은 잘림)
        float inner = panelSize - 20f;
        var viewImg = MakeImage("View", panel, RoundSprite, mapColor);
        view = viewImg.rectTransform;
        Anchor(view, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(inner, inner), new Vector2(0.5f, 1f));
        view.gameObject.AddComponent<RectMask2D>();

        for (int i = 0; i < 4; i++)
        {
            fieldEdges[i] = MakeImage("FieldEdge", view, null, borderColor).rectTransform;
            fieldEdges[i].anchorMin = fieldEdges[i].anchorMax = new Vector2(0.5f, 0.5f);
            if (!hasField) fieldEdges[i].gameObject.SetActive(false);
        }

        // 보스 표시
        bossMark = new GameObject("Boss", typeof(RectTransform)).GetComponent<RectTransform>();
        bossMark.SetParent(view, false);
        bossMark.sizeDelta = new Vector2(20f, 20f);
        bossPulse = MakeImage("Pulse", bossMark, RingSprite, bossColor).rectTransform;
        bossPulse.sizeDelta = new Vector2(20f, 20f);
        var bd = MakeImage("Dot", bossMark, DotSprite, bossColor);
        bd.rectTransform.sizeDelta = new Vector2(18f, 18f);
        AddOutline(bd.gameObject);
        var bl = MakeText("Label", bossMark, font, "보스", 15, FontStyle.Bold, bossColor, TextAnchor.MiddleCenter);
        bossLabel = bl.rectTransform;
        bossLabel.sizeDelta = new Vector2(60f, 22f);
        AddOutline(bl.gameObject);

        // 나 (가운데 고정)
        playerMark = new GameObject("Player", typeof(RectTransform)).GetComponent<RectTransform>();
        playerMark.SetParent(view, false);
        playerMark.sizeDelta = new Vector2(16f, 16f);
        var pr = MakeImage("Ring", playerMark, RingSprite, Color.white);
        playerRing = pr.rectTransform;
        playerRing.sizeDelta = new Vector2(24f, 24f);
        playerRingImg = pr;
        var pd = MakeImage("Dot", playerMark, DotSprite, Color.white);
        pd.rectTransform.sizeDelta = new Vector2(12f, 12f);
        AddOutline(pd.gameObject);
        var pl = MakeText("Label", playerMark, font, "나", 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        pl.rectTransform.sizeDelta = new Vector2(40f, 20f);
        pl.rectTransform.anchoredPosition = new Vector2(0f, -19f);
        AddOutline(pl.gameObject);

        distText = MakeText("Distance", panel, font, "", 16, FontStyle.Normal, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        Anchor(distText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(panelSize - 20f, 24f), new Vector2(0.5f, 0f));
    }

    private static void AddOutline(GameObject go)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.8f);
        o.effectDistance = new Vector2(1.2f, -1.2f);
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    private static Text MakeText(string name, Transform parent, Font font, string text, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private static Font PickFont()
    {
        var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
        foreach (var name in FontCandidates)
            if (installed.Contains(name)) return Font.CreateDynamicFontFromOSFont(name, 32);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static Sprite RoundSprite
    {
        get
        {
            if (roundSprite != null) return roundSprite;
            const int s = 64, r = 18;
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

    private static Sprite DotSprite => dotSprite != null ? dotSprite : (dotSprite = Circle(64, 0f));
    private static Sprite RingSprite => ringSprite != null ? ringSprite : (ringSprite = Circle(64, 0.7f));

    private static Sprite Circle(int s, float inner)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float r = s * 0.5f - 1f, ri = r * inner;
        var c = new Vector2(s * 0.5f, s * 0.5f);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (inner > 0f) a *= Mathf.Clamp01(d - ri + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }
}
