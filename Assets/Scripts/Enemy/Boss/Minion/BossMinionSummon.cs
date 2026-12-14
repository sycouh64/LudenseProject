using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 보스 그로기 소환 패턴
//
// Execute() (또는 BossAnimManager.PlayGroggy / BossAnimEvent.Groggy)
//  -> Lay_Front -> Laying: 엎드려 있는 동안 보스 몸통 한가운데에 Red/Green/Blue 적이 하나씩 생겨 한 곳에 뭉쳐 숨어 있음
//     (보스보다 뒤에 그려지고, 몸통에 완전히 가려지도록 축소된 채 몸통을 따라다님)
//     엎드려 있는 동안 보스 아래쪽에서 연기가 칙칙 뿜어져 나옴 (적이 생길 때마다 크게 한 번)
//  -> Lay_back(일어남)이 시작되는 순간 플레이어 쪽으로 퍼져 나오며 원래 크기가 되고, 체력 바가 뜬 뒤 플레이어에게 이동
//
// 보스 체력이 hpTriggerRatio(기본 2/3, HP UI 하단 3색 줄의 초록 구간) 이하로 내려가면 자동으로 한 번 발동한다.
// 보스가 처음 일어설 때(StandUp)도 아래쪽에서 흰 연기가 뿜어진다.
// 그로기 애니메이션이 어떤 경로로 시작되든(Laying 진입) 이 컴포넌트가 이어받아 처리한다.
// 소환된 적은 보스와 충돌하지 않는다.
[RequireComponent(typeof(BossAnimationController))]
public class BossMinionSummon : MonoBehaviour
{
    [Header("소환")]
    [SerializeField] private bool summonOnLay = true;
    [SerializeField] private BossMinion[] minionPrefabs;
    [SerializeField] private int countPerPrefab = 1;
    [Tooltip("엎드린 뒤 첫 소환까지 대기")]
    [SerializeField] private float spawnDelay = 0.3f;
    [SerializeField] private float spawnInterval = 0.4f;
    [Tooltip("그로기 유지 시간 (Execute로 시작할 때)")]
    [SerializeField] private float layDuration = 3f;

    [Header("숨기 (보스 몸통 뒤)")]
    [Tooltip("적이 뭉쳐 숨을 몸통 스프라이트. 비우면 '몸통' 이름 또는 가장 큰 스프라이트")]
    [SerializeField] private Renderer hideBehind;
    [Tooltip("숨어 있을 때 적 그림이 몸통 크기의 이 비율 안에 들어가도록 축소")]
    [Range(0.2f, 1f)]
    [SerializeField] private float hiddenFit = 0.7f;
    [Tooltip("뭉쳐 있을 때 서로 살짝 어긋나는 정도")]
    [SerializeField] private float clusterJitter = 0.15f;

    [Header("퍼지기 (일어난 뒤)")]
    [SerializeField] private float spreadDistance = 5.5f;
    [SerializeField] private float spreadTime = 0.6f;
    [Tooltip("플레이어 방향을 중심으로 이 각도(도) 부채꼴 안에 고르게 퍼짐")]
    [SerializeField] private float spreadArc = 150f;

    [Header("연기 (Lay 중 보스 아래쪽에서 칙칙)")]
    [SerializeField] private bool smokeOnLay = true;
    [SerializeField] private Color smokeColor = new Color(0.86f, 0.86f, 0.9f, 0.55f);
    [Tooltip("칙 한 번 사이 간격 (최소, 최대)")]
    [SerializeField] private Vector2 smokeInterval = new Vector2(0.08f, 0.28f);
    [Tooltip("한 번 뿜을 때 연달아 칙칙거릴 확률")]
    [Range(0f, 1f)]
    [SerializeField] private float smokeDoubleChance = 0.45f;
    [SerializeField] private int smokePuffsPerJet = 4;
    [SerializeField] private Vector2 smokeSize = new Vector2(0.6f, 2.4f);
    [SerializeField] private float smokeSpeed = 5f;
    [SerializeField] private float smokeLifetime = 0.75f;
    [Tooltip("보스 전체 폭 중 연기가 나오는 구간 비율")]
    [Range(0f, 1f)]
    [SerializeField] private float smokeWidth = 0.7f;
    [Tooltip("보스 그림 맨 아래에서 이 높이만큼 위에서 연기가 나옴")]
    [SerializeField] private float smokeBottomOffset = 0.6f;

