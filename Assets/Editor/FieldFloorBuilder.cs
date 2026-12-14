using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 바닥(Field 스프라이트)을 씬에 까는 에디터 스크립트
// 메뉴: Tools/Map/Build Field Floor  (이미 있으면 지우고 다시 생성)
//
//  - Assets/Sprites/Field.png 를 타일 반복(SpriteRenderer Tiled)으로 넓게 깔음
//  - 타일 반복을 위해 임포트 설정을 Full Rect 메쉬로 맞추고, 타일 한 장 크기를 TileWorldSize로 맞춤
//  - 모든 오브젝트보다 뒤에 그려지도록 정렬 순서를 아주 낮게
public static class FieldFloorBuilder
{
    const string SpritePath = "Assets/Sprites/Field.png";
    const string ObjectName = "FieldFloor";

    const float TileWorldSize = 8f;                         // 타일 한 장의 월드 크기 (유닛)
    static readonly Vector2 FloorSize = new Vector2(200f, 200f); // 깔리는 전체 크기 (유닛)
    const int SortingOrder = -1000;
    static readonly Color Tint = Color.white;

    [MenuItem("Tools/Map/Build Field Floor")]
    public static void Build()
    {
        var sprite = PrepareSprite();
        if (sprite == null)
        {
            Debug.LogError($"[FieldFloorBuilder] {SpritePath} 스프라이트를 찾지 못함");
            return;
        }

        var old = GameObject.Find(ObjectName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var go = new GameObject(ObjectName);
        Undo.RegisterCreatedObjectUndo(go, "Build Field Floor");
        go.transform.position = Vector3.zero;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = FloorSize;
        sr.sortingOrder = SortingOrder;
        sr.color = Tint;

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[FieldFloorBuilder] 바닥 생성 완료 ({FloorSize.x} x {FloorSize.y}, 타일 {TileWorldSize})");
    }

    // 타일 반복에 맞게 임포트 설정 정리 후 스프라이트 반환
    static Sprite PrepareSprite()
    {
        var importer = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
        if (importer == null) return null;

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SpritePath);
        float width = tex != null ? tex.width : 512f;
        float ppu = Mathf.Max(1f, width / TileWorldSize);

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu)) { importer.spritePixelsPerUnit = ppu; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (settings.spriteMeshType != SpriteMeshType.FullRect)
        {
            settings.spriteMeshType = SpriteMeshType.FullRect; // Tiled 그리기에 필요
            importer.SetTextureSettings(settings);
            changed = true;
        }
        if (changed) importer.SaveAndReimport();

        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(SpritePath))
            if (obj is Sprite s) return s;
        return null;
    }
}
