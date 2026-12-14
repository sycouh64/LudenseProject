using UnityEngine;
using UnityEngine.UI;

// 보스가 화면 밖에 있을 때 화면 가장자리에 빨간 화살표로 보스 방향을 표시
//  - 보스 오브젝트에 붙이면 자체 UI 캔버스와 화살표 이미지를 코드로 만듦 (이미지 에셋 불필요)
//  - 화살표는 화면 중심 -> 보스 방향의 직선이 화면 가장자리(여백 안쪽)와 만나는 곳에 위치, 보스를 가리키도록 회전
//  - 두근거리듯 커졌다 작아지고, 보스 쪽으로 살짝 들썩임. 보스가 화면에 들어오면 사라짐
public class BossOffscreenIndicator : MonoBehaviour
{
    [Header("표시")]
    [SerializeField] private Color arrowColor = new Color(1f, 0.15f, 0.12f, 1f);
    [Tooltip("화살표 크기 (1920x1080 기준 픽셀)")]
    [SerializeField] private float arrowSize = 72f;
    [Tooltip("화면 좌우 가장자리에서 떨어지는 거리 (1920x1080 기준 픽셀)")]
    [SerializeField] private float edgePadding = 70f;
    [Tooltip("위쪽 여백 (보스 체력바를 가리지 않도록)")]
    [SerializeField] private float topPadding = 160f;
    [Tooltip("아래쪽 여백 (플레이어 HUD를 가리지 않도록)")]
    [SerializeField] private float bottomPadding = 210f;
    [Tooltip("보스 몸통이 화면 가장자리에서 이만큼(월드 단위) 안으로 들어와야 화면 안으로 판정")]
    [SerializeField] private float onScreenMargin = 0.5f;
    [SerializeField] private float pulseSpeed = 6f;
    [SerializeField] private int canvasSortingOrder = 60;

    private Camera cam;
    private Collider2D bodyCollider;
    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform arrow;
    private Image arrowImage;
    private Image arrowGlow;
    private float visible; // 0~1 (나타남/사라짐 페이드)

    private static Sprite arrowSprite;
    private static Sprite glowSprite;