    [Header("체력 조건 발동")]
    [Tooltip("보스 체력이 이 비율 이하로 내려가면 그로기 소환 패턴을 한 번 실행 (UI 하단 3색 줄의 초록 구간 = 2/3)")]
    [SerializeField] private bool triggerByHP = true;
    [Range(0f, 1f)]
    [SerializeField] private float hpTriggerRatio = 2f / 3f;

    [Header("첫 기상 연기 (Sitting -> 일어서기 동안)")]
    [SerializeField] private bool smokeOnStandUp = true;
    [SerializeField] private Color standUpSmokeColor = new Color(1f, 1f, 1f, 0.6f);

    [Header("이벤트")]
    public UnityEvent<BossMinion> onMinionSpawned;
    public UnityEvent onMinionsActivated;

    public IReadOnlyList<BossMinion> AliveMinions => alive;
    public bool HPTriggerDone => !triggerByHP || hpTriggered; // 체력 조건 첫 소환을 이미 했는지

    private BossAnimationController anim;
    private Collider2D[] bossColliders;
    private SpriteRenderer[] bossRenderers;
    private readonly List<BossMinion> waiting = new List<BossMinion>();
    private readonly List<Vector2> waitingJitter = new List<Vector2>();
    private readonly List<BossMinion> alive = new List<BossMinion>();
    private Coroutine spawnRoutine;
    private Coroutine smokeRoutine;
    private Coroutine standUpSmokeRoutine;
    private BossScript bossHealth;
    private bool hpTriggered;

    void Awake()
    {
        anim = GetComponent<BossAnimationController>();
        bossColliders = GetComponentsInChildren<Collider2D>(true);
        bossRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        if (hideBehind == null) hideBehind = FindBodyRenderer();
        bossHealth = GetComponent<BossScript>();
    }

    // 체력이 기준 이하로 내려가면 한 번 발동. 다른 행동 중이라 거부되면 받아줄 때까지 매 프레임 재시도
    void Update()
    {
        if (!triggerByHP || hpTriggered || bossHealth == null || bossHealth.IsDead) return;
        if (bossHealth.MaxHP <= 0f || bossHealth.CurrentHP / bossHealth.MaxHP > hpTriggerRatio) return;
        if (anim.IsGroggy) { hpTriggered = true; return; } // 이미 엎드리는 중이면 그대로 소환됨
        if (Execute()) hpTriggered = true;
    }

    void OnEnable() => anim.OnStateEntered += HandleStateEntered;
    void OnDisable() => anim.OnStateEntered -= HandleStateEntered;

    // 그로기 소환 패턴 시작. 대기/걷기 중이 아니면 false
    public bool Execute() => anim.PlayLay(layDuration);

    private void HandleStateEntered(string state)
    {
        if (state == BossAnimStates.StandUp)
        {
            if (smokeOnStandUp && standUpSmokeRoutine == null) standUpSmokeRoutine = StartCoroutine(StandUpSmokeRoutine());
        }
        else if (state == BossAnimStates.Laying)
        {
            if (summonOnLay && spawnRoutine == null) spawnRoutine = StartCoroutine(SpawnRoutine());
            if (smokeOnLay && smokeRoutine == null) smokeRoutine = StartCoroutine(SmokeRoutine());
        }
        else if (state != BossAnimStates.LayDown && waiting.Count > 0)
        {
            // 일어나기(Lay_back) 시작과 동시에 퍼져 나오기
            SpreadWaiting();
        }
    }

    // 숨어 있는 적들을 몸통 위치에 붙여 둠 (몸통이 애니메이션으로 움직여도 따라감)
    void LateUpdate()
    {
        if (waiting.Count == 0) return;
        Bounds hide = HideBounds();
        for (int i = 0; i < waiting.Count; i++)
        {
            var m = waiting[i];
            if (m == null) continue;
            m.HoldAt((Vector2)hide.center + waitingJitter[i], HiddenScale(m, hide));
        }
    }

