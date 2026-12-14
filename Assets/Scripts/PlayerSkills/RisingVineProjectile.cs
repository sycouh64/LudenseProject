using System.Collections.Generic;
using UnityEngine;

// 솟아오르는 덩굴 (코드로 그리는 애니메이션, 이미지 에셋 불필요)
//  1) 조준 지점 바닥이 갈라지며 흙/잎 조각이 튐
//  2) 굵은 덩굴 1개 + 가는 덩굴 여러 개가 땅에서 튀어나오듯 자람 (살짝 넘쳤다가 자리 잡음), 끝은 말려 있음
//  3) 자라는 동안 잎이 하나씩 돋아나고, 유지되는 동안 바람에 흔들림
//  4) 끝나면 끝부분부터 땅속으로 다시 들어감
//  피해: 덩굴이 솟아 있는 범위 안의 적에게 한 번씩
public class RisingVineProjectile : MonoBehaviour
{
    [SerializeField] private float lifetime = 2f;   // 전체 지속 시간
    [Tooltip("맞은 적(보스 제외)이 묶여 움직이지 못하는 시간(초)")]
    [SerializeField] private float rootDuration = 2.5f;
    [SerializeField] private float riseTime = 0.3f; // 솟아오르는 시간
    [SerializeField] private float sinkTime = 0.35f; // 땅속으로 들어가는 시간

    [SerializeField] protected float projectileSpeed; // 값 받아오기
    [SerializeField] protected float damage;
    [SerializeField] protected Vector2 direction;
    [SerializeField] protected Animator anim;
    [SerializeField] protected float skillDestroyTime;

