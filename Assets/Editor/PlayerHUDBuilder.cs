using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 플레이어 하단 HUD(체력 + R/G/B 색상 에너지)를 씬에 생성하는 에디터 스크립트
// 메뉴: Tools > UI > Build Player HUD  (이미 있으면 지우고 다시 생성)
//
// 구조 (기준 해상도 1920x1080, 하단 중앙)
//  PlayerHUDCanvas (Screen Space Overlay)
//   └ PlayerHUD (PlayerHUD)
//      └ Panel (820 x 150)
//         ├ Plate                  반투명 받침
//         ├ Energy                 색상 에너지 3칸
//         │  └ Red / Green / Blue  (CanvasGroup)
//         │     ├ Glow             선택 시 빛나는 테두리
//         │     ├ Frame
//         │     │  └ Background
//         │     │     ├ Trail      사용 잔상
//         │     │     ├ Fill       현재 에너지
//         │     │     │  └ Gloss
//         │     │     ├ Flash      획득 반짝임
//         │     │     └ Value      숫자
//         │     └ Icon             색 원 + 글자
//         ├ HintText               TAB 안내
//         └ HP
//            ├ Label               "HP"
//            └ Frame
//               └ Background
//                  ├ Trail / Fill(Gloss) / Ticks
//                  └ HPText
public static class PlayerHUDBuilder
{
    const string CanvasName = "PlayerHUDCanvas";
    const string OutlineMaterialPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat";

    static readonly Color PlateColor = new Color(0.03f, 0.03f, 0.05f, 0.55f);
    static readonly Color FrameColor = new Color32(10, 10, 14, 235);
    static readonly Color BackgroundColor = new Color32(36, 28, 34, 255);
    static readonly Color HPFillColor = new Color32(236, 64, 92, 255);
    static readonly Color TrailColor = new Color32(255, 214, 112, 255);
    static readonly Color EnergyTrailColor = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color GlossColor = new Color(1f, 1f, 1f, 0.18f);
    static readonly Color TickColor = new Color(0f, 0f, 0f, 0.35f);

    static readonly string[] EnergyNames = { "Red", "Green", "Blue" };
    static readonly string[] EnergyLetters = { "R", "G", "B" };
    static readonly Color[] EnergyColors =
    {
        new Color32(229, 45, 45, 255), new Color32(40, 200, 70, 255), new Color32(40, 120, 235, 255)
    };

    const float PanelWidth = 820f;
    const float HPHeight = 50f;
    const float EnergyHeight = 40f;
    const float EnergyGap = 26f;

