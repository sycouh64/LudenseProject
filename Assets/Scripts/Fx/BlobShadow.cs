using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 캐릭터 발밑 원형 그림자
//
//  - 플레이어, 보스, 적(EnemyScript)에 게임 시작 후 자동으로 붙음 (씬/프리팹 수정 불필요)
//    직접 붙여서 값을 조절해도 됨 (자동 부착은 이미 붙어 있으면 건너뜀)
//  - 그림자는 캐릭터의 자식이 아닌 따로 떨어진 오브젝트라서
//    캐릭터의 SortingGroup / 좌우 반전 / 크기 변화에 휘말리지 않음
//  - 정렬 순서 -300: 바닥(-1000), 장판(-500), 잉크·폭발 자국(-400)보다 위, 모든 캐릭터(0 이상)보다 아래
//  - 크기와 위치는 처음 보이는 그림 크기에서 자동 계산 (발밑 = 그림 맨 아래)
//  - 숨은 졸개(보스 안에 대기 중), 죽은 플레이어, 사라진 적의 그림자는 서서히 사라짐
public class BlobShadow : MonoBehaviour
{
    [Tooltip("그림자 가로 크기 = 그림 가로 × 이 값. 0 이하면 아래 고정 크기 사용")]
    [SerializeField] private float widthFactor = 0.8f;
    [Tooltip("widthFactor가 0 이하일 때 쓰는 고정 가로 크기 (월드 단위)")]
    [SerializeField] private float fixedWidth = 1.5f;
    [Tooltip("세로/가로 비율 (납작할수록 바닥에 누운 느낌)")]
    [SerializeField] private float flatten = 0.32f;
    [Tooltip("그림 맨 아래에서 위로 얼마나 올릴지 (그림자 세로 크기 비율, 음수면 아래로)")]
    [SerializeField] private float liftRatio = -0.15f;
    [SerializeField] private Vector2 extraOffset = Vector2.zero;
    [SerializeField] private Color color = new Color(0f, 0f, 0f, 0.85f);
    [SerializeField] private int sortingOrder = -300;

    public const int DefaultOrder = -300;

    private ShadowBlob blob;

    void Start()
    {
        blob = ShadowBlob.Create(this);
    }

    void OnDisable()
    {
        if (blob != null) blob.SetTargetVisible(false);
    }

    void OnEnable()
    {
        if (blob != null) blob.SetTargetVisible(true);
    }

