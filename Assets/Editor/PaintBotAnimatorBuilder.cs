using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 보스(PaintBot) 애니메이터 컨트롤러를 코드로 구성하는 에디터 스크립트
// 메뉴: Tools > Boss > Build PaintBot Animator
public static class PaintBotAnimatorBuilder
{
    const string ClipFolder = "Assets/Animations/MainAnim/";
    const string ControllerPath = ClipFolder + "PaintBot_Unity.controller";
    const string BossObjectName = "PaintBot_Unity";

    [MenuItem("Tools/Boss/Build PaintBot Animator")]
    public static void Build()
    {
        // 클립 로드 및 루프 설정
        // Sitting: 앉아있는 자세 (게임 시작 ~ 플레이어 첫 공격 전까지)
        var sitting = LoadClip("Sitting", true);
        // Sitting_Idle: 앉은 자세에서 일어서는 동작 (마지막 프레임 = Idle 시작 자세)
        var sittingIdle = LoadClip("Sitting_Idle", false);
        var idle = LoadClip("Idle", true);
        var walkPre = LoadClip("Walk_Pre_Right", false);
        var walkLoop = LoadClip("Walk_Right_Loop", true);
        // 왼쪽 걷기: 오른쪽 클립을 좌우 대칭 변환해 생성 (원본이 바뀌면 다시 빌드하면 갱신됨)
        PaintBotMirrorClipBuilder.Build();
        var walkPreLeft = LoadClip("Walk_Pre_Left", false);
        var walkLoopLeft = LoadClip("Walk_Left_Loop", true);
        var launchPre = LoadClip("Launch_Pre", false);
        var launchShot = LoadClip("Launch_Shot", false);
        var swallowPre = LoadClip("Swallow_Pre", false);
        var swallowJjuap = LoadClip("Swallow_jjuap", false);
        var layFront = LoadClip("Lay_Front", false);
        var laying = LoadClip("Laying", true);
        var layBack = LoadClip("Lay_back", false);
        var hit = LoadClip("Hit", false);

        // 기존 컨트롤러를 재사용 (GUID 유지) 또는 새로 생성
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        // 파라미터 초기화
        foreach (var p in controller.parameters)
        {
            controller.RemoveParameter(p);
        }
        controller.AddParameter(BossAnimParams.Wake, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(BossAnimParams.IsWalking, AnimatorControllerParameterType.Bool);
        controller.AddParameter(BossAnimParams.WalkLeft, AnimatorControllerParameterType.Bool);
        controller.AddParameter(BossAnimParams.Launch, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(BossAnimParams.Swallow, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(BossAnimParams.Lay, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(BossAnimParams.GetUp, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(BossAnimParams.Hit, AnimatorControllerParameterType.Trigger);

        // 상태 머신 초기화
        var sm = controller.layers[0].stateMachine;
        foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (var t in sm.entryTransitions) sm.RemoveEntryTransition(t);
        foreach (var s in sm.states) sm.RemoveState(s.state);
        foreach (var c in sm.stateMachines) sm.RemoveStateMachine(c.stateMachine);

        // 상태 생성
        // Sitting: Sitting.anim 앉은 자세 (Wake 전까지 유지)
        var sSitting = AddState(sm, BossAnimStates.Sitting, sitting, 0, 0);
        var sStand = AddState(sm, BossAnimStates.StandUp, sittingIdle, 250, 0);
        var sIdle = AddState(sm, BossAnimStates.Idle, idle, 500, 0);
        var sWalkPre = AddState(sm, BossAnimStates.WalkStart, walkPre, 750, -100);
        var sWalk = AddState(sm, BossAnimStates.Walk, walkLoop, 1000, -100);
        var sWalkPreLeft = AddState(sm, BossAnimStates.WalkStartLeft, walkPreLeft, 750, -300);
        var sWalkLeft = AddState(sm, BossAnimStates.WalkLeft, walkLoopLeft, 1000, -300);
        var sLaunchPre = AddState(sm, BossAnimStates.LaunchCharge, launchPre, 750, 100);
        var sLaunchShot = AddState(sm, BossAnimStates.LaunchShot, launchShot, 1000, 100);
        var sSwallowPre = AddState(sm, BossAnimStates.SwallowCharge, swallowPre, 750, 200);
        var sSwallow = AddState(sm, BossAnimStates.SwallowSuck, swallowJjuap, 1000, 200);
        var sLayFront = AddState(sm, BossAnimStates.LayDown, layFront, 750, 300);
        var sLaying = AddState(sm, BossAnimStates.Laying, laying, 1000, 300);
        var sLayBack = AddState(sm, BossAnimStates.GetUp, layBack, 1250, 300);
        var sHit = AddState(sm, BossAnimStates.Hit, hit, 500, -200);

        sm.defaultState = sSitting;

        // 등장: 앉음(정지) -(Wake)-> Sitting_Idle 재생 -> 대기
        Trigger(sSitting, sStand, BossAnimParams.Wake, 0f);
        AutoNext(sStand, sIdle, 0.1f);

        // 행동 트리거는 대기/걷기 시작/걷기 어디서든 바로 발동.
        // 행동 요청 시 IsWalking도 false가 되므로, 이동 전이보다 먼저 추가해 우선순위를 높인다.
        // (전이는 추가된 순서대로 검사됨)
        foreach (var from in new[] { sIdle, sWalkPre, sWalk, sWalkPreLeft, sWalkLeft })
        {
            Trigger(from, sLaunchPre, BossAnimParams.Launch, 0.1f);
            Trigger(from, sSwallowPre, BossAnimParams.Swallow, 0.1f);
            Trigger(from, sLayFront, BossAnimParams.Lay, 0.15f);
            // 피격: 대기/걷기 중에만 경직 (공격·그로기 중에는 슈퍼아머)
            Trigger(from, sHit, BossAnimParams.Hit, 0.05f);
        }

        // 이동: 대기 -> Walk_Pre_(Right/Left) -> Walk_(Right/Left)_Loop(반복) -> 대기
        // 방향은 WalkLeft(bool)로 결정
        Cond2(sIdle, sWalkPre, BossAnimParams.IsWalking, true, BossAnimParams.WalkLeft, false, 0.15f);
        Cond2(sIdle, sWalkPreLeft, BossAnimParams.IsWalking, true, BossAnimParams.WalkLeft, true, 0.15f);

        Cond(sWalkPre, sIdle, BossAnimParams.IsWalking, false, 0.15f);
        AutoNext(sWalkPre, sWalk, 0.1f);
        Cond(sWalk, sIdle, BossAnimParams.IsWalking, false, 0.2f);

        Cond(sWalkPreLeft, sIdle, BossAnimParams.IsWalking, false, 0.15f);
        AutoNext(sWalkPreLeft, sWalkLeft, 0.1f);
        Cond(sWalkLeft, sIdle, BossAnimParams.IsWalking, false, 0.2f);

        // 걷는 도중 방향이 바뀌면 반대 방향 걷기 시작 동작으로 전환
        foreach (var from in new[] { sWalkPre, sWalk })
            Cond(from, sWalkPreLeft, BossAnimParams.WalkLeft, true, 0.2f);
        foreach (var from in new[] { sWalkPreLeft, sWalkLeft })
            Cond(from, sWalkPre, BossAnimParams.WalkLeft, false, 0.2f);

        // 공격 1: 발사 (충전 -> 발사 -> 대기)
        AutoNext(sLaunchPre, sLaunchShot, 0.05f);
        AutoNext(sLaunchShot, sIdle, 0.2f);

        // 공격 2: 삼키기 (준비 -> 쭈압 -> 대기)
        AutoNext(sSwallowPre, sSwallow, 0.05f);
        AutoNext(sSwallow, sIdle, 0.2f);

        // 그로기: 엎드림 -> 엎드린 상태 유지 -> (GetUp) 일어남 -> 대기
        AutoNext(sLayFront, sLaying, 0.1f);
        Trigger(sLaying, sLayBack, BossAnimParams.GetUp, 0.1f);
        AutoNext(sLayBack, sIdle, 0.25f);

        // 피격 후 복귀
        AutoNext(sHit, sIdle, 0.15f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        AssignToSceneBoss(controller);

        Debug.Log("[PaintBotAnimatorBuilder] PaintBot 애니메이터 구성 완료");
    }

    static void AssignToSceneBoss(AnimatorController controller)
    {
        var boss = GameObject.Find(BossObjectName);
        if (boss == null)
        {
            Debug.LogWarning($"[PaintBotAnimatorBuilder] 씬에서 {BossObjectName}을(를) 찾지 못해 컨트롤러 할당을 건너뜀");
            return;
        }

        var animator = boss.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(boss);
        Undo.RecordObject(animator, "Assign PaintBot Controller");
        animator.runtimeAnimatorController = controller;

        if (boss.GetComponent<BossAnimationController>() == null)
        {
            Undo.AddComponent<BossAnimationController>(boss);
        }
        if (boss.GetComponent<BossAnimManager>() == null)
        {
            Undo.AddComponent<BossAnimManager>(boss);
        }
        if (boss.GetComponent<BossWander>() == null)
        {
            Undo.AddComponent<BossWander>(boss);
        }
        if (boss.GetComponent<BossScript>() == null)
        {
            Undo.AddComponent<BossScript>(boss);
        }

        // 플레이어 투사체(트리거, Rigidbody 없음)가 맞으려면 보스 쪽에 Rigidbody2D가 필요
        var rb = boss.GetComponent<Rigidbody2D>();
        if (rb == null) rb = Undo.AddComponent<Rigidbody2D>(boss);
        Undo.RecordObject(rb, "Setup Boss Rigidbody2D");
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // 몸통 피격 판정: 처음 한 번만 스프라이트 범위에 맞춰 생성 (이후 크기 조정은 수동 값 유지)
        if (boss.GetComponent<Collider2D>() == null)
        {
            var col = Undo.AddComponent<BoxCollider2D>(boss);
            FitColliderToSprites(boss, col);
        }

        EditorUtility.SetDirty(boss);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(boss.scene);
    }

    static void FitColliderToSprites(GameObject boss, BoxCollider2D col)
    {
        var renderers = boss.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);

        // 월드 범위 -> 보스 로컬 좌표 (스케일 고려)
        Vector3 scale = boss.transform.lossyScale;
        Vector2 localCenter = boss.transform.InverseTransformPoint(b.center);
        col.offset = localCenter;
        col.size = new Vector2(b.size.x / Mathf.Abs(scale.x), b.size.y / Mathf.Abs(scale.y));
    }

    static AnimationClip LoadClip(string name, bool loop)
    {
        string path = ClipFolder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            Debug.LogError($"[PaintBotAnimatorBuilder] 클립을 찾을 수 없음: {path}");
            return null;
        }

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        if (settings.loopTime != loop)
        {
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }
        return clip;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, float x, float y)
    {
        var state = sm.AddState(name, new Vector3(x, y, 0));
        state.motion = motion;
        state.writeDefaultValues = true;
        return state;
    }

    // 클립이 끝나면 자동으로 다음 상태로
    static void AutoNext(AnimatorState from, AnimatorState to, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = 1f;
        t.hasFixedDuration = true;
        t.duration = duration;
    }

    static void Trigger(AnimatorState from, AnimatorState to, string trigger, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        t.AddCondition(AnimatorConditionMode.If, 0, trigger);
    }

    static void Cond2(AnimatorState from, AnimatorState to, string paramA, bool valueA, string paramB, bool valueB, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        t.AddCondition(valueA ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, paramA);
        t.AddCondition(valueB ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, paramB);
    }

    static void Cond(AnimatorState from, AnimatorState to, string boolParam, bool value, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, boolParam);
    }
}
