using UnityEditor;
using UnityEngine;

// 오른쪽 걷기 클립을 좌우 대칭으로 변환해 왼쪽 걷기 클립을 만드는 에디터 스크립트
// 메뉴: Tools > Boss > Build Left Walk Clips  (PaintBotAnimatorBuilder.Build에서도 자동 실행)
//
//   Walk_Pre_Right.anim  -> Walk_Pre_Left.anim
//   Walk_Right_Loop.anim -> Walk_Left_Loop.anim
//
// 리그가 좌우 비대칭(물감통 팔만 애니메이션)이라 왼쪽/오른쪽 파츠를 맞바꾸지 않고,
// 각 파츠가 기준 자세(Idle 첫 프레임)에서 움직인 양을 좌우로 뒤집는다.
//   X 위치:  x' = rest - (x - rest)
//   Z 회전:  z' = rest - (z - rest)
//   Y 위치, X/Y 회전, 타이밍: 그대로
// 기준 자세가 Idle 첫 프레임과 같으므로 왼쪽 걷기도 Idle에서 끊김 없이 시작한다.
public static class PaintBotMirrorClipBuilder
{
    const string ClipFolder = "Assets/Animations/MainAnim/";
    const string RestClip = "Idle";

    static readonly (string source, string target)[] Pairs =
    {
        ("Walk_Pre_Right", "Walk_Pre_Left"),
        ("Walk_Right_Loop", "Walk_Left_Loop"),
    };

    [MenuItem("Tools/Boss/Build Left Walk Clips")]
    public static void BuildMenu()
    {
        Build();
        AssetDatabase.SaveAssets();
        Debug.Log("[PaintBotMirrorClipBuilder] 왼쪽 걷기 클립 생성 완료");
    }

    public static void Build()
    {
        var rest = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + RestClip + ".anim");
        // 오른쪽 걷기 시작 클립의 첫 프레임도 기준으로 사용 (Idle에 없는 커브 대비)
        var restFallback = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + Pairs[0].source + ".anim");

        foreach (var (sourceName, targetName) in Pairs)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + sourceName + ".anim");
            if (source == null)
            {
                Debug.LogError($"[PaintBotMirrorClipBuilder] 원본 클립 없음: {sourceName}");
                continue;
            }
            Mirror(source, targetName, rest, restFallback);
        }
    }

    static void Mirror(AnimationClip source, string targetName, AnimationClip rest, AnimationClip restFallback)
    {
        string targetPath = ClipFolder + targetName + ".anim";

        // 기존 에셋이 있으면 내용만 교체해 GUID(컨트롤러 참조)를 유지
        var target = AssetDatabase.LoadAssetAtPath<AnimationClip>(targetPath);
        if (target == null)
        {
            target = new AnimationClip();
            AssetDatabase.CreateAsset(target, targetPath);
        }
        target.ClearCurves();
        target.frameRate = source.frameRate;

        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            var curve = AnimationUtility.GetEditorCurve(source, binding);
            if (curve == null) continue;

            if (IsMirroredProperty(binding))
            {
                float restValue = RestValue(binding, rest, restFallback, curve);
                curve = MirrorCurve(curve, restValue);
            }
            AnimationUtility.SetEditorCurve(target, binding, curve);
        }

        // 오브젝트 참조 커브(스프라이트 교체 등)가 있으면 그대로 복사
        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(source))
        {
            AnimationUtility.SetObjectReferenceCurve(target, binding, AnimationUtility.GetObjectReferenceCurve(source, binding));
        }

        // 루프 등 클립 설정 복사
        AnimationUtility.SetAnimationClipSettings(target, AnimationUtility.GetAnimationClipSettings(source));
        EditorUtility.SetDirty(target);
    }

    static bool IsMirroredProperty(EditorCurveBinding binding)
    {
        if (binding.type != typeof(Transform)) return false;
        return binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "localEulerAnglesRaw.z";
    }

    static float RestValue(EditorCurveBinding binding, AnimationClip rest, AnimationClip restFallback, AnimationCurve self)
    {
        foreach (var clip in new[] { rest, restFallback })
        {
            if (clip == null) continue;
            var c = AnimationUtility.GetEditorCurve(clip, binding);
            if (c != null && c.length > 0) return c.Evaluate(0f);
        }
        return self.Evaluate(0f);
    }

    // v' = 2 * rest - v,  기울기는 부호 반전
    static AnimationCurve MirrorCurve(AnimationCurve curve, float rest)
    {
        var keys = curve.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            var k = keys[i];
            k.value = 2f * rest - k.value;
            k.inTangent = -k.inTangent;
            k.outTangent = -k.outTangent;
            keys[i] = k;
        }
        var mirrored = new AnimationCurve(keys)
        {
            preWrapMode = curve.preWrapMode,
            postWrapMode = curve.postWrapMode,
        };
        return mirrored;
    }
}
