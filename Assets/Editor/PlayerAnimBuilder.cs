using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

// 플레이어 달리기/대기 애니메이션 생성기
//
// 메뉴: Tools > Player > 달리기 애니메이션 다시 만들기
//  - 애니메이션 클립은 뼈 위치를 절대값으로 저장하므로, player.psb를 다시 리깅하거나
//    Pixels Per Unit을 바꾸면 이 메뉴를 한 번 눌러 다시 만들어야 한다 (안 그러면 다리가 몸 안으로 들어가 안 보임)
//  - 현재 PSB의 기본 자세(뼈 위치)와 Pixels Per Unit을 읽어서 같은 모양의 움직임을 다시 만든다
//  - 씬의 Player/PlayerVisual 발끝을 충돌 박스 바닥에 다시 맞춘다 (크기는 그대로 둠)
//  - PlayerVisual의 X 크기가 음수(좌우 반전)이면 기울기/다리 방향도 반대로 만들어, 화면에서는 항상 진행 방향으로 달린다
//
// 메뉴: Tools > Player > 캐릭터 좌우 반전 -> PlayerVisual을 뒤집고 애니메이션을 다시 만든다
public static class PlayerAnimBuilder
{
    const string Psb = "Assets/Sprites/player/player.psb";
    const string Dir = "Assets/Animations/Player";
    const string Ctrl = "Assets/Animations/PlayerAC.controller";
    const string VisualPath = "PlayerVisual";

    // 아래 움직임 수치는 Pixels Per Unit 100 기준 (u 를 곱해 현재 PPU로 환산)
    static float u = 1f;
    // 진행 방향(오른쪽) 부호. PlayerVisual이 좌우 반전되어 있으면 -1
    static float f = 1f;

    [MenuItem("Tools/Player/캐릭터 좌우 반전")]
    public static void FlipVisual()
    {
        var vis = FindVisual();
        if (vis == null) { Debug.LogError("[PlayerAnimBuilder] Player/PlayerVisual 없음"); return; }
        Undo.RecordObject(vis, "Flip PlayerVisual");
        var s = vis.localScale;
        vis.localScale = new Vector3(-s.x, s.y, s.z);
        Rebuild();
    }

    static Transform FindVisual()
    {
        var player = GameObject.Find("Player");
        return player != null ? player.transform.Find(VisualPath) : null;
    }

