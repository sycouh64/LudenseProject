using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

// 보스 소환 적 프리팹 생성 + 보스에 BossMinionSummon 연결
// 메뉴: Tools/Boss/Build Minion Prefabs
//
// 프리팹 구조
//   RedEnemy (BossMinion, Rigidbody2D, BoxCollider2D)  - 레이어 enemyLayer, 태그 Enemy
//   ├─ Visual  (RedEnemy.psb 인스턴스 + Animator(RedEnemy.controller) + SortingGroup)  - 좌우반전은 여기만
//   └─ HPBar   (BossMinionHPBar)
public static class BossMinionPrefabBuilder
{
    const string PrefabFolder = "Assets/Prefabs/BossMinions";
    const string AnimFolder = "Assets/Animations/MainAnim/";
    const string SpriteFolder = "Assets/Sprites/";
    const string BossObjectName = "PaintBot_Unity";

    struct MinionDef
    {
        public string name, psb, controller, walkClip, idleClip;
        public float hp, speed, damage;
        public bool facesRight; // 원본 그림이 오른쪽을 보고 있는지
        public Color barColor;
    }

    static readonly MinionDef[] Defs =
    {
        new MinionDef { name = "RedEnemy",   psb = "RedEnemy.psb",    controller = "RedEnemy.controller",    walkClip = "RedEnemyWalk",   idleClip = "RedEnemyIdle",
                        hp = 40f, speed = 2.6f, damage = 10f, facesRight = false, barColor = new Color(0.86f, 0.15f, 0.2f) },
        new MinionDef { name = "GreenEnemy", psb = "GreenEnemy.psb",  controller = "GreenEnemy.controller",  walkClip = "GreenEnemyWalk", idleClip = "GreenEnemyIdle",
                        hp = 40f, speed = 2.6f, damage = 10f, facesRight = true, barColor = new Color(0.86f, 0.15f, 0.2f) },
        new MinionDef { name = "BlueEnemy",  psb = "BlueEnemy_1.psb", controller = "BlueEnemy_1.controller", walkClip = "BlueEnemyWalk",  idleClip = "BlueEnemyIdle",
                        hp = 40f, speed = 2.6f, damage = 10f, facesRight = true, barColor = new Color(0.86f, 0.15f, 0.2f) },
    };

    [MenuItem("Tools/Boss/Build Minion Prefabs")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "BossMinions");

        var built = new List<BossMinion>();
        foreach (var def in Defs)
        {
            var prefab = BuildOne(def);
            if (prefab != null) built.Add(prefab);
        }
        AssetDatabase.SaveAssets();

        AssignToBoss(built.ToArray());
        Debug.Log($"[BossMinionPrefabBuilder] 소환 적 프리팹 {built.Count}개 생성 완료");
    }

    static BossMinion BuildOne(MinionDef def)
    {
        var psb = AssetDatabase.LoadAssetAtPath<GameObject>(SpriteFolder + def.psb);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimFolder + def.controller);
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimFolder + def.walkClip + ".anim");
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimFolder + def.idleClip + ".anim");
        if (psb == null || controller == null || walk == null)
        {
            Debug.LogError($"[BossMinionPrefabBuilder] {def.name}: 에셋 누락 (psb={psb != null}, controller={controller != null}, walk={walk != null})");
            return null;
        }

        var root = new GameObject(def.name);
        root.layer = LayerMask.NameToLayer("enemyLayer") >= 0 ? LayerMask.NameToLayer("enemyLayer") : 0;
        root.tag = "Enemy";

        try
        {
            // 그림 + 애니메이터
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(psb);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            SetLayerRecursive(visual, root.layer);

            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var group = visual.GetComponent<SortingGroup>();
            if (group == null) group = visual.AddComponent<SortingGroup>();

            // 그림 범위 (루트 기준)
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            Vector3 localCenter = b.center - root.transform.position;

            // 물리
            var rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.linearDamping = 0f;
            rb.mass = 0.05f; // 플레이어와 부딪혀도 플레이어를 밀지 않도록 가볍게

            var col = root.AddComponent<BoxCollider2D>();
            col.offset = localCenter;
            col.size = new Vector2(b.size.x * 0.75f, b.size.y * 0.85f);

            // 체력 바 (머리 위)
            var barGo = new GameObject("HPBar");
            barGo.transform.SetParent(root.transform, false);
            barGo.transform.localPosition = new Vector3(localCenter.x, (b.max.y - root.transform.position.y) + 0.35f, 0f);
            var bar = barGo.AddComponent<BossMinionHPBar>();

            var minion = root.AddComponent<BossMinion>();

            // 직렬화 필드 설정
            var so = new SerializedObject(minion);
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("visualAnimator").objectReferenceValue = animator;
            so.FindProperty("sortingGroup").objectReferenceValue = group;
            so.FindProperty("hpBar").objectReferenceValue = bar;
            so.FindProperty("walkStateName").stringValue = FindStateName(controller, walk);
            so.FindProperty("idleStateName").stringValue = idle != null ? FindStateName(controller, idle) : "";
            so.FindProperty("originalSpeed").floatValue = def.speed;
            so.FindProperty("currentSpeed").floatValue = def.speed;
            so.FindProperty("attackDamage").floatValue = def.damage;
            so.FindProperty("artFacesRight").boolValue = def.facesRight;
            so.FindProperty("maxHP").floatValue = def.hp;
            so.FindProperty("currentHP").floatValue = def.hp;
            so.ApplyModifiedPropertiesWithoutUndo();

            var barSo = new SerializedObject(bar);
            barSo.FindProperty("target").objectReferenceValue = minion;
            barSo.FindProperty("width").floatValue = Mathf.Clamp(b.size.x * 0.9f, 1.2f, 2.4f);
            barSo.FindProperty("fillColor").colorValue = def.barColor;
            barSo.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{PrefabFolder}/{def.name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            return saved != null ? saved.GetComponent<BossMinion>() : null;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // 컨트롤러에서 해당 클립을 재생하는 상태 이름 (상태 이름이 클립과 다를 수 있음)
    static string FindStateName(AnimatorController controller, AnimationClip clip)
    {
        foreach (var layer in controller.layers)
            foreach (var cs in layer.stateMachine.states)
                if (cs.state.motion == clip) return cs.state.name;
        Debug.LogWarning($"[BossMinionPrefabBuilder] {controller.name}에 {clip.name} 클립을 쓰는 상태가 없음");
        return "";
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    static void AssignToBoss(BossMinion[] prefabs)
    {
        var boss = GameObject.Find(BossObjectName);
        if (boss == null)
        {
            Debug.LogWarning($"[BossMinionPrefabBuilder] 씬에서 {BossObjectName}을(를) 찾지 못해 연결을 건너뜀");
            return;
        }
        var summon = boss.GetComponent<BossMinionSummon>();
        if (summon == null) summon = Undo.AddComponent<BossMinionSummon>(boss);

        var so = new SerializedObject(summon);
        var arr = so.FindProperty("minionPrefabs");
        arr.arraySize = prefabs.Length;
        for (int i = 0; i < prefabs.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(boss);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(boss.scene);
    }
}