    [Header("덩굴 모양")]
    [Tooltip("가장 굵은 덩굴의 높이 (월드 단위)")]
    [SerializeField] private float height = 6f;
    [Tooltip("덩굴이 퍼지는 가로 폭")]
    [SerializeField] private float spread = 3.8f;
    [Tooltip("가는 덩굴 개수 (굵은 덩굴 1개 별도)")]
    [SerializeField] private int sideVines = 4;
    [SerializeField] private Color stemColor = new Color(0.33f, 0.72f, 0.2f, 1f);
    [SerializeField] private Color stemTipColor = new Color(0.58f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color outlineColor = new Color(0.1f, 0.28f, 0.08f, 1f);
    [SerializeField] private Color leafColor = new Color(0.45f, 0.88f, 0.25f, 1f);

    [Header("이펙트")]
    [SerializeField] private Color groundColor = new Color(0.35f, 0.85f, 0.2f, 0.75f);
    [SerializeField] private Color dirtColor = new Color(0.45f, 0.32f, 0.18f, 0.85f);
    [SerializeField] private int fxOrder = 148;

    // 한 번 솟아오를 때 같은 적은 한 번만 맞음
    private readonly HashSet<EnemyScript> hitTargets = new HashSet<EnemyScript>();
    private readonly List<Vine> vines = new List<Vine>();
    private SpriteRenderer hole;
    private Vector3 basePos;
    private float age;
    private float hitTimer;
    private bool active;
    private int baseOrder = 150;

    // 덩굴 한 줄
    private class Vine
    {
        public Vector3 root;          // 땅에서 나오는 위치
        public float baseAngle;       // 자라는 방향 (도, 90 = 위)
        public float bend;            // 전체적으로 휘는 정도 (도)
        public float curl;            // 끝이 말리는 정도 (도)
        public float wave;            // 줄기가 S자로 굽이치는 정도 (도)
        public float wavePhase;
        public float segLen;
        public float width;           // 밑동 굵기
        public float delay;           // 솟아오르기 시작 지연
        public float swayPhase;
        public SpriteRenderer[] outline;
        public SpriteRenderer[] body;
        public SpriteRenderer[] shine;    // 줄기 한쪽의 밝은 줄
        public List<Leaf> leaves = new List<Leaf>();
    }

    private class Leaf
    {
        public int segment;
        public float side;            // +1 왼쪽 / -1 오른쪽
        public float size;
        public SpriteRenderer body;
        public float shownAt = -1f;   // 처음 보인 시각 (톡 튀어나오는 연출용)
    }

    protected void Awake()
    {
        anim = GetComponent<Animator>();
        // 기존 스프라이트/애니메이션 대신 코드로 그림
        if (anim != null) anim.enabled = false;
        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        foreach (var col in GetComponents<Collider2D>()) col.enabled = false;
        transform.localScale = Vector3.one; // 프리팹의 늘어난 스케일 무시
        Destroy(gameObject, 10f);
    }

    public void Init(float dmg, float speed, float time)
    {
        damage = dmg;
        projectileSpeed = speed;
        skillDestroyTime = time;
        active = true;
        basePos = transform.position;

        // SkillExecutor가 생성 직후 지정한 정렬 순서를 기준으로 사용
        var sr = GetComponentInChildren<SpriteRenderer>(true);
        if (sr != null) baseOrder = sr.sortingOrder;

        BuildVines();
        Destroy(gameObject, lifetime);

        // 바닥이 갈라지는 연출
        SkillFx.Ring(basePos, groundColor, 0.5f, spread * 1.6f, 0.45f, fxOrder, 0.4f);
        SkillFx.Flash(basePos, new Color(groundColor.r, groundColor.g, groundColor.b, 0.5f), 0.6f, spread * 1.3f, 0.4f, fxOrder - 1, 0.4f);
        SkillFx.Shards(basePos, dirtColor, 12, 0.17f, 7f, 0.55f, baseOrder + 20, Vector2.up, 150f, 16f);
        SkillFx.Shards(basePos, leafColor, 6, 0.15f, 5f, 0.6f, baseOrder + 20, Vector2.up, 100f, 6f);

        Update();
    }

    private void BuildVines()
    {
        // 땅의 구멍 (덩굴이 나오는 자리)
        hole = BossFx.CreateSprite("VineHole", BossFx.SoftSprite, basePos, 1f, new Color(0.18f, 0.12f, 0.06f, 0f), baseOrder - 12, transform);
        hole.transform.localScale = new Vector3(spread * 1.3f, spread * 0.45f, 1f);

        // 굵은 덩굴: 가운데, 가는 덩굴: 좌우로 퍼짐
        vines.Add(MakeVine(Vector3.zero, 90f + Random.Range(-6f, 6f), height, 0.3f, 0f, Random.value < 0.5f ? 1f : -1f));
        for (int i = 0; i < sideVines; i++)
        {
            float k = sideVines == 1 ? 0f : i / (sideVines - 1f) * 2f - 1f; // -1 ~ 1
            float side = k < 0f ? -1f : 1f;
            Vector3 off = new Vector3(k * spread * 0.45f + Random.Range(-0.1f, 0.1f), Random.Range(-0.15f, 0.15f), 0f);
            float angle = 90f - k * 34f + Random.Range(-8f, 8f);
            float h = height * Random.Range(0.55f, 0.75f);
            vines.Add(MakeVine(off, angle, h, Random.Range(0.16f, 0.2f), Random.Range(0.03f, 0.12f), -side));
        }

        // 아래쪽(앞쪽)에 있는 덩굴이 위에 그려지도록 정렬
        vines.Sort((a, b) => b.root.y.CompareTo(a.root.y));
        for (int i = 0; i < vines.Count; i++)
        {
            int o = baseOrder - 9 + i * 3;
            foreach (var s in vines[i].outline) s.sortingOrder = o;
            foreach (var s in vines[i].body) s.sortingOrder = o + 1;
            foreach (var s in vines[i].shine) s.sortingOrder = o + 2;
            foreach (var l in vines[i].leaves) l.body.sortingOrder = o + 2;
        }
    }

    private Vine MakeVine(Vector3 offset, float angle, float h, float width, float delay, float curlDir)
    {
        const int segments = 42;
        var v = new Vine
        {
            root = basePos + offset,
            baseAngle = angle,
            bend = Random.Range(-18f, 18f),
            curl = curlDir * Random.Range(300f, 400f),
            wave = Random.Range(55f, 80f) * (Random.value < 0.5f ? 1f : -1f),
            wavePhase = Random.Range(0f, 1f),
            segLen = h / segments,
            width = width,
            delay = delay,
            swayPhase = Random.Range(0f, Mathf.PI * 2f),
            outline = new SpriteRenderer[segments],
            body = new SpriteRenderer[segments],
            shine = new SpriteRenderer[segments],
        };
        for (int i = 0; i < segments; i++)
        {
            float s = i / (segments - 1f);
            v.outline[i] = BossFx.CreateSprite("VineOut", BossFx.DiscSprite, v.root, 1f, outlineColor, 0, transform);
            v.body[i] = BossFx.CreateSprite("Vine", BossFx.DiscSprite, v.root, 1f, Color.Lerp(stemColor, stemTipColor, s), 0, transform);
            v.shine[i] = BossFx.CreateSprite("VineShine", BossFx.DiscSprite, v.root, 1f, new Color(0.8f, 1f, 0.55f, 0.75f), 0, transform);
            v.outline[i].enabled = false;
            v.body[i].enabled = false;
            v.shine[i].enabled = false;
        }
        // 잎: 줄기 중간중간 좌우 번갈아
        float leafSide = Random.value < 0.5f ? 1f : -1f;
        for (int i = 5; i < segments * 0.7f; i += Random.Range(6, 9))
        {
            var leaf = new Leaf
            {
                segment = i,
                side = leafSide,
                size = Mathf.Lerp(1.1f, 0.7f, i / (float)segments) * (width / 0.3f * 0.5f + 0.5f),
            };
            leaf.body = BossFx.CreateSprite("Leaf", SkillFx.LeafSprite, v.root, 1f, leafColor, 0, transform);
            leaf.body.enabled = false;
            v.leaves.Add(leaf);
            leafSide = -leafSide;
        }
        return v;
    }

    void Update()
    {
        if (!active) return;
        age += Time.deltaTime;

        float sinkStart = lifetime - sinkTime;
        float holeA = Mathf.Clamp01(age / 0.15f) * (age > sinkStart ? Mathf.Clamp01((lifetime - age) / sinkTime) : 1f);
        hole.color = new Color(hole.color.r, hole.color.g, hole.color.b, 0.55f * holeA);

        foreach (var v in vines) UpdateVine(v, sinkStart);

        // 솟아 있는 동안 범위 안 적에게 피해 (적마다 1회)
        hitTimer -= Time.deltaTime;
        if (age > riseTime * 0.4f && age < sinkStart && hitTimer <= 0f)
        {
            hitTimer = 0.1f;
            Vector2 center = basePos + new Vector3(0f, height * 0.45f, 0f);
            foreach (var col in Physics2D.OverlapBoxAll(center, new Vector2(spread + 0.6f, height * 1.05f), 0f))
                TryHit(col);
        }
    }

    private void UpdateVine(Vine v, float sinkStart)
    {
        int n = v.body.Length;

        // 자라는 정도 g (0~1): 튀어나오며 살짝 넘쳤다가 자리 잡고, 끝나면 끝부분부터 들어감
        float t = age - v.delay;
        float g;
        if (t <= 0f) g = 0f;
        else if (t < riseTime) g = EaseOutBack(t / riseTime);
        else g = 1f;
        if (age > sinkStart) g *= 1f - EaseIn(Mathf.Clamp01((age - sinkStart) / sinkTime));

        float visible = g * n;
        float sway = Mathf.Sin(age * 3.2f + v.swayPhase) * 9f + Mathf.Sin(age * 7.1f + v.swayPhase * 2f) * 3f;
        // 막 솟아오를 때 끝이 덜 말렸다가 말림
        float curlAmount = Mathf.Clamp01(t / (riseTime * 1.6f));

        Vector3 p = v.root;
        float angle = v.baseAngle;
        for (int i = 0; i < n; i++)
        {
            float s = i / (n - 1f);
            float seg = Mathf.Clamp01(visible - i); // 이 마디가 보이는 정도 (끝 마디는 부분적으로)
            bool show = seg > 0f;
            v.body[i].enabled = v.outline[i].enabled = v.shine[i].enabled = show;

            if (i > 0)
            {
                angle += (v.bend + sway * s) / n;
                // 줄기가 S자로 굽이침 (각도의 미분 = 사인파)
                angle += v.wave * Mathf.Cos((s * 1.6f + v.wavePhase) * Mathf.PI * 2f) * (Mathf.PI * 2f * 1.6f) / n * 0.25f;
                // 끝부분이 덩굴손처럼 돌돌 말림
                if (s > 0.55f) angle += v.curl * curlAmount * Mathf.Pow((s - 0.55f) / 0.45f, 1.3f) / (n * 0.45f) * 1.3f;
                float rad = angle * Mathf.Deg2Rad;
                p += new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * v.segLen * Mathf.Max(1f, g); // 넘칠 때 살짝 늘어남
            }

            if (!show) continue;
            float w = Mathf.Lerp(v.width, v.width * 0.25f, Mathf.Pow(s, 0.8f)) * (0.4f + 0.6f * seg);
            v.body[i].transform.position = p;
            v.outline[i].transform.position = p;
            v.body[i].transform.localScale = Vector3.one * w * 2f;
            v.outline[i].transform.localScale = Vector3.one * (w * 2f + 0.07f);
            // 밝은 줄: 줄기 왼쪽 위로 살짝 치우친 가는 원
            float nrad = (angle + 90f) * Mathf.Deg2Rad;
            v.shine[i].transform.position = p + new Vector3(Mathf.Cos(nrad), Mathf.Sin(nrad), 0f) * w * 0.45f;
            v.shine[i].transform.localScale = Vector3.one * w * 0.8f;

            // 마디에 달린 잎
            foreach (var leaf in v.leaves)
            {
                if (leaf.segment != i) continue;
                UpdateLeaf(leaf, p, angle, w, seg >= 1f);
            }
        }
        // 아직 안 자란 마디의 잎은 숨김
        foreach (var leaf in v.leaves)
        {
            if (leaf.segment >= Mathf.FloorToInt(visible))
            {
                leaf.body.enabled = false;
                if (age < sinkStart) leaf.shownAt = -1f;
            }
        }
    }

    private void UpdateLeaf(Leaf leaf, Vector3 stemPos, float stemAngle, float stemWidth, bool show)
    {
        leaf.body.enabled = show;
        if (!show) return;
        if (leaf.shownAt < 0f) leaf.shownAt = age;

        // 톡 튀어나오며 커짐 + 살랑거림
        float pop = EaseOutBack(Mathf.Clamp01((age - leaf.shownAt) / 0.18f));
        float flutter = Mathf.Sin(age * 6f + leaf.segment) * 8f;
        float leafAngle = stemAngle + leaf.side * 55f + flutter;
        float rad = leafAngle * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
        float len = leaf.size * pop;
        // 잎 스프라이트의 피벗이 잎자루이므로 줄기 표면에서 바깥으로 뻗음
        Vector3 stalk = stemPos + dir * stemWidth * 0.7f;
        leaf.body.transform.SetPositionAndRotation(stalk, Quaternion.Euler(0f, 0f, leafAngle));
        // 스프라이트 원본이 가로 1 x 세로 0.5 크기
        leaf.body.transform.localScale = new Vector3(len, len, 1f);
    }

    private void TryHit(Collider2D other)
    {
        if (!active || other == null) return;
        var target = other.GetComponentInParent<EnemyScript>();
        if (target == null || hitTargets.Contains(target)) return;
        hitTargets.Add(target);
        target.TakeDamage(CalculateDamage());
        // 보스를 제외한 적은 덩굴에 묶여 잠시 움직이지 못함
        if (!(target is BossScript)) target.Root(rootDuration);
        OnHit(other.bounds.center);
    }

    protected float CalculateDamage()
    {
        return damage;
    }

    protected void OnHit(Vector3 at)
    {
        SkillFx.Shards(at, leafColor, 7, 0.17f, 6f, 0.45f, fxOrder + 4);
        SkillFx.Ring(at, groundColor, 0.4f, 1.8f, 0.3f, fxOrder + 3);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.9f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private static float EaseIn(float x) => x * x;
}
