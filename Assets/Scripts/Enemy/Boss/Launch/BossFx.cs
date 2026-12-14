using System.Collections.Generic;
using UnityEngine;

// 보스 공격 이펙트용 공용 유틸
//  - 스프라이트를 코드로 생성 (이미지 에셋 없이 동작). 1 유닛 = 지름 1
//  - 연기/파편 퍼프 생성
public static class BossFx
{
    private static Sprite orbSprite;
    private static Sprite softSprite;
    private static Sprite discSprite;
    private static Sprite ringSprite;
    private static Sprite squareSprite;

    // 흰 사각형 (체력 바 등). 1 유닛 = 한 변 1, 중심 피벗
    public static Sprite SquareSprite
    {
        get
        {
            if (squareSprite != null) return squareSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "BossSquare", filterMode = FilterMode.Point };
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            squareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            squareSprite.name = "BossSquare";
            return squareSprite;
        }
    }

    private const int Size = 128;

    // 검은 구체: 가장자리 림 라이트 + 좌상단 하이라이트
    public static Sprite OrbSprite => orbSprite != null ? orbSprite : (orbSprite = Build("BossOrb", (x, y, r) =>
    {
        if (r > 1f) return Color.clear;
        float edge = Mathf.Clamp01((1f - r) * Size * 0.5f); // 안티앨리어싱
        float rim = Mathf.SmoothStep(0.7f, 1f, r) * 0.22f;
        float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(-0.38f, 0.4f)) / 0.32f);
        hl = hl * hl * 0.55f;
        float shade = 0.07f + rim + hl;
        return new Color(shade, shade, shade * 1.1f, edge);
    }));

    // 부드러운 원 (연기, 안개)
    public static Sprite SoftSprite => softSprite != null ? softSprite : (softSprite = Build("BossSoft", (x, y, r) =>
    {
        if (r > 1f) return Color.clear;
        float a = 1f - r;
        return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
    }));

    // 채워진 원 (가장자리 쪽이 조금 더 진함)
    public static Sprite DiscSprite => discSprite != null ? discSprite : (discSprite = Build("BossDisc", (x, y, r) =>
    {
        if (r > 1f) return Color.clear;
        float edge = Mathf.Clamp01((1f - r) * Size * 0.5f);
        float a = Mathf.Lerp(0.55f, 1f, r * r);
        return new Color(1f, 1f, 1f, a * edge);
    }));

    // 테두리 원
    public static Sprite RingSprite => ringSprite != null ? ringSprite : (ringSprite = Build("BossRing", (x, y, r) =>
    {
        const float width = 0.07f;
        float d = Mathf.Abs(r - (1f - width));
        float a = Mathf.Clamp01((width - d) * Size * 0.5f);
        return new Color(1f, 1f, 1f, a);
    }));

    private delegate Color PixelFunc(float x, float y, float r);

    private static Sprite Build(string name, PixelFunc f)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        var px = new Color[Size * Size];
        for (int j = 0; j < Size; j++)
        {
            for (int i = 0; i < Size; i++)
            {
                float x = (i + 0.5f) / Size * 2f - 1f;
                float y = (j + 0.5f) / Size * 2f - 1f;
                px[j * Size + i] = f(x, y, Mathf.Sqrt(x * x + y * y));
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        sprite.name = name;
        return sprite;
    }

    public static SpriteRenderer CreateSprite(string name, Sprite sprite, Vector3 position, float diameter, Color color, int sortingOrder, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * diameter;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    // 연기 퍼프 여러 개를 방향(dir) 쪽으로 퍼뜨림
    public static void Burst(Vector3 position, Vector2 dir, int count, Color color, float startSize, float endSize,
                             float speed, float spreadDegrees, float lifetime, int sortingOrder)
    {
        dir = dir.sqrMagnitude > 0f ? dir.normalized : Vector2.up;
        for (int i = 0; i < count; i++)
        {
            float angle = Random.Range(-spreadDegrees, spreadDegrees) * 0.5f;
            Vector2 v = (Vector2)(Quaternion.Euler(0, 0, angle) * dir) * speed * Random.Range(0.35f, 1f);
            float life = lifetime * Random.Range(0.7f, 1.15f);
            var sr = CreateSprite("FxPuff", SoftSprite, position + (Vector3)(Random.insideUnitCircle * startSize * 0.25f),
                                  startSize, color, sortingOrder);
            var puff = sr.gameObject.AddComponent<BossFxPuff>();
            puff.Init(v, startSize * Random.Range(0.8f, 1.2f), endSize * Random.Range(0.8f, 1.2f), life);
        }
    }

    // 카메라 위쪽 경계(월드 y). 카메라가 없으면 큰 값
    public static float CameraTopY(float margin = 0f)
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return 30f + margin;
        return cam.transform.position.y + cam.orthographicSize + margin;
    }
}

// 연기 퍼프: 이동하면서 커지고 투명해진 뒤 사라짐
public class BossFxPuff : MonoBehaviour
{
    private Vector2 velocity;
    private float startSize, endSize, lifetime, age;
    private float startAlpha;
    private SpriteRenderer sr;
    private float spin;

    public void Init(Vector2 velocity, float startSize, float endSize, float lifetime)
    {
        this.velocity = velocity;
        this.startSize = startSize;
        this.endSize = endSize;
        this.lifetime = Mathf.Max(0.05f, lifetime);
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr.color.a;
        spin = Random.Range(-90f, 90f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / lifetime;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        float ease = 1f - (1f - t) * (1f - t); // 처음엔 빠르게 퍼지고 점점 느려짐
        transform.position += (Vector3)(velocity * (1f - t) * Time.deltaTime);
        transform.localScale = Vector3.one * Mathf.Lerp(startSize, endSize, ease);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        var c = sr.color;
        c.a = startAlpha * (1f - t) * (1f - t);
        sr.color = c;
    }
}
