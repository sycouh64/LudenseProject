using System;
using UnityEngine;

// 보스(PaintBot)가 이동 범위 안에서 무작위 지점을 골라 왔다갔다 하는 컴포넌트
//
// 흐름: 대기(Idle) -> 목표 지점 선택 -> Walk_Pre_(Right/Left)(걷기 시작) -> Walk_(Right/Left)_Loop 반복하며 이동 -> 도착 -> 대기 ...
//  - 좌우반전 대신 목표 방향에 맞는 걷기 클립(오른쪽/왼쪽)을 재생한다.
//  - 거의 위아래로만 움직일 때는 직전 방향을 유지한다 (verticalDirectionThreshold).
//  - 이동은 걷기 루프(Walk) 상태에서만 한다. Walk_Pre 동안은 제자리에서 걷기 준비 동작만 재생.
//  - 공격/그로기/피격 등 다른 행동이 시작되면 이동을 멈추고, 행동이 끝나면 다시 배회한다.
//  - 기믹 스크립트는 Pause()/Resume()으로 배회를 멈추거나, MoveTo()로 원하는 지점까지 걷게 할 수 있다.
[RequireComponent(typeof(BossAnimManager))]
public class BossWander : MonoBehaviour
{
    public enum WanderState { Inactive, Waiting, Walking }

    [Header("이동")]
    [SerializeField] private float moveSpeed = 3f;
    [Tooltip("목표 지점에 이만큼 가까워지면 도착으로 처리")]
    [SerializeField] private float arriveDistance = 0.1f;
    [Tooltip("새 목표 지점은 현재 위치에서 최소 이만큼 떨어진 곳으로 고름")]
    [SerializeField] private float minMoveDistance = 3f;
    [Tooltip("목표까지 이 시간 안에 못 가면(벽 등에 막힘) 포기하고 새 지점 선택")]
    [SerializeField] private float maxWalkTime = 8f;
    [Tooltip("목표까지의 x 거리가 이 값보다 작으면(거의 위아래 이동) 걷기 방향을 바꾸지 않음")]
    [SerializeField] private float verticalDirectionThreshold = 0.5f;

    [Header("대기")]
    [Tooltip("도착 후 다음 이동까지 대기 시간 (최소, 최대)")]
    [SerializeField] private Vector2 waitTimeRange = new Vector2(1f, 2.5f);

    [Header("이동 범위 (월드 좌표)")]
    [Tooltip("켜면 시작 위치를 범위 중심으로 사용")]
    [SerializeField] private bool centerOnStartPosition = true;
    [SerializeField] private Vector2 areaCenter = Vector2.zero;
    [SerializeField] private Vector2 areaSize = new Vector2(16f, 6f);

    [Header("시작")]
    [Tooltip("보스가 일어나면(Sitting_Idle 종료) 자동으로 배회 시작")]
    [SerializeField] private bool startWhenAwakened = true;

    public event Action<Vector2> OnTargetChosen; // 새 목표 지점 결정
    public event Action OnArrived;               // 목표 지점 도착

    public WanderState State => state;
    public bool IsPaused => paused;
    public Vector2 Target => target;
    public Rect Area => new Rect(areaCenter - areaSize * 0.5f, areaSize);

    private BossAnimManager anim;
    private Rigidbody2D rb;
    private EnemyScript enemy;
    private WanderState state = WanderState.Inactive;
    private bool paused;
    private Vector2 target;
    private float waitTimer;
    private float walkTimer;
    private Vector2 pendingMove;

    void Awake()
    {
        anim = GetComponent<BossAnimManager>();
        rb = GetComponent<Rigidbody2D>();
        enemy = GetComponent<EnemyScript>();
        if (centerOnStartPosition) areaCenter = transform.position;
    }

    void OnEnable()
    {
        anim.onAwakened.AddListener(HandleAwakened);
    }

    void OnDisable()
    {
        anim.onAwakened.RemoveListener(HandleAwakened);
        if (state == WanderState.Walking) anim.StopWalk();
        state = WanderState.Inactive;
    }

    private void HandleAwakened()
    {
        if (startWhenAwakened) StartWander();
    }

    // ───────────── 외부 제어 ─────────────

    // 배회 시작 (보스가 깨어있어야 실제로 움직임)
    public void StartWander()
    {
        paused = false;
        EnterWaiting(RandomWait());
    }

    // 배회 정지 (기믹 수행 등). 걷던 중이면 멈춤
    public void Pause()
    {
        paused = true;
        if (state == WanderState.Walking) anim.StopWalk();
        if (state != WanderState.Inactive) state = WanderState.Waiting;
    }

    public void Resume()
    {
        if (state == WanderState.Inactive) state = WanderState.Waiting;
        paused = false;
    }

    // 지정한 지점까지 걸어감 (기믹 위치 이동 등). 도착하면 OnArrived 후 일반 배회 계속
    public void MoveTo(Vector2 point)
    {
        paused = false;
        BeginWalk(ClampToArea(point));
    }