    [MenuItem("Tools/UI/Build Player HUD")]
    public static void Build()
    {
        var old = GameObject.Find(CanvasName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Canvas
        var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Build Player HUD");
        canvasGo.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var root = CreateRect("PlayerHUD", canvasGo.transform);
        Stretch(root);
        var hud = root.gameObject.AddComponent<PlayerHUD>();

        // Panel: 하단 중앙
        var panel = CreateRect("Panel", root);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.sizeDelta = new Vector2(PanelWidth, 150f);
        panel.anchoredPosition = new Vector2(0f, 24f);

        var plate = CreateImage("Plate", panel, PlateColor);
        Stretch(plate, -16f);

        // ── 색상 에너지 ──
        var energyRow = CreateRect("Energy", panel);
        energyRow.anchorMin = new Vector2(0f, 0f);
        energyRow.anchorMax = new Vector2(1f, 0f);
        energyRow.pivot = new Vector2(0.5f, 0f);
        energyRow.sizeDelta = new Vector2(0f, EnergyHeight);
        energyRow.anchoredPosition = new Vector2(0f, HPHeight + 24f);

        float slotWidth = (PanelWidth - EnergyGap * 2f) / 3f;
        var slots = new SerializedSlot[3];
        for (int i = 0; i < 3; i++)
            slots[i] = BuildEnergySlot(energyRow, i, slotWidth);

        var hint = CreateText("HintText", panel, "TAB : SWAP COLOR", 18, TextAlignmentOptions.BottomRight, FontStyles.Bold);
        var hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 1f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.sizeDelta = new Vector2(300f, 26f);
        hintRect.anchoredPosition = new Vector2(0f, -10f);
        hint.color = new Color(1f, 1f, 1f, 0.7f);

        // ── 체력 ──
        var hpRow = CreateRect("HP", panel);
        hpRow.anchorMin = new Vector2(0f, 0f);
        hpRow.anchorMax = new Vector2(1f, 0f);
        hpRow.pivot = new Vector2(0.5f, 0f);
        hpRow.sizeDelta = new Vector2(0f, HPHeight);
        hpRow.anchoredPosition = Vector2.zero;

        var label = CreateText("Label", hpRow, "HP", 34, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        var labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.sizeDelta = new Vector2(70f, 0f);
        labelRect.anchoredPosition = Vector2.zero;
        label.color = HPFillColor;

        var hpFrame = CreateImage("Frame", hpRow, FrameColor);
        hpFrame.anchorMin = new Vector2(0f, 0f);
        hpFrame.anchorMax = new Vector2(1f, 1f);
        hpFrame.offsetMin = new Vector2(70f, 0f);
        hpFrame.offsetMax = Vector2.zero;

        var hpBg = CreateImage("Background", hpFrame, BackgroundColor);
        Stretch(hpBg, 4f);
        var hpTrail = CreateImage("Trail", hpBg, TrailColor);
        var hpFill = CreateImage("Fill", hpBg, HPFillColor);
        Stretch(hpTrail);
        Stretch(hpFill);
        var hpGloss = CreateImage("Gloss", hpFill, GlossColor);
        hpGloss.anchorMin = new Vector2(0f, 0.55f);
        hpGloss.anchorMax = new Vector2(1f, 1f);
        hpGloss.offsetMin = hpGloss.offsetMax = Vector2.zero;

        var ticks = CreateRect("Ticks", hpBg);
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

        var hpText = CreateText("HPText", hpBg, "100 / 100", 28, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(hpText.rectTransform);

        // ── 참조 연결 ──
        var so = new SerializedObject(hud);
        so.FindProperty("player").objectReferenceValue = Object.FindAnyObjectByType<PlayerHealth>();
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("hpFill").objectReferenceValue = hpFill;
        so.FindProperty("hpTrail").objectReferenceValue = hpTrail;
        so.FindProperty("hpFillImage").objectReferenceValue = hpFill.GetComponent<Image>();
        so.FindProperty("hpText").objectReferenceValue = hpText;
        var arr = so.FindProperty("energy");
        arr.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            var e = arr.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("root").objectReferenceValue = slots[i].root;
            e.FindPropertyRelative("fill").objectReferenceValue = slots[i].fill;
            e.FindPropertyRelative("trail").objectReferenceValue = slots[i].trail;
            e.FindPropertyRelative("fillImage").objectReferenceValue = slots[i].fill.GetComponent<Image>();
            e.FindPropertyRelative("glow").objectReferenceValue = slots[i].glow;
            e.FindPropertyRelative("flash").objectReferenceValue = slots[i].flash;
            e.FindPropertyRelative("valueText").objectReferenceValue = slots[i].value;
            e.FindPropertyRelative("group").objectReferenceValue = slots[i].group;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[PlayerHUDBuilder] 플레이어 HUD 생성 완료");
    }

    struct SerializedSlot
    {
        public RectTransform root, fill, trail;
        public Image glow, flash;
        public TMP_Text value;
        public CanvasGroup group;
    }

    static SerializedSlot BuildEnergySlot(RectTransform row, int i, float width)
    {
        Color color = EnergyColors[i];
        float iconSize = EnergyHeight + 12f;

        var slot = CreateRect(EnergyNames[i], row);
        slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
        slot.pivot = new Vector2(0.5f, 0.5f);
        slot.sizeDelta = new Vector2(width, EnergyHeight);
        slot.anchoredPosition = new Vector2(width * 0.5f + i * (width + EnergyGap), 0f);
        var group = slot.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        // 바 영역 (아이콘 오른쪽)
        var barArea = CreateRect("Bar", slot);
        barArea.anchorMin = Vector2.zero;
        barArea.anchorMax = Vector2.one;
        barArea.offsetMin = new Vector2(iconSize * 0.5f, 0f);
        barArea.offsetMax = Vector2.zero;

        var glow = CreateImage("Glow", barArea, new Color(color.r, color.g, color.b, 0f));
        Stretch(glow, -5f);

        var frame = CreateImage("Frame", barArea, FrameColor);
        Stretch(frame);
        var bg = CreateImage("Background", frame, BackgroundColor);
        Stretch(bg, 3f);
        // 아이콘에 가리지 않게 왼쪽 여백
        bg.offsetMin = new Vector2(iconSize * 0.5f + 4f, 3f);

        var trail = CreateImage("Trail", bg, EnergyTrailColor);
        var fill = CreateImage("Fill", bg, color);
        Stretch(trail);
        Stretch(fill);
        var gloss = CreateImage("Gloss", fill, GlossColor);
        gloss.anchorMin = new Vector2(0f, 0.55f);
        gloss.anchorMax = new Vector2(1f, 1f);
        gloss.offsetMin = gloss.offsetMax = Vector2.zero;

        var flash = CreateImage("Flash", bg, new Color(1f, 1f, 1f, 0f));
        Stretch(flash);

        var value = CreateText("Value", bg, "100", 24, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        Stretch(value.rectTransform);
        value.rectTransform.offsetMax = new Vector2(-10f, 0f);

        // 색 원 아이콘(검은 테두리 원 위에) + 글자
        var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var ring = CreateImage("IconRing", slot, FrameColor);
        ring.anchorMin = ring.anchorMax = new Vector2(0f, 0.5f);
        ring.pivot = new Vector2(0.5f, 0.5f);
        ring.sizeDelta = new Vector2(iconSize + 6f, iconSize + 6f);
        ring.anchoredPosition = new Vector2(iconSize * 0.5f, 0f);
        if (knob != null) ring.GetComponent<Image>().sprite = knob;

        var icon = CreateImage("Icon", slot, color);
        icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = new Vector2(iconSize, iconSize);
        icon.anchoredPosition = new Vector2(iconSize * 0.5f, 0f);
        if (knob != null) icon.GetComponent<Image>().sprite = knob;

        var letter = CreateText("Letter", icon, EnergyLetters[i], 28, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(letter.rectTransform);

        return new SerializedSlot
        {
            root = slot, fill = fill, trail = trail,
            glow = glow.GetComponent<Image>(), flash = flash.GetComponent<Image>(),
            value = value, group = group
        };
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
