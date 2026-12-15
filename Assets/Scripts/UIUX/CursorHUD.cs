using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 잘 보이는 마우스 포인터 (조준선)
//  - 게임 중에는 시스템 커서를 숨기고, 현재 색(빨강/초록/파랑)으로 칠한 조준선을 마우스 위치에 그림
//  - 검은 테두리가 있어 밝은 바닥/어두운 보스 위 어디서나 잘 보임
//  - 좌클릭하면 살짝 움츠러들고 물결이 퍼짐
//  - 시작 화면·사망 화면·일시정지 메뉴, 메뉴 버튼 위에서는 원래 커서로 돌아감
//  - 게임 중에는 마우스가 게임 창 밖(다른 모니터 등)으로 나가지 않게 가둠. 일시정지 메뉴에서만 풀림
//  - 이미지 에셋 없이 코드로 만듦
public class CursorHUD : MonoBehaviour
{
    [Tooltip("조준선 크기 (1920x1080 기준 픽셀)")]
    [SerializeField] private float size = 52f;
    [Tooltip("색이 없을 때(None) 조준선 색")]
    [SerializeField] private Color neutralColor = Color.white;
    [SerializeField] private Color outlineColor = new Color(0f, 0f, 0f, 0.85f);
    [Tooltip("바깥 눈금이 도는 속도 (도/초)")]
    [SerializeField] private float spinSpeed = 40f;
    [SerializeField] private int canvasSortingOrder = 300;

    private Canvas canvas;
    private RectTransform canvasRect, root, ticks, ripple;
    private Image ring, dot, rippleImg;
    private Image[] tickImgs;
    private PlayerElementManager elements;
    private float nextFind;
    private float punch;      // 클릭 시 1 -> 0 으로 줄어듦
    private float rippleT = 1f;
    private bool customShown;
    private Color current = Color.white;

    private static Sprite ringSprite, dotSprite;

    void Start() => Build();

    void OnDisable()
    {
        ShowSystemCursor(true);
        Cursor.lockState = CursorLockMode.None;
    }

    // 다른 창에 갔다가 돌아오면 다시 가둠
    void OnApplicationFocus(bool focus)
    {
        if (focus) UpdateConfine();
    }

    // 마우스를 게임 창 안에 가둠 (여러 모니터에서 커서가 다른 화면으로 넘어가 클릭이 빠지던 문제)
    //  일시정지 메뉴가 열려 있을 때와 창이 포커스를 잃었을 때는 풀어 줌
    private void UpdateConfine()
    {
        var want = Application.isFocused && !GameMenuHUD.IsPaused ? CursorLockMode.Confined : CursorLockMode.None;
        if (Cursor.lockState != want) Cursor.lockState = want;
    }

    void OnDestroy()
    {
        ShowSystemCursor(true);
        Cursor.lockState = CursorLockMode.None;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Update()
    {
        if (canvas == null) return;
        UpdateConfine();
        var mouse = Mouse.current;
        Vector2 pos = mouse != null ? mouse.position.ReadValue() : (Vector2)Input.mousePosition;
        bool inside = pos.x >= 0f && pos.y >= 0f && pos.x <= Screen.width && pos.y <= Screen.height;

        // 메뉴·시작/사망 화면에서는 원래 커서 사용
        bool useCustom = inside && Application.isFocused
                         && !GameStartScreen.IsShowing && !PlayerDeathScreen.IsShowing
                         && !GameMenuHUD.IsPaused && !GameMenuHUD.PointerOverMenu;
        if (useCustom != customShown)
        {
            customShown = useCustom;
            root.gameObject.SetActive(useCustom);
            ShowSystemCursor(!useCustom);
        }
        if (!useCustom) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pos, null, out var local);
        root.anchoredPosition = local;

        // 현재 색
        if (elements == null && Time.unscaledTime >= nextFind)
        {
            elements = FindFirstObjectByType<PlayerElementManager>();
            nextFind = Time.unscaledTime + 1f;
        }
        Color target = neutralColor;
        if (elements != null)
        {
            switch (elements.playerCurrentElement)
            {
                case PlayerElementManager.PlayerElement.Red: target = new Color(1f, 0.32f, 0.28f); break;
                case PlayerElementManager.PlayerElement.Green: target = new Color(0.35f, 0.95f, 0.35f); break;
                case PlayerElementManager.PlayerElement.Blue: target = new Color(0.35f, 0.65f, 1f); break;
            }
        }
        float dt = Time.unscaledDeltaTime;
        current = Color.Lerp(current, target, 1f - Mathf.Exp(-dt * 12f));
        ring.color = current;
        foreach (var t in tickImgs) t.color = current;

        // 클릭 반응
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) { punch = 1f; rippleT = 0f; }
        punch = Mathf.MoveTowards(punch, 0f, dt * 6f);
        float s = 1f - 0.22f * punch;
        root.localScale = new Vector3(s, s, 1f);