    // ───────────── 동작 ─────────────

    void Update()
    {
        pendingMove = Vector2.zero;
        if (paused || state == WanderState.Inactive) return;

        // 공격/그로기/피격 중이면 이동 중단, 끝나면 대기부터 다시
        if (!anim.IsAwake || anim.IsBusy)
        {
            if (state == WanderState.Walking)
            {
                EnterWaiting(RandomWait());
            }
            return;
        }

        switch (state)
        {
            case WanderState.Waiting:
                waitTimer -= Time.deltaTime;
                if (waitTimer <= 0f) BeginWalk(PickRandomPoint());
                break;

            case WanderState.Walking:
                UpdateWalking();
                break;
        }
    }

    void FixedUpdate()
    {
        if (rb != null && pendingMove != Vector2.zero)
        {
            rb.MovePosition(rb.position + pendingMove);
            pendingMove = Vector2.zero;
        }
    }

    private void UpdateWalking()
    {
        Vector2 pos = CurrentPosition();
        Vector2 toTarget = target - pos;

        walkTimer += Time.deltaTime;
        if (toTarget.magnitude <= arriveDistance || walkTimer > maxWalkTime)
        {
            Arrive();
            return;
        }

        // Walk_Pre 재생 중에는 제자리, 걷기 루프에서만 이동
        if (!BossAnimStates.IsWalkLoop(anim.CurrentState)) return;

        // 빙결 등 디버프로 느려지면 속도 반영
        float speed = moveSpeed * SpeedMultiplier();
        Vector2 step = Vector2.ClampMagnitude(toTarget.normalized * speed * Time.deltaTime, toTarget.magnitude);

        if (rb != null) pendingMove += step;
        else transform.position += (Vector3)step;
    }

    private void BeginWalk(Vector2 point)
    {
        target = point;
        walkTimer = 0f;
        state = WanderState.Walking;

        float dx = point.x - CurrentPosition().x;
        bool started = Mathf.Abs(dx) >= verticalDirectionThreshold ? anim.StartWalk(dx) : anim.StartWalk();
        if (!started)
        {
            // 아직 걸을 수 없는 상태면 잠시 후 재시도
            EnterWaiting(0.2f);
            return;
        }
        OnTargetChosen?.Invoke(target);
    }

    private void Arrive()
    {
        anim.StopWalk();
        EnterWaiting(RandomWait());
        OnArrived?.Invoke();
    }

    private void EnterWaiting(float wait)
    {
        if (state == WanderState.Walking) anim.StopWalk();
        state = WanderState.Waiting;
        waitTimer = wait;
    }

    private float RandomWait()
    {
        return UnityEngine.Random.Range(Mathf.Min(waitTimeRange.x, waitTimeRange.y), Mathf.Max(waitTimeRange.x, waitTimeRange.y));
    }

    // 범위 안에서 현재 위치와 충분히 떨어진 무작위 지점
    private Vector2 PickRandomPoint()
    {
        Rect area = Area;
        Vector2 pos = CurrentPosition();
        Vector2 best = pos;
        float bestDist = -1f;

        for (int i = 0; i < 10; i++)
        {
            var p = new Vector2(UnityEngine.Random.Range(area.xMin, area.xMax), UnityEngine.Random.Range(area.yMin, area.yMax));
            float d = Vector2.Distance(p, pos);
            if (d >= minMoveDistance) return p;
            if (d > bestDist) { best = p; bestDist = d; }
        }
        return best; // 범위가 좁아 조건을 못 맞추면 가장 먼 후보
    }

    private Vector2 ClampToArea(Vector2 p)
    {
        Rect area = Area;
        return new Vector2(Mathf.Clamp(p.x, area.xMin, area.xMax), Mathf.Clamp(p.y, area.yMin, area.yMax));
    }

    // EnemyScript(BossScript)의 현재 속도 비율 (디버프 감속 반영). 없으면 1
    private float SpeedMultiplier()
    {
        if (enemy == null || enemy.originalSpeed <= 0f) return 1f;
        return Mathf.Max(0f, enemy.currentSpeed / enemy.originalSpeed);
    }

    private Vector2 CurrentPosition() => rb != null ? rb.position : (Vector2)transform.position;

    // 씬 뷰에서 이동 범위와 목표 지점 표시
    void OnDrawGizmosSelected()
    {
        Vector2 center = (!Application.isPlaying && centerOnStartPosition) ? (Vector2)transform.position : areaCenter;
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.8f);
        Gizmos.DrawWireCube(center, areaSize);

        if (Application.isPlaying && state == WanderState.Walking)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, target);
            Gizmos.DrawWireSphere(target, 0.3f);
        }
    }

    [ContextMenu("Test/Start Wander")] void TestStart() => StartWander();
    [ContextMenu("Test/Pause")] void TestPause() => Pause();
    [ContextMenu("Test/Resume")] void TestResume() => Resume();
}