    void Start()
    {
        bodyCollider = GetComponent<Collider2D>();
        BuildUI();
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void OnDisable()
    {
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (canvas != null) canvas.gameObject.SetActive(true);
    }

    private void BuildUI()
    {
        var go = new GameObject("BossOffscreenIndicator", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = go.GetComponent<RectTransform>();

        var root = new GameObject("Arrow", typeof(RectTransform));
        arrow = root.GetComponent<RectTransform>();
        arrow.SetParent(canvasRect, false);
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
        arrow.sizeDelta = new Vector2(arrowSize, arrowSize);

        // 뒤에 퍼지는 빛
        arrowGlow = CreateImage("Glow", GlowSprite, arrow, arrowSize * 1.9f);
        // 화살표 본체
        arrowImage = CreateImage("Head", ArrowSprite, arrow, arrowSize);

        SetAlpha(0f);
    }

    private static Image CreateImage(string name, Sprite sprite, RectTransform parent, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    void LateUpdate()
    {
        if (canvas == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector3 bossPos = bodyCollider != null ? bodyCollider.bounds.center : transform.position;
        bool offscreen = !IsOnScreen(bossPos);

        visible = Mathf.MoveTowards(visible, offscreen ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        arrow.gameObject.SetActive(visible > 0.001f);
        if (visible <= 0.001f) return;

        // 화면 중심 기준 보스 방향 (캔버스 좌표)
        Vector3 vp = cam.WorldToViewportPoint(bossPos);
        Vector2 size = canvasRect.rect.size;
        Vector2 dir = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;

        // 여백 안쪽 사각형 가장자리와 만나는 점 (위/아래 여백이 달라서 사각형 중심이 화면 중심과 다를 수 있음)
        float left = -size.x * 0.5f + edgePadding, right = size.x * 0.5f - edgePadding;
        float bottom = -size.y * 0.5f + bottomPadding, top = size.y * 0.5f - topPadding;
        float sx = dir.x > 0f ? right / dir.x : dir.x < 0f ? left / dir.x : float.MaxValue;
        float sy = dir.y > 0f ? top / dir.y : dir.y < 0f ? bottom / dir.y : float.MaxValue;
        Vector2 pos = dir * Mathf.Min(Mathf.Min(sx, sy), 1f);

        // 보스 쪽으로 살짝 들썩이며 두근거림
        float t = Time.unscaledTime * pulseSpeed;
        Vector2 n = dir.normalized;
        pos += n * Mathf.Sin(t) * 8f;
        float pulse = 1f + 0.12f * Mathf.Sin(t);

        arrow.anchoredPosition = pos;
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg);
        arrow.localScale = Vector3.one * pulse * Mathf.Lerp(0.6f, 1f, visible);
        SetAlpha(visible, 0.35f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t)));
    }

    private bool IsOnScreen(Vector3 worldPos)
    {
        if (cam.orthographic)
        {
            float h = cam.orthographicSize - onScreenMargin;
            float w = cam.orthographicSize * cam.aspect - onScreenMargin;
            Vector3 c = cam.transform.position;
            return Mathf.Abs(worldPos.x - c.x) <= w && Mathf.Abs(worldPos.y - c.y) <= h;
        }
        Vector3 v = cam.WorldToViewportPoint(worldPos);
        return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
    }

    private void SetAlpha(float a, float glowA = 0.5f)
    {
        if (arrowImage != null) arrowImage.color = new Color(arrowColor.r, arrowColor.g, arrowColor.b, arrowColor.a * a);
        if (arrowGlow != null) arrowGlow.color = new Color(arrowColor.r, arrowColor.g, arrowColor.b, glowA * a);
    }

    // 오른쪽을 가리키는 화살표 (흰 채움 + 진한 테두리, 색은 Image.color로 입힘)
    private static Sprite ArrowSprite
    {
        get
        {
            if (arrowSprite != null) return arrowSprite;
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            // 화살촉 삼각형 (뒤쪽이 살짝 파인 모양) 꼭짓점
            Vector2 tip = new Vector2(0.95f, 0.5f), top = new Vector2(0.12f, 0.92f), bottom = new Vector2(0.12f, 0.08f), notch = new Vector2(0.34f, 0.5f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                // 화살촉 = 삼각형(tip, top, bottom)에서 삼각형(notch, top, bottom) 바깥 부분
                float d = Mathf.Min(SignedDist(p, tip, top, bottom), -SignedDist(p, notch, top, bottom));
                float aa = 1.5f / s;
                float alpha = Mathf.Clamp01(d / aa + 0.5f);
                Color c = d < 0.045f ? new Color(0.35f, 0.02f, 0.02f) : Color.white; // 테두리는 어둡게
                // 가운데 밝은 줄
                if (d >= 0.045f && Mathf.Abs(p.y - 0.5f) < 0.06f && p.x > 0.4f) c = new Color(1f, 0.8f, 0.8f);
                c.a = alpha;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            arrowSprite.name = "BossArrow";
            return arrowSprite;
        }
    }

    private static Sprite GlowSprite
    {
        get
        {
            if (glowSprite != null) return glowSprite;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                px[y * s + x] = new Color(1f, 1f, 1f, a * a);
            }
            tex.SetPixels(px);
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            glowSprite.name = "BossArrowGlow";
            return glowSprite;
        }
    }

    // 삼각형 안쪽이면 양수 (가장자리까지 거리), 바깥이면 음수
    private static float SignedDist(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = EdgeDist(p, a, b, c), d2 = EdgeDist(p, b, c, a), d3 = EdgeDist(p, c, a, b);
        return Mathf.Min(d1, Mathf.Min(d2, d3));
    }

    // 변 ab 기준, c가 있는 쪽으로의 거리
    private static float EdgeDist(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e = b - a;
        Vector2 n = new Vector2(-e.y, e.x).normalized;
        if (Vector2.Dot(c - a, n) < 0f) n = -n;
        return Vector2.Dot(p - a, n);
    }
}
