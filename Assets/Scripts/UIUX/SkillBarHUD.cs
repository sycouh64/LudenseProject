using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SkillList;

// 화면 왼쪽 스킬창 (1~4번 키)
//
//  - 지금 선택된 색(Tab으로 변경)의 스킬 4개를 세로로 보여줌
//  - 칸마다: 스킬 아이콘(코드로 그림), 키 번호, 에너지 소모값, 이름, 짧은 설명
//  - 에너지가 모자라 쓸 수 없으면 아이콘이 회색 + 어둡게, 소모값이 빨갛게
//  - 쿨타임 중이면 어두운 부채꼴이 시계 방향으로 걷히며 남은 초가 가운데 표시, 끝나면 반짝
//  - 걸음 스킬이 켜져 있으면 테두리가 빛나고 ON 표시
//  - 키를 누르면: 쓸 수 있으면 반짝 + 살짝 튕김, 못 쓰면 흔들림
//  - 색이 바뀌면 칸이 차례로 튀어나오며 바뀜
// UI는 코드로 만듦 (씬에는 이 컴포넌트만 두면 됨)
public class SkillBarHUD : MonoBehaviour
{
    [Header("배치")]
    [SerializeField] private Vector2 anchoredPosition = new Vector2(28f, 40f);
    [SerializeField] private float iconSize = 96f;
    [SerializeField] private float slotSpacing = 16f;
    [SerializeField] private float textWidth = 250f;
    [SerializeField] private int sortingOrder = 5;