        ticks.Rotate(0f, 0f, -spinSpeed * dt);

        if (rippleT < 1f)
        {
            rippleT = Mathf.Min(1f, rippleT + dt / 0.35f);
            ripple.gameObject.SetActive(true);
            float k = 1f - (1f - rippleT) * (1f - rippleT);
            ripple.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.7f, k);
            rippleImg.color = new Color(current.r, current.g, current.b, 0.8f * (1f - rippleT));
        }
        else if (ripple.gameObject.activeSelf) ripple.gameObject.SetActive(false);
    }

    private void ShowSystemCursor(bool on)
    {
        Cursor.visible = on;
    }

    // ───────────── UI 만들기 ─────────────

    private void Build()
    {
        var go = new GameObject("CursorCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)go.transform;

        root = new GameObject("Cursor", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvasRect, false);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(size, size);

        ripple = MakeImage("Ripple", root, RingSprite, Color.clear, size).rectTransform;
        rippleImg = ripple.GetComponent<Image>();
        ripple.gameObject.SetActive(false);

        ring = MakeImage("Ring", root, RingSprite, Color.white, size * 0.62f);
        AddOutline(ring.gameObject, 1.6f);

        // 바깥 눈금 4개 (천천히 돎)
        ticks = new GameObject("Ticks", typeof(RectTransform)).GetComponent<RectTransform>();
        ticks.SetParent(root, false);
        ticks.sizeDelta = new Vector2(size, size);
        tickImgs = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            var arm = new GameObject("Arm", typeof(RectTransform)).GetComponent<RectTransform>();
            arm.SetParent(ticks, false);
            arm.localRotation = Quaternion.Euler(0f, 0f, i * 90f + 45f);
            var t = MakeImage("Tick", arm, null, Color.white, 0f);
            var tr = t.rectTransform;
            tr.sizeDelta = new Vector2(3.5f, size * 0.2f);
            tr.anchoredPosition = new Vector2(0f, size * 0.5f - size * 0.1f);
            AddOutline(t.gameObject, 1.4f);
            tickImgs[i] = t;
        }

        dot = MakeImage("Dot", root, DotSprite, Color.white, size * 0.16f);
        AddOutline(dot.gameObject, 1.4f);

        root.gameObject.SetActive(false);
    }

    private void AddOutline(GameObject go, float d)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = outlineColor;
        o.effectDistance = new Vector2(d, -d);
        var o2 = go.AddComponent<Outline>();
        o2.effectColor = outlineColor;
        o2.effectDistance = new Vector2(-d, d);
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, float px)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (px > 0f) img.rectTransform.sizeDelta = new Vector2(px, px);
        return img;
    }

    // 고리 (가운데가 빈 원)
    private static Sprite RingSprite
    {
        get
        {
            if (ringSprite == null) ringSprite = Circle(128, 0.78f);
            return ringSprite;
        }
    }

    private static Sprite DotSprite
    {
        get
        {
            if (dotSprite == null) dotSprite = Circle(64, 0f);
            return dotSprite;
        }
    }

    // inner: 안쪽 빈 반지름 비율 (0이면 꽉 찬 원)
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