    [MenuItem("Tools/Player/달리기 애니메이션 다시 만들기")]
    public static void Rebuild()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Psb);
        if (prefab == null) { Debug.LogError($"[PlayerAnimBuilder] {Psb} 없음"); return; }

        var legSr = prefab.transform.Find("Left_Leg")?.GetComponent<SpriteRenderer>();
        float ppu = legSr != null && legSr.sprite != null ? legSr.sprite.pixelsPerUnit : 100f;
        u = 100f / ppu;
        var visual = FindVisual();
        f = visual != null && visual.localScale.x < 0f ? -1f : 1f;

        var b1 = prefab.transform.Find("bone_1");
        var b2 = prefab.transform.Find("bone_2");
        var b3 = prefab.transform.Find("bone_3");
        if (b1 == null || b2 == null || b3 == null) { Debug.LogError("[PlayerAnimBuilder] bone_1~3를 찾지 못함"); return; }

        Save(MakeRun(b1, b2, b3), Dir + "/PlayerRun.anim");
        Save(MakeIdle(b1, b2, b3), Dir + "/PlayerIdle.anim");
        BuildController(AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "/PlayerIdle.anim"),
                        AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "/PlayerRun.anim"));
        AlignVisual();
        Debug.Log($"[PlayerAnimBuilder] 완료 (PPU {ppu}, {(f < 0f ? "좌우 반전" : "원본 방향")})");
    }

    // 발끝을 충돌 박스 바닥에, 망토 중심을 가운데에 맞춤
    static void AlignVisual()
    {
        var player = GameObject.Find("Player");
        var vis = player != null ? player.transform.Find(VisualPath) : null;
        if (vis == null) return;

        float bottom = float.MaxValue, cx = 0f;
        foreach (var r in vis.GetComponentsInChildren<SpriteRenderer>())
        {
            bottom = Mathf.Min(bottom, r.bounds.min.y);
            if (r.name == "옷") cx = r.bounds.center.x;
        }
        var col = player.GetComponent<BoxCollider2D>();
        Vector3 feet = player.transform.TransformPoint(new Vector3(0f, col.offset.y - col.size.y * 0.5f, 0f));
        Undo.RecordObject(vis, "Align PlayerVisual");
        vis.position += new Vector3(player.transform.position.x - cx, feet.y - bottom, 0f);

        if (vis.GetComponent<SortingGroup>() == null) Undo.AddComponent<SortingGroup>(vis.gameObject).sortingOrder = 6;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
    }

    // ── 달리기: 0.4초에 두 걸음 ──
    //  다리: 앞으로 뻗어 착지 -> 몸 아래 -> 뒤로 차기 -> 들어 올려 앞으로 (양쪽이 반 주기씩 엇갈림)
    //  몸통: 착지 때 낮고 다리가 지나갈 때 높게 튐, 진행 방향으로 기울고 걸음마다 좌우로 살짝 흔들림
    static AnimationClip MakeRun(Transform body, Transform legL, Transform legR)
    {
        var c = new AnimationClip { name = "PlayerRun", frameRate = 60 };
        const float T = 0.4f, h = T / 4f;
        float bx = body.localPosition.x, by = body.localPosition.y, br = body.localEulerAngles.z;
        float lean = -6f * f;
        string p = VisualPath + "/bone_1";

        Curve(c, p, "m_LocalPosition.y", T,
            (0, by - 0.3f * u), (h, by + 0.55f * u), (2 * h, by - 0.3f * u), (3 * h, by + 0.55f * u), (T, by - 0.3f * u));
        Curve(c, p, "m_LocalPosition.x", T,
            (0, bx), (h, bx + 0.08f * u * f), (2 * h, bx), (3 * h, bx - 0.08f * u * f), (T, bx));
        Curve(c, p, "localEulerAnglesRaw.z", T,
            (0, br + lean), (h, br + lean + 2.5f * f), (2 * h, br + lean), (3 * h, br + lean - 2.5f * f), (T, br + lean));

        Leg(c, VisualPath + "/bone_2", legL, T, 0f);
        Leg(c, VisualPath + "/bone_3", legR, T, 0.5f);
        Loop(c);
        return c;
    }

    static void Leg(AnimationClip c, string path, Transform leg, float T, float phase)
    {
        float x = leg.localPosition.x, y = leg.localPosition.y, r = leg.localEulerAngles.z;
        // (주기 비율, 각도, 들림, 앞뒤 이동). 들림은 망토에 다리가 묻히지 않을 만큼만
        var keys = new (float t, float a, float up, float dx)[]
        {
            (0.00f, 34f, -0.05f, 0.25f),  // 앞으로 뻗어 착지
            (0.25f, 0f, -0.15f, 0f),      // 몸 아래 (체중)
            (0.50f, -36f, 0.10f, -0.25f), // 뒤로 차기
            (0.75f, 10f, 0.55f, 0.05f),   // 들어 올려 앞으로
            (1.00f, 34f, -0.05f, 0.25f),
        };
        var rot = new AnimationCurve(); var py = new AnimationCurve(); var px = new AnimationCurve();
        for (int k = -1; k <= 1; k++)
            foreach (var kf in keys)
            {
                float t = (kf.t + phase + k) * T;
                if (t < -0.001f || t > T + 0.001f) continue;
                t = Mathf.Clamp(t, 0f, T);
                AddKey(rot, t, r + kf.a * f); AddKey(py, t, y + kf.up * u); AddKey(px, t, x + kf.dx * u * f);
            }
        Smooth(rot); Smooth(py); Smooth(px);
        c.SetCurve(path, typeof(Transform), "localEulerAnglesRaw.z", rot);
        c.SetCurve(path, typeof(Transform), "m_LocalPosition.y", py);
        c.SetCurve(path, typeof(Transform), "m_LocalPosition.x", px);
    }

    // ── 대기: 숨 쉬듯 천천히 오르내림, 다리는 기본 자세 ──
    static AnimationClip MakeIdle(Transform body, Transform legL, Transform legR)
    {
        var c = new AnimationClip { name = "PlayerIdle", frameRate = 60 };
        const float T = 1.4f;
        float by = body.localPosition.y, br = body.localEulerAngles.z;
        string p = VisualPath + "/bone_1";
        Curve(c, p, "m_LocalPosition.y", T, (0, by), (T / 2, by - 0.18f * u), (T, by));
        Curve(c, p, "m_LocalPosition.x", T, (0, body.localPosition.x), (T, body.localPosition.x));
        Curve(c, p, "localEulerAnglesRaw.z", T, (0, br), (T / 2, br + 0.8f), (T, br));
        foreach (var (path, leg) in new[] { (VisualPath + "/bone_2", legL), (VisualPath + "/bone_3", legR) })
        {
            Curve(c, path, "m_LocalPosition.x", T, (0, leg.localPosition.x), (T, leg.localPosition.x));
            Curve(c, path, "m_LocalPosition.y", T, (0, leg.localPosition.y), (T, leg.localPosition.y));
            Curve(c, path, "localEulerAnglesRaw.z", T, (0, leg.localEulerAngles.z), (T, leg.localEulerAngles.z));
        }
        Loop(c);
        return c;
    }

    static void Curve(AnimationClip c, string path, string prop, float T, params (float t, float v)[] keys)
    {
        var cv = new AnimationCurve();
        foreach (var k in keys) AddKey(cv, k.t, k.v);
        Smooth(cv);
        c.SetCurve(path, typeof(Transform), prop, cv);
    }

    static void AddKey(AnimationCurve cv, float t, float v)
    {
        for (int i = 0; i < cv.length; i++) if (Mathf.Abs(cv[i].time - t) < 0.0005f) return;
        cv.AddKey(new Keyframe(t, v));
    }

    // 부드러운 곡선 + 반복 이음새의 기울기를 맞춤
    static void Smooth(AnimationCurve cv)
    {
        for (int i = 0; i < cv.length; i++) cv.SmoothTangents(i, 0f);
        if (cv.length >= 3)
        {
            var a = cv[1]; var z = cv[cv.length - 2];
            float T = cv[cv.length - 1].time;
            float slope = (a.value - z.value) / (a.time + (T - z.time));
            var k0 = cv[0]; k0.inTangent = k0.outTangent = slope; cv.MoveKey(0, k0);
            var kn = cv[cv.length - 1]; kn.inTangent = kn.outTangent = slope; cv.MoveKey(cv.length - 1, kn);
        }
    }

    static void Loop(AnimationClip c)
    {
        var st = AnimationUtility.GetAnimationClipSettings(c);
        st.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(c, st);
    }

    static void Save(AnimationClip c, string path)
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Animations", "Player");
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) { EditorUtility.CopySerialized(c, existing); EditorUtility.SetDirty(existing); }
        else AssetDatabase.CreateAsset(c, path);
        AssetDatabase.SaveAssets();
    }

    // Idle(기본) <-> Run, Speed 파라미터로 전환
    static void BuildController(AnimationClip idle, AnimationClip run)
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(Ctrl);
        var sm = ac.layers[0].stateMachine;
        foreach (var cs in sm.states) sm.RemoveState(cs.state);
        foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (var p in ac.parameters) ac.RemoveParameter(p);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var sIdle = sm.AddState("Idle", new Vector3(300, 50, 0)); sIdle.motion = idle;
        var sRun = sm.AddState("Run", new Vector3(300, 160, 0)); sRun.motion = run;
        sm.defaultState = sIdle;

        var toRun = sIdle.AddTransition(sRun);
        toRun.hasExitTime = false; toRun.duration = 0.06f;
        toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        var toIdle = sRun.AddTransition(sIdle);
        toIdle.hasExitTime = false; toIdle.duration = 0.1f;
        toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
    }
}