    // ───────────── 자동 부착 ─────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("BlobShadowAutoAttach");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<AutoAttach>();
    }

    class AutoAttach : MonoBehaviour
    {
        float next;
        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            foreach (var p in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None)) Ensure(p.gameObject);
            foreach (var e in FindObjectsByType<EnemyScript>(FindObjectsSortMode.None)) Ensure(e.gameObject);
        }
    }

    public static void Ensure(GameObject target)
    {
        if (target != null && target.GetComponent<BlobShadow>() == null) target.AddComponent<BlobShadow>();
    }

    // ───────────── 실제 그림자 오브젝트 ─────────────

    class ShadowBlob : MonoBehaviour
    {
        BlobShadow owner;
        Transform target;
        SpriteRenderer sr;
        Vector2 localFoot;     // 발밑 위치 (target 기준, 크기 1일 때)
        float baseWidth;       // 크기 1일 때 가로 크기
        float alpha;           // 현재 표시 정도 0~1
        Color baseColor;
        bool targetEnabled = true;
        PlayerHealth player;
        BossMinion minion;
        List<SpriteRenderer> bodyRenderers = new List<SpriteRenderer>();

        public static ShadowBlob Create(BlobShadow owner)
        {
            var go = new GameObject($"Shadow_{owner.name}");
            SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene); // 플레이어(DontDestroyOnLoad)와 같은 씬에 둠
            var b = go.AddComponent<ShadowBlob>();
            b.owner = owner;
            b.target = owner.transform;
            b.player = owner.GetComponent<PlayerHealth>();
            b.minion = owner.GetComponent<BossMinion>();
            b.sr = go.AddComponent<SpriteRenderer>();
            b.sr.sprite = ShadowSprite();
            b.sr.sortingOrder = owner.sortingOrder;
            b.baseColor = owner.color;
            b.Measure();
            b.Follow();
            return b;
        }

        public void SetTargetVisible(bool v) => targetEnabled = v;

        // 그림 크기에서 발밑 위치·그림자 크기 계산 (HP바·이펙트처럼 높은 정렬 순서는 제외)
        void Measure()
        {
            bodyRenderers.Clear();
            Bounds b = default;
            bool found = false;
            foreach (var r in target.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r.sprite == null || r.sortingOrder >= 100) continue;
                bodyRenderers.Add(r);
                if (!r.gameObject.activeInHierarchy || !r.enabled) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
            Vector3 s = AbsScale();
            if (!found)
            {
                var col = target.GetComponent<Collider2D>();
                if (col != null) { b = col.bounds; found = true; }
            }
            if (!found) b = new Bounds(target.position, Vector3.one);

            float width = owner.widthFactor > 0f ? b.size.x * owner.widthFactor : owner.fixedWidth;
            baseWidth = width / Mathf.Max(0.0001f, s.x);
            Vector2 foot = new Vector2(b.center.x, b.min.y + width * owner.flatten * owner.liftRatio) + owner.extraOffset;
            Vector2 d = foot - (Vector2)target.position;
            localFoot = new Vector2(d.x / Mathf.Max(0.0001f, s.x), d.y / Mathf.Max(0.0001f, s.y));
            // 좌우 반전 상태에서 쟀다면 반전 기준으로 되돌려 둠
            if (target.lossyScale.x < 0f) localFoot.x = -localFoot.x;
        }

        Vector3 AbsScale()
        {
            var s = target.lossyScale;
            return new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 1f);
        }

        void LateUpdate()
        {
            if (owner == null || target == null)
            {
                // 주인이 사라짐: 서서히 사라진 뒤 삭제
                alpha -= Time.deltaTime * 4f;
                Apply();
                if (alpha <= 0f) Destroy(gameObject);
                return;
            }

            bool show = targetEnabled && target.gameObject.activeInHierarchy && AnyBodyVisible();
            if (player != null && player.IsDead) show = false;
            if (minion != null && minion.State == BossMinion.MinionState.Dormant) show = false;

            alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, Time.deltaTime * 4f);
            sr.sortingOrder = owner.sortingOrder;
            Follow();
            Apply();
        }

        bool AnyBodyVisible()
        {
            foreach (var r in bodyRenderers)
                if (r != null && r.enabled && r.gameObject.activeInHierarchy && r.color.a > 0.05f) return true;
            return bodyRenderers.Count == 0;
        }

        void Follow()
        {
            if (target == null) return;
            Vector3 s = AbsScale();
            float sign = target.lossyScale.x < 0f ? -1f : 1f;
            Vector3 p = target.position + new Vector3(localFoot.x * s.x * sign, localFoot.y * s.y, 0f);
            p.z = target.position.z;
            transform.position = p;
            float w = baseWidth * s.x;
            transform.localScale = new Vector3(w, w * owner.flatten, 1f);
        }

        void Apply()
        {
            if (sr == null) return;
            if (owner != null) baseColor = owner.color;
            Color c = baseColor;
            c.a *= Mathf.Clamp01(alpha);
            sr.color = c;
            sr.enabled = alpha > 0.001f;
        }
    }

    // 가운데가 진하고 가장자리가 부드럽게 빠지는 원 (크기 1 = 지름 1)
    static Sprite shadowSprite;
    static Sprite ShadowSprite()
    {
        if (shadowSprite != null) return shadowSprite;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01((r - 0.6f) / 0.4f);
                float a = 1f - t * t * (3f - 2f * t);             // 안쪽은 진하게, 바깥으로 부드럽게
                a *= Mathf.Lerp(1f, 0.85f, Mathf.Clamp01(r / 0.6f)); // 중심이 살짝 더 진함
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        tex.SetPixels(px);
        tex.Apply();
        shadowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return shadowSprite;
    }
}