    [Header("색")]
    [SerializeField] private Color frameColor = new Color(0.78f, 0.66f, 0.42f);      // 금빛 테두리 (롤 느낌)
    [SerializeField] private Color disabledFrameColor = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] private Color noEnergyColor = new Color(1f, 0.35f, 0.3f);

    static readonly string[] FontCandidates = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic", "Arial" };

    class Slot
    {
        public RectTransform root, iconRoot;
        public Image frame, glow, icon, dim, flash, costBar, sweep;
        public Text key, cost, name, desc, on, cdText;
        public Skill skill;
        public bool wasCooling;
        public float flashT, shakeT, popT, popDelay;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private Font font;
    private Text header;
    private PlayerElementManager.PlayerElement shownElement = (PlayerElementManager.PlayerElement)(-1);
    private float time;

    void Awake()
    {
        font = PickFont();
        Build();
    }

    // ───────────── 갱신 ─────────────

    void Update()
    {
        time += Time.unscaledDeltaTime;
        var em = FindElementManager();
        var element = em != null ? em.playerCurrentElement : PlayerElementManager.PlayerElement.None;
        Skill[] set = SlotsFor(element);

        if (element != shownElement)
        {
            bool first = (int)shownElement == -1;
            shownElement = element;
            for (int i = 0; i < slots.Count; i++)
            {
                Assign(slots[i], set != null ? set[i] : null);
                if (!first) { slots[i].popT = 1f; slots[i].popDelay = i * 0.05f; }
            }
            header.text = HeaderText(element);
            header.color = ElementColor(ElementOf(element));
        }

        ReadKeys();

        var energy = SkillEnergyManager.SkillEnergyManager_Instance;
        var walkerOn = ElementWalkerSkill.ActiveElement;
        float dt = Time.unscaledDeltaTime;

        foreach (var s in slots)
        {
            if (s.skill == null)
            {
                s.root.gameObject.SetActive(false);
                continue;
            }
            s.root.gameObject.SetActive(true);

            bool usable = energy != null && EnergyOf(energy, s.skill.SkillElement) >= s.skill.skillValue;

            // 쿨타임: 어두운 부채꼴이 시계 방향으로 걷힘 + 남은 초
            float remain = SkillArbiter.CooldownRemaining(s.skill);
            bool cooling = remain > 0f && s.skill.cooldown > 0f;
            s.sweep.gameObject.SetActive(cooling);
            s.cdText.gameObject.SetActive(cooling);
            if (cooling)
            {
                s.sweep.fillAmount = Mathf.Clamp01(remain / s.skill.cooldown);
                s.cdText.text = remain >= 1f ? Mathf.CeilToInt(remain).ToString() : remain.ToString("0.0");
            }
            else if (s.wasCooling)
            {
                s.flashT = 1f; // 다시 쓸 수 있게 되면 반짝
                s.popT = 0.5f; s.popDelay = 0f;
            }
            s.wasCooling = cooling;

            bool isOn = SkillArbiter.IsWalkerSkill(s.skill) && walkerOn == s.skill.SkillElement;
            Color ec = ElementColor(s.skill.SkillElement);

            s.icon.sprite = usable ? SkillIconPainter.Get(s.skill) : SkillIconPainter.GetGray(s.skill);
            s.dim.color = new Color(0f, 0f, 0f, usable ? 0f : 0.35f);
            s.frame.color = usable ? frameColor : disabledFrameColor;
            s.name.color = usable ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            s.desc.color = usable ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.5f, 0.5f, 0.5f);
            s.cost.color = usable ? Color.Lerp(ec, Color.white, 0.35f) : noEnergyColor;

            // 걸음 스킬 ON: 속성색으로 숨쉬듯 빛남
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5f);
            s.glow.color = isOn ? new Color(ec.r, ec.g, ec.b, Mathf.Lerp(0.45f, 0.95f, pulse)) : Color.clear;
            s.on.gameObject.SetActive(isOn);
            if (isOn) s.on.color = Color.Lerp(Color.white, ec, pulse * 0.5f);

            // 반짝임 / 흔들림 / 튀어나옴
            s.flashT = Mathf.Max(0f, s.flashT - dt * 4f);
            s.flash.color = new Color(1f, 1f, 1f, s.flashT * 0.6f);
            Vector2 offset = Vector2.zero;
            if (s.shakeT > 0f)
            {
                s.shakeT = Mathf.Max(0f, s.shakeT - dt);
                offset.x = Mathf.Sin(s.shakeT * 70f) * 7f * (s.shakeT / 0.3f);
            }
            float scale = 1f;
            if (s.popT > 0f)
            {
                if (s.popDelay > 0f) { s.popDelay -= dt; scale = 0.8f; }
                else
                {
                    s.popT = Mathf.Max(0f, s.popT - dt * 4f);
                    float k = 1f - s.popT;
                    scale = 0.8f + 0.2f * k + Mathf.Sin(k * Mathf.PI) * 0.12f;
                }
            }
            s.iconRoot.anchoredPosition = new Vector2(iconSize * 0.5f + 4f, 0f) + offset;
            s.iconRoot.localScale = Vector3.one * scale;
        }
    }

    // 숫자키를 누르면 칸이 반응 (실제 스킬 사용은 InputManager가 함)
    private void ReadKeys()
    {
        var kb = Keyboard.current;
        if (kb == null || GameStartScreen.IsShowing) return;
        var energy = SkillEnergyManager.SkillEnergyManager_Instance;
        var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
        for (int i = 0; i < keys.Length && i < slots.Count; i++)
        {
            if (!keys[i].wasPressedThisFrame || slots[i].skill == null) continue;
            bool usable = energy != null && EnergyOf(energy, slots[i].skill.SkillElement) >= slots[i].skill.skillValue
                          && !SkillArbiter.IsOnCooldown(slots[i].skill);
            if (usable) { slots[i].flashT = 1f; slots[i].popT = 0.5f; slots[i].popDelay = 0f; }
            else slots[i].shakeT = 0.3f;
        }
    }

    private void Assign(Slot s, Skill skill)
    {
        s.skill = skill;
        s.wasCooling = skill != null && SkillArbiter.IsOnCooldown(skill);
        if (skill == null) return;
        s.name.text = DisplayName(skill);
        s.desc.text = $"{TypeName(skill.skillType)} · {Describe(skill)}";
        s.cost.text = SkillArbiter.IsWalkerSkill(skill) ? $"{skill.skillValue:0}/초" : $"{skill.skillValue:0}";
        s.costBar.color = new Color(0.04f, 0.04f, 0.06f, 0.85f);
        s.icon.sprite = SkillIconPainter.Get(skill);
    }

    // ───────────── 스킬 정보 ─────────────

    private static string DisplayName(Skill skill) => skill switch
    {
        RisingVine _ => "솟아오르는 덩굴",
        IcicleShot _ => "고드름 발사",
        FireWallker _ => "불의 걸음",
        NatureWalker _ => "자연의 걸음",
        FrozenWalker _ => "차가운 걸음",
        _ => skill.skillName,
    };

    private static string Describe(Skill skill) => skill switch
    {
        FireBall _ => "불덩이를 날림",
        Meteor _ => "거대한 운석 낙하",
        RisingVine _ => "덩굴로 묶음",
        LeafStorm _ => "나뭇잎 폭풍",
        IcicleShot _ => "고드름을 쏨",
        FireWallker _ or NatureWalker _ or FrozenWalker _ => $"켜면 같은 색 피해 +{skill.skillDamage:0}%",
        FireField _ => "불타는 장판",
        PoisonField _ => "독 장판",
        FrozenField _ => "얼어붙는 장판",
        WeolyeomSword _ => "공격 4회 얼음탄 추가",
        _ => "",
    };

    private static string TypeName(SkillType t) => t switch
    {
        SkillType.Attack => "공격",
        SkillType.CC => "제어",
        SkillType.Utility => "보조",
        _ => "",
    };

    private static string HeaderText(PlayerElementManager.PlayerElement e) => e switch
    {
        PlayerElementManager.PlayerElement.Red => "RED 스킬",
        PlayerElementManager.PlayerElement.Green => "GREEN 스킬",
        PlayerElementManager.PlayerElement.Blue => "BLUE 스킬",
        _ => "에너지 없음",
    };

    private static Skill[] SlotsFor(PlayerElementManager.PlayerElement e) => e switch
    {
        PlayerElementManager.PlayerElement.Green => SkillSlotAllocater.greenSkillSlot,
        PlayerElementManager.PlayerElement.Blue => SkillSlotAllocater.blueSkillSlot,
        _ => SkillSlotAllocater.redSkillSlot, // 에너지가 없을 땐 빨강 칸을 (회색으로) 보여줌
    };

    private static SkillElement ElementOf(PlayerElementManager.PlayerElement e) => e switch
    {
        PlayerElementManager.PlayerElement.Red => SkillElement.Red,
        PlayerElementManager.PlayerElement.Green => SkillElement.Green,
        PlayerElementManager.PlayerElement.Blue => SkillElement.Blue,
        _ => SkillElement.None,
    };

    private static float EnergyOf(SkillEnergyManager m, SkillElement e) => e switch
    {
        SkillElement.Red => m.redEnergy,
        SkillElement.Green => m.greenEnergy,
        SkillElement.Blue => m.blueEnergy,
        _ => 0f,
    };

    private static Color ElementColor(SkillElement e) => e switch
    {
        SkillElement.Red => new Color(1f, 0.32f, 0.28f),
        SkillElement.Green => new Color(0.35f, 0.95f, 0.35f),
        SkillElement.Blue => new Color(0.35f, 0.65f, 1f),
        _ => new Color(0.7f, 0.7f, 0.7f),
    };

    private PlayerElementManager elementManager;
    private PlayerElementManager FindElementManager()
    {
        if (elementManager == null) elementManager = FindAnyObjectByType<PlayerElementManager>();
        return elementManager;
    }

    // ───────────── UI 만들기 ─────────────

    private void Build()
    {
        var canvasGo = new GameObject("SkillBarCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        float slotH = iconSize + 8f;
        float totalH = 4 * slotH + 3 * slotSpacing;
        float width = iconSize + 8f + 18f + textWidth;

        // 전체 묶음: 화면 왼쪽 가운데
        var panel = Rect("SkillBar", canvasGo.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.sizeDelta = new Vector2(width, totalH + 44f);
        panel.anchoredPosition = anchoredPosition;

        // 뒤판: 왼쪽은 진하고 오른쪽으로 갈수록 투명해지는 어두운 띠
        var back = Img("Back", panel, new Color(0f, 0f, 0f, 0.5f));
        back.sprite = HorizontalFadeSprite();
        Stretch(back.rectTransform, -12f);

        header = Txt("Header", panel, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
        var hr = header.rectTransform;
        hr.anchorMin = new Vector2(0f, 1f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.pivot = new Vector2(0f, 1f);
        hr.sizeDelta = new Vector2(0f, 34f);
        hr.anchoredPosition = new Vector2(6f, -2f);

        for (int i = 0; i < 4; i++)
        {
            var s = new Slot();
            s.root = Rect($"Slot{i + 1}", panel);
            s.root.anchorMin = s.root.anchorMax = new Vector2(0f, 1f);
            s.root.pivot = new Vector2(0f, 1f);
            s.root.sizeDelta = new Vector2(width, slotH);
            s.root.anchoredPosition = new Vector2(0f, -40f - i * (slotH + slotSpacing));

            // 아이콘 묶음 (튕김/흔들림 연출 단위)
            s.iconRoot = Rect("IconRoot", s.root);
            s.iconRoot.anchorMin = s.iconRoot.anchorMax = new Vector2(0f, 0.5f);
            s.iconRoot.pivot = new Vector2(0.5f, 0.5f);
            s.iconRoot.sizeDelta = new Vector2(iconSize + 8f, iconSize + 8f);

            s.glow = Img("Glow", s.iconRoot, Color.clear);
            Stretch(s.glow.rectTransform, -6f);
            s.frame = Img("Frame", s.iconRoot, frameColor);
            Stretch(s.frame.rectTransform, 0f);
            var inner = Img("Inner", s.iconRoot, new Color(0.05f, 0.05f, 0.07f));
            Stretch(inner.rectTransform, 3f);
            s.icon = Img("Icon", s.iconRoot, Color.white);
            Stretch(s.icon.rectTransform, 4f);
            s.dim = Img("Dim", s.iconRoot, Color.clear);
            Stretch(s.dim.rectTransform, 4f);
            s.flash = Img("Flash", s.iconRoot, Color.clear);
            Stretch(s.flash.rectTransform, 4f);

            // 쿨타임 부채꼴 (12시에서 시작해 시계 방향으로 걷힘)
            s.sweep = Img("CooldownSweep", s.iconRoot, new Color(0f, 0f, 0.02f, 0.72f));
            Stretch(s.sweep.rectTransform, 4f);
            s.sweep.sprite = WhiteSprite();
            s.sweep.type = Image.Type.Filled;
            s.sweep.fillMethod = Image.FillMethod.Radial360;
            s.sweep.fillOrigin = (int)Image.Origin360.Top;
            s.sweep.fillClockwise = false;
            s.sweep.gameObject.SetActive(false);
            s.cdText = Txt("CooldownText", s.iconRoot, 38, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(s.cdText.rectTransform, 4f);
            s.cdText.rectTransform.offsetMin = new Vector2(4f, 22f); // 아래 소모값 띠 위쪽 가운데
            s.cdText.color = Color.white;
            s.cdText.gameObject.SetActive(false);

            // 아래쪽 소모값 띠
            s.costBar = Img("CostBar", s.iconRoot, new Color(0f, 0f, 0f, 0.85f));
            var cb = s.costBar.rectTransform;
            cb.anchorMin = new Vector2(0f, 0f);
            cb.anchorMax = new Vector2(1f, 0f);
            cb.pivot = new Vector2(0.5f, 0f);
            cb.offsetMin = new Vector2(4f, 4f);
            cb.offsetMax = new Vector2(-4f, 30f);
            s.cost = Txt("Cost", s.costBar.rectTransform, 21, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(s.cost.rectTransform, 0f);

            // 왼쪽 위 키 번호
            var keyBg = Img("KeyBg", s.iconRoot, new Color(0.05f, 0.05f, 0.07f, 0.92f));
            var kr = keyBg.rectTransform;
            kr.anchorMin = kr.anchorMax = new Vector2(0f, 1f);
            kr.pivot = new Vector2(0f, 1f);
            kr.sizeDelta = new Vector2(30f, 30f);
            kr.anchoredPosition = new Vector2(2f, -2f);
            var keyEdge = Img("KeyEdge", keyBg.rectTransform, frameColor);
            Stretch(keyEdge.rectTransform, 0f);
            keyEdge.transform.SetAsFirstSibling();
            var keyIn = Img("KeyIn", keyBg.rectTransform, new Color(0.05f, 0.05f, 0.07f, 1f));
            Stretch(keyIn.rectTransform, 2f);
            s.key = Txt("Key", keyBg.rectTransform, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(s.key.rectTransform, 0f);
            s.key.text = (i + 1).ToString();
            s.key.color = Color.white;

            // 오른쪽 위 ON (걸음 스킬 켜짐)
            s.on = Txt("On", s.iconRoot, 18, FontStyle.Bold, TextAnchor.UpperRight);
            var orr = s.on.rectTransform;
            orr.anchorMin = orr.anchorMax = new Vector2(1f, 1f);
            orr.pivot = new Vector2(1f, 1f);
            orr.sizeDelta = new Vector2(50f, 26f);
            orr.anchoredPosition = new Vector2(-6f, -5f);
            s.on.text = "ON";
            s.on.gameObject.SetActive(false);

            // 이름 + 설명
            s.name = Txt("Name", s.root, 25, FontStyle.Bold, TextAnchor.LowerLeft);
            var nr = s.name.rectTransform;
            nr.anchorMin = nr.anchorMax = new Vector2(0f, 0.5f);
            nr.pivot = new Vector2(0f, 0f);
            nr.sizeDelta = new Vector2(textWidth, 34f);
            nr.anchoredPosition = new Vector2(iconSize + 24f, 2f);
            s.name.horizontalOverflow = HorizontalWrapMode.Overflow;

            s.desc = Txt("Desc", s.root, 18, FontStyle.Normal, TextAnchor.UpperLeft);
            var dr = s.desc.rectTransform;
            dr.anchorMin = dr.anchorMax = new Vector2(0f, 0.5f);
            dr.pivot = new Vector2(0f, 1f);
            dr.sizeDelta = new Vector2(textWidth, 50f);
            dr.anchoredPosition = new Vector2(iconSize + 24f, -2f);

            slots.Add(s);
        }
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    private static Image Img(string name, Transform parent, Color color)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text Txt(string name, Transform parent, int size, FontStyle style, TextAnchor anchor)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var o = rt.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.85f);
        o.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static Sprite whiteSprite;
    private static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        return whiteSprite;
    }

    private static Sprite fadeSprite;
    private static Sprite HorizontalFadeSprite()
    {
        if (fadeSprite != null) return fadeSprite;
        const int w = 64;
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < w; x++)
        {
            float k = x / (w - 1f);
            float a = k < 0.55f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.55f) / 0.45f);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        fadeSprite = Sprite.Create(tex, new Rect(0, 0, w, 4), new Vector2(0.5f, 0.5f));
        return fadeSprite;
    }

    private static Font PickFont()
    {
        var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
        foreach (var name in FontCandidates)
            if (installed.Contains(name)) return Font.CreateDynamicFontFromOSFont(name, 32);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