    private IEnumerator SpawnRoutine()
    {
        yield return new WaitForSeconds(spawnDelay);

        var order = new List<BossMinion>();
        if (minionPrefabs != null)
            for (int n = 0; n < countPerPrefab; n++)
                foreach (var p in minionPrefabs)
                    if (p != null) order.Add(p);

        for (int i = 0; i < order.Count; i++)
        {
            // 엎드린 동안에만 생성 (중간에 일어나기 시작했으면 나머지는 즉시 생성)
            Spawn(order[i]);
            if (i < order.Count - 1 && anim.CurrentState == BossAnimStates.Laying)
                yield return new WaitForSeconds(spawnInterval);
        }
        spawnRoutine = null;

        // 소환하는 사이 이미 일어나기 시작했다면 바로 퍼지기
        string cur = anim.CurrentState;
        if (cur != BossAnimStates.Laying && cur != BossAnimStates.LayDown && waiting.Count > 0) SpreadWaiting();
    }

    private void Spawn(BossMinion prefab)
    {
        Bounds hide = HideBounds();
        var minion = Instantiate(prefab, hide.center, Quaternion.identity);
        minion.name = prefab.name;
        minion.EnterDormant(BehindSortingOrder(), bossColliders);
        if (smokeOnLay) SpawnSmoke();

        var jitter = Random.insideUnitCircle * clusterJitter;
        minion.HoldAt((Vector2)hide.center + jitter, HiddenScale(minion, hide));

        waiting.Add(minion);
        waitingJitter.Add(jitter);
        alive.Add(minion);
        onMinionSpawned?.Invoke(minion);
    }

    private void SpreadWaiting()
    {
        var list = new List<BossMinion>();
        foreach (var m in waiting)
            if (m != null) list.Add(m);
        waiting.Clear();
        waitingJitter.Clear();

        // 플레이어 쪽을 중심으로 부채꼴로 고르게 나눠 퍼짐 (순서는 섞음)
        Vector2 from = HideBounds().center;
        var playerGo = GameObject.FindWithTag("Player");
        Vector2 toPlayer = playerGo != null ? (Vector2)playerGo.transform.position - from : Vector2.down;
        float centerDeg = toPlayer.sqrMagnitude > 0.01f ? Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg : -90f;

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        for (int i = 0; i < list.Count; i++)
        {
            float t = list.Count <= 1 ? 0.5f : i / (float)(list.Count - 1);
            float deg = centerDeg + (t - 0.5f) * spreadArc + Random.Range(-8f, 8f);
            float rad = deg * Mathf.Deg2Rad;
            var offset = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * spreadDistance * Random.Range(0.85f, 1.1f);
            list[i].Spread(offset, spreadTime);
        }

        if (smokeOnLay && list.Count > 0) SpreadSmoke();

        alive.RemoveAll(m => m == null);
        onMinionsActivated?.Invoke();
    }

    // ───────────── 연기 ─────────────

    // 엎드려 있는 동안 보스 아래쪽 여기저기서 칙, 칙칙 짧게 뿜어짐
    private IEnumerator SmokeRoutine()
    {
        while (anim.CurrentState == BossAnimStates.Laying)
        {
            SmokeJet(Random.Range(-1f, 1f), 1f);
            if (Random.value < smokeDoubleChance)
            {
                yield return new WaitForSeconds(0.07f);
                SmokeJet(Random.Range(-1f, 1f), 0.8f);
            }
            yield return new WaitForSeconds(Random.Range(smokeInterval.x, smokeInterval.y));
        }
        smokeRoutine = null;
    }

    // 처음 일어설 때: 시작하자마자 아래쪽 전체에서 흰 연기가 크게 퍼지고, 일어서는 동안 칙칙 뿜어짐
    private IEnumerator StandUpSmokeRoutine()
    {
        for (int i = 0; i < 5; i++) SmokeJet(Mathf.Lerp(-1f, 1f, i / 4f), 1.3f, standUpSmokeColor);
        BigSmoke(standUpSmokeColor);
        yield return new WaitForSeconds(0.15f);

        while (anim.CurrentState == BossAnimStates.StandUp)
        {
            SmokeJet(Random.Range(-1f, 1f), 1f, standUpSmokeColor);
            if (Random.value < smokeDoubleChance)
            {
                yield return new WaitForSeconds(0.07f);
                SmokeJet(Random.Range(-1f, 1f), 0.8f, standUpSmokeColor);
            }
            yield return new WaitForSeconds(Random.Range(smokeInterval.x, smokeInterval.y));
        }

        // 다 일어선 순간 마무리로 한 번 더
        BigSmoke(standUpSmokeColor);
        standUpSmokeRoutine = null;
    }

    // 보스 아래쪽 한 지점에서 바깥쪽으로 짧게 뿜는 연기 (side: -1 왼쪽 끝 ~ 1 오른쪽 끝)
    private void SmokeJet(float side, float strength) => SmokeJet(side, strength, smokeColor);

