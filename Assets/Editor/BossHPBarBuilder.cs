using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 보스 HP 바 UI를 씬에 생성하는 에디터 스크립트
// 메뉴: Tools > Boss > Build Boss HP Bar  (이미 있으면 지우고 다시 생성)
//
// 구조 (기준 해상도 1920x1080)
//  BossHUDCanvas (Screen Space Overlay)
//   └ BossHPBar (CanvasGroup + BossHPBar)
//      └ Panel (상단 중앙, 1400 x 100)
//         ├ NameText            보스 이름
//         ├ HPText              현재/최대 체력
//         ├ Frame               테두리
//         │  └ Background
//         │     ├ Trail         피격 잔상 (밝은 노랑)
//         │     ├ Fill          현재 체력 (빨강)
//         │     │  └ Gloss      윗부분 하이라이트
//         │     └ Ticks         10% 눈금
//         └ Accent              PaintBot 물감 3색 줄
public static class BossHPBarBuilder
{
    const string CanvasName = "BossHUDCanvas";
    const string OutlineMaterialPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat";

    static readonly Color FrameColor = new Color32(10, 10, 14, 235);
    static readonly Color BackgroundColor = new Color32(36, 28, 34, 255);
    static readonly Color FillColor = new Color32(215, 38, 61, 255);
    static readonly Color TrailColor = new Color32(255, 214, 112, 255);
    static readonly Color GlossColor = new Color(1f, 1f, 1f, 0.18f);
    static readonly Color TickColor = new Color(0f, 0f, 0f, 0.35f);
    static readonly Color[] PaintColors =
    {
        new Color32(229, 45, 45, 255), new Color32(40, 200, 70, 255), new Color32(40, 120, 235, 255)
    };

    [MenuItem("Tools/Boss/Build Boss HP Bar")]
    public static void Build()
    {
        var old = GameObject.Find(CanvasName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Canvas
        var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Build Boss HP Bar");
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Root (전체 화면, 표시/숨김 담당)
        var root = CreateRect("BossHPBar", canvasGo.transform);
        Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();
        var bar = root.gameObject.AddComponent<BossHPBar>();

        // Panel: 상단 중앙
        var panel = CreateRect("Panel", root);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(1400f, 100f);
        panel.anchoredPosition = new Vector2(0f, -28f);

        // 이름 / 체력 텍스트
        var nameText = CreateText("NameText", panel, "PAINT BOT", 36, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
        var nameRect = nameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(0.6f, 1f);
        nameRect.pivot = new Vector2(0f, 1f);
        nameRect.sizeDelta = new Vector2(0f, 46f);
        nameRect.anchoredPosition = new Vector2(8f, 0f);
        nameText.characterSpacing = 6f;

        var hpText = CreateText("HPText", panel, "100 / 100", 24, TextAlignmentOptions.BottomRight, FontStyles.Bold);
        var hpRect = hpText.rectTransform;
        hpRect.anchorMin = new Vector2(0.6f, 1f);
        hpRect.anchorMax = new Vector2(1f, 1f);
        hpRect.pivot = new Vector2(1f, 1f);
        hpRect.sizeDelta = new Vector2(0f, 46f);
        hpRect.anchoredPosition = new Vector2(-8f, -4f);

        // 테두리 + 배경
        var frame = CreateImage("Frame", panel, FrameColor);
        frame.anchorMin = new Vector2(0f, 0f);
        frame.anchorMax = new Vector2(1f, 0f);
        frame.pivot = new Vector2(0.5f, 0f);
        frame.sizeDelta = new Vector2(0f, 46f);
        frame.anchoredPosition = new Vector2(0f, 8f);

        var background = CreateImage("Background", frame, BackgroundColor);
        Stretch(background, 4f);

        // 잔상 -> 체력 순서 (체력 칸이 위에 그려짐)
        var trail = CreateImage("Trail", background, TrailColor);
        var fill = CreateImage("Fill", background, FillColor);
        Stretch(trail);
        Stretch(fill);

        var gloss = CreateImage("Gloss", fill, GlossColor);
        gloss.anchorMin = new Vector2(0f, 0.55f);
        gloss.anchorMax = new Vector2(1f, 1f);
        gloss.offsetMin = gloss.offsetMax = Vector2.zero;

        // 10% 눈금
        var ticks = CreateRect("Ticks", background);
        Stretch(ticks);
        for (int i = 1; i < 10; i++)
        {
            var tick = CreateImage($"Tick{i}", ticks, TickColor);
            tick.anchorMin = new Vector2(i / 10f, 0f);
            tick.anchorMax = new Vector2(i / 10f, 1f);
            tick.pivot = new Vector2(0.5f, 0.5f);
            tick.sizeDelta = new Vector2(3f, 0f);
            tick.anchoredPosition = Vector2.zero;
        }

        // PaintBot 물감 3색 포인트 줄
        var accent = CreateRect("Accent", panel);
        accent.anchorMin = new Vector2(0f, 0f);
        accent.anchorMax = new Vector2(1f, 0f);
        accent.pivot = new Vector2(0.5f, 0f);
        accent.sizeDelta = new Vector2(0f, 5f);
        accent.anchoredPosition = Vector2.zero;
        for (int i = 0; i < PaintColors.Length; i++)
        {
            var seg = CreateImage($"Paint{i}", accent, PaintColors[i]);
            seg.anchorMin = new Vector2(i / 3f, 0f);
            seg.anchorMax = new Vector2((i + 1) / 3f, 1f);
            seg.offsetMin = seg.offsetMax = Vector2.zero;
        }

        // BossHPBar 참조 연결
        var so = new SerializedObject(bar);
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("fill").objectReferenceValue = fill;
        so.FindProperty("trail").objectReferenceValue = trail;
        so.FindProperty("nameText").objectReferenceValue = nameText;
        so.FindProperty("hpText").objectReferenceValue = hpText;
        so.FindProperty("boss").objectReferenceValue = Object.FindAnyObjectByType<BossScript>();
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[BossHPBarBuilder] 보스 HP 바 생성 완료");
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        var rt = CreateRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align, FontStyles style)
    {
        var rt = CreateRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        var outline = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
        if (outline != null) tmp.fontSharedMaterial = outline;
        return tmp;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
