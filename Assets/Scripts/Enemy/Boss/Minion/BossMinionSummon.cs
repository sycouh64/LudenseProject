using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 보스 그로기 소환 패턴
//
// Execute() (또는 BossAnimManager.PlayGroggy / BossAnimEvent.Groggy)
//  -> Lay_Front -> Laying: 엎드려 있는 동안 보스 몸 뒤(가려진 쪽)에서 Red/Green/Blue 적이 하나씩 생성
//  -> Lay_back(일어남)이 끝나면 적들이 앞으로 나와 체력 바가 뜨고, Walk 애니메이션으로 플레이어에게 이동
//
// 그로기 애니메이션이 어떤 경로로 시작되든(Laying 진입) 이 컴포넌트가 이어받아 처리한다.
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

    [Header("생성 위치 (보스 몸통 범위 기준 비율)")]
    [Tooltip("몸통 가로폭 중 이 비율 안에 나란히 배치")]
    [Range(0f, 1f)]
    [SerializeField] private float spreadX = 0.55f;
    [Tooltip("몸통 아래쪽에서 이 높이 비율 구간에 배치 (발 위치)")]
    [SerializeField] private Vector2 heightRange = new Vector2(0.08f, 0.25f);

    [Header("이벤트")]
    public UnityEvent<BossMinion> onMinionSpawned;
    public UnityEvent onMinionsActivated;

    public IReadOnlyList<BossMinion> AliveMinions => alive;

    private BossAnimationController anim;
    private Collider2D[] bossColliders;
    private SpriteRenderer[] bossRenderers;
    private readonly List<BossMinion> waiting = new List<BossMinion>();
    private readonly List<BossMinion> alive = new List<BossMinion>();
    private Coroutine spawnRoutine;

    void Awake()
    {
        anim = GetComponent<BossAnimationController>();
        bossColliders = GetComponentsInChildren<Collider2D>(true);
        bossRenderers = GetComponentsInChildren<SpriteRenderer>(true);
    }

    void OnEnable() => anim.OnStateEntered += HandleStateEntered;
    void OnDisable() => anim.OnStateEntered -= HandleStateEntered;

    // 그로기 소환 패턴 시작. 대기/걷기 중이 아니면 false
    public bool Execute() => anim.PlayLay(layDuration);

    private void HandleStateEntered(string state)
    {
        if (state == BossAnimStates.Laying)
        {
            if (summonOnLay && spawnRoutine == null) spawnRoutine = StartCoroutine(SpawnRoutine());
        }
        else if (state != BossAnimStates.LayDown && state != BossAnimStates.GetUp && waiting.Count > 0)
        {
            // 일어나기(Lay_back)가 끝남 -> 적 활성화
            ActivateWaiting();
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
            Spawn(order[i], i, order.Count);
            if (i < order.Count - 1 && anim.CurrentState == BossAnimStates.Laying)
                yield return new WaitForSeconds(spawnInterval);
        }
        spawnRoutine = null;

        // 소환하는 사이 이미 일어났다면 바로 활성화
        if (!anim.IsGroggy && waiting.Count > 0) ActivateWaiting();
    }

    private void Spawn(BossMinion prefab, int index, int count)
    {
        Bounds body = BodyBounds();
        float t = count <= 1 ? 0.5f : index / (float)(count - 1);
        float x = body.center.x + (t - 0.5f) * body.size.x * spreadX + Random.Range(-0.2f, 0.2f);
        float y = body.min.y + Random.Range(heightRange.x, heightRange.y) * body.size.y;

        var minion = Instantiate(prefab, new Vector3(x, y, 0f), Quaternion.identity);
        minion.name = prefab.name;
        minion.IgnoreCollisionWith(bossColliders);
        minion.EnterDormant(HiddenSortingOrder());

        waiting.Add(minion);
        alive.Add(minion);
        onMinionSpawned?.Invoke(minion);
    }

    private void ActivateWaiting()
    {
        foreach (var m in waiting)
            if (m != null) m.Activate();
        waiting.Clear();
        alive.RemoveAll(m => m == null);
        onMinionsActivated?.Invoke();
    }

    // 보스 몸 뒤에 숨도록 보스 스프라이트 중 가장 낮은 정렬 순서보다 아래
    private int HiddenSortingOrder()
    {
        int min = int.MaxValue;
        foreach (var r in bossRenderers)
            if (r != null && r.enabled) min = Mathf.Min(min, r.sortingOrder);
        return min == int.MaxValue ? -1 : min - 1;
    }

    private Bounds BodyBounds()
    {
        foreach (var c in bossColliders)
            if (c != null && !c.isTrigger) return c.bounds;
        return new Bounds(transform.position, Vector3.one * 4f);
    }

    [ContextMenu("Test/Execute Summon")] void TestExecute() => Execute();
}