    private void SmokeJet(float side, float strength, Color color)
    {
        Bounds b = BossBounds();
        float x = b.center.x + side * b.size.x * smokeWidth * 0.5f;
        var pos = new Vector3(x, b.min.y + smokeBottomOffset, 0f);
        float dirX = Mathf.Abs(side) < 0.15f ? Random.Range(-1f, 1f) : Mathf.Sign(side);
        var dir = new Vector2(dirX, Random.Range(-0.25f, 0.2f));
        BossFx.Burst(pos, dir, Mathf.Max(1, Mathf.RoundToInt(smokePuffsPerJet * strength)), color,
                     smokeSize.x * strength, smokeSize.y * strength, smokeSpeed * strength, 40f, smokeLifetime, SmokeSortingOrder());
    }

    // 적이 하나 생길 때: 아래쪽 가운데에서 크게 푹 퍼짐
    private void SpawnSmoke() => BigSmoke(smokeColor);

    private void BigSmoke(Color color)
    {
        Bounds b = BossBounds();
        var pos = new Vector3(b.center.x, b.min.y + smokeBottomOffset, 0f);
        var c = color;
        c.a = Mathf.Min(1f, c.a * 1.3f);
        BossFx.Burst(pos, Vector2.left, smokePuffsPerJet + 3, c, smokeSize.x * 1.2f, smokeSize.y * 1.4f, smokeSpeed * 1.2f, 70f, smokeLifetime * 1.2f, SmokeSortingOrder());
        BossFx.Burst(pos, Vector2.right, smokePuffsPerJet + 3, c, smokeSize.x * 1.2f, smokeSize.y * 1.4f, smokeSpeed * 1.2f, 70f, smokeLifetime * 1.2f, SmokeSortingOrder());
    }

    // 적들이 퍼져 나올 때: 아래쪽 전체에서 한 번에 크게
    private void SpreadSmoke()
    {
        for (int i = 0; i < 5; i++) SmokeJet(Mathf.Lerp(-1f, 1f, i / 4f), 1.3f);
        SpawnSmoke();
    }

    // 연기는 보스 바로 앞(다리를 살짝 덮음), 체력 바보다는 아래
    private int SmokeSortingOrder()
    {
        int max = int.MinValue;
        foreach (var r in bossRenderers)
            if (r != null && r.enabled) max = Mathf.Max(max, r.sortingOrder);
        return max == int.MinValue ? 50 : Mathf.Min(max + 1, 140);
    }

    // 보스 그림 전체 범위
    private Bounds BossBounds()
    {
        bool found = false;
        Bounds b = default;
        foreach (var r in bossRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!found) { b = r.bounds; found = true; }
            else b.Encapsulate(r.bounds);
        }
        return found ? b : HideBounds();
    }

    // 몸통 크기 안에 들어가는 축소 배율
    private float HiddenScale(BossMinion m, Bounds hide)
    {
        var size = m.VisualSize;
        if (size.x <= 0f || size.y <= 0f) return 0.5f;
        float s = Mathf.Min(hide.size.x * hiddenFit / size.x, hide.size.y * hiddenFit / size.y);
        return Mathf.Clamp(s, 0.05f, 1f);
    }

    // 항상 보스 스프라이트 중 가장 낮은 정렬 순서보다 아래 (보스 뒤)
    private int BehindSortingOrder()
    {
        int min = int.MaxValue;
        foreach (var r in bossRenderers)
            if (r != null && r.enabled) min = Mathf.Min(min, r.sortingOrder);
        return min == int.MaxValue ? -1 : min - 1;
    }

    private Bounds HideBounds()
    {
        if (hideBehind != null) return hideBehind.bounds;
        foreach (var c in bossColliders)
            if (c != null && !c.isTrigger) return c.bounds;
        return new Bounds(transform.position, Vector3.one * 4f);
    }

    private Renderer FindBodyRenderer()
    {
        Renderer best = null;
        float bestArea = 0f;
        foreach (var r in bossRenderers)
        {
            if (r == null) continue;
            if (r.name == "몸통") return r;
            float area = r.bounds.size.x * r.bounds.size.y;
            if (area > bestArea) { bestArea = area; best = r; }
        }
        return best;
    }

    [ContextMenu("Test/Execute Summon")] void TestExecute() => Execute();
}
