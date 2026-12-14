using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 보스 발사 공격
//
// Execute() 호출 (또는 BossAnimManager.PlayLaunch / BossAnimEvent.Launch)
//  -> Launch_Pre -> Launch_Shot을 shotCount번 반복
//  -> 매 반복의 반동 시점에 왼팔 물감통에서 검은 구체 발사 + 흰 안개 이펙트
//  -> 구체는 하늘로 날아가 화면 밖에서 사라짐
//  -> 모든 구체가 사라지면 플레이어 주변에 붉은 위험 표시가 생겨 커지고, 다 커지면 그 자리에 구체가 떨어져 피해
//
// 발사 애니메이션이 어떤 경로로 시작되든(LaunchCharge 상태 진입) 이 컴포넌트가 이어받아 처리한다.
//
// 자동 발동: 플레이어와의 거리가 triggerDistance 이상이면 발사 (쿨타임 적용). 보스가 화면 밖이어도 발사함
//  (requireOnScreen을 켜면 예전처럼 보스가 화면 안에 있을 때만 발사)
[RequireComponent(typeof(BossAnimationController))]
public class BossLaunchAttack : MonoBehaviour
{
    [Header("자동 발동")]
    [SerializeField] private bool autoTrigger = true;
    [Tooltip("플레이어가 이 거리 이상 떨어지면 발사")]
    [SerializeField] private float triggerDistance = 9f;
    [Tooltip("한 번 발사가 끝난 뒤 다시 자동 발사할 수 있을 때까지 시간")]
    [SerializeField] private float autoCooldown = 6f;
    [Tooltip("켜면 보스(몸통과 물감통)가 화면 안에 있을 때만 자동 발사")]
    [SerializeField] private bool requireOnScreen = false;
    [Tooltip("화면 안 판정 여유 (화면 가장자리에서 이만큼 안쪽이어야 함)")]
    [SerializeField] private float screenMargin = 0.5f;
    [Tooltip("발사 자세에서 물감통이 올라가는 높이. 이만큼 위까지 화면 안이어야 발사")]
    [SerializeField] private float muzzleRaiseHeight = 2.5f;

    [Header("발사")]
    [Tooltip("Launch_Shot 반복 횟수 = 발사 구체 수")]
    [SerializeField] private int shotCount = 5;
    [Tooltip("Launch_Shot 클립에서 구체가 나가는 시점 (0~1). 반동은 0~0.16 구간")]
    [Range(0f, 0.9f)]
    [SerializeField] private float shotPoint = 0.04f;
    [Tooltip("물감통이 달린 본 (보스 기준 경로)")]
    [SerializeField] private string muzzleBonePath = "left_leg/left_hand_1/left_hand_2";
    [Tooltip("본 로컬 좌표 기준 물감통 입구 위치")]
    [SerializeField] private Vector2 muzzleLocalOffset = new Vector2(1.3f, 0f);
    [SerializeField] private float orbDiameter = 1.1f;
    [SerializeField] private float orbSpeed = 45f;
    [SerializeField] private float orbAcceleration = 90f;
    [Tooltip("물감통 방향과 위쪽 방향 섞는 비율 (0: 물감통 방향, 1: 수직 위)")]
    [Range(0f, 1f)]
    [SerializeField] private float launchUpBias = 0.75f;
    [SerializeField] private float launchSpreadDegrees = 12f;

    [Header("안개 이펙트")]
    [SerializeField] private int mistPuffCount = 9;
    [SerializeField] private Color mistColor = new Color(1f, 1f, 1f, 0.8f);

    [Header("낙하")]
    [Tooltip("마지막 구체가 화면 밖으로 나간 뒤 첫 위험 표시까지 대기")]
    [SerializeField] private float strikeDelay = 0.4f;
    [Tooltip("위험 표시 생성 간격")]
    [SerializeField] private float strikeInterval = 0.35f;
    [Tooltip("첫 번째 낙하는 플레이어 위치, 나머지는 이 반경 안에서 무작위")]
    [SerializeField] private float strikeScatterRadius = 5f;
    [Tooltip("낙하 지점끼리 최소 간격")]
    [SerializeField] private float strikeMinSpacing = 2.8f;
    [SerializeField] private BossLaunchStrike.Settings strike = new BossLaunchStrike.Settings
    {
        radius = 2.2f,
        damage = 15f,
        warnStartScale = 0.12f,
        warnGrowTime = 1.2f,
        fallTime = 0.45f,
        orbDiameter = 2.2f,
        warnColor = new Color(1f, 0.12f, 0.1f, 0.35f),
        groundSortingOrder = 5,
        orbSortingOrder = 200,
    };

    [Header("정렬 순서")]
    [SerializeField] private int orbSortingOrder = 200;
    [SerializeField] private int mistSortingOrder = 210;

    [Header("디버그")]
    [SerializeField] private bool drawMuzzleGizmo = true;

    [Header("이벤트")]
    public UnityEvent<int> onShot;          // 구체 발사 (몇 번째인지, 0부터)
    public UnityEvent onAllOrbsGone;        // 모든 구체가 화면 밖으로 나감
    public UnityEvent<Vector2> onStrikeWarn; // 위험 표시 생성 위치
    public UnityEvent<bool> onStrikeImpact;  // 낙하 (플레이어 명중 여부)
    public UnityEvent onAttackFinished;     // 마지막 낙하까지 끝남

    public bool IsAttacking { get; private set; }

    // 거리 조건 자동 발사 켜기/끄기 (2페이즈부터는 BossPatternSelector가 끄고 직접 발사)
    public bool AutoTrigger { get => autoTrigger; set => autoTrigger = value; }

    private BossAnimationController anim;
    private Transform muzzleBone;
    private int shotsFired;
    private int lastShotLoop;
    private int orbsAlive;
    private bool shooting;
    private Coroutine strikeRoutine;
    private readonly List<Vector2> strikePoints = new List<Vector2>();
    private float nextAutoTime;
    private Collider2D bodyCollider;
    private PlayerHealth player;

    void Awake()
    {
        anim = GetComponent<BossAnimationController>();
        bodyCollider = GetComponent<Collider2D>();
        muzzleBone = transform.Find(muzzleBonePath);
        if (muzzleBone == null)
            Debug.LogWarning($"[BossLaunchAttack] 물감통 본을 찾지 못함: {muzzleBonePath}. 보스 위치에서 발사");
    }

    void OnEnable() => anim.OnStateEntered += HandleStateEntered;
    void OnDisable() => anim.OnStateEntered -= HandleStateEntered;

    // ───────────── 외부 호출 ─────────────

    // 발사 공격 시작. 대기/걷기 중이 아니면 false
    public bool Execute()
    {
        if (IsAttacking) return false;
        return anim.PlayLaunch();
    }

    // 보스 몸통 중심 (콜라이더 기준)
    public Vector2 BodyCenter => bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;

    public float DistanceToPlayer
    {
        get
        {
            if (player == null) player = FindAnyObjectByType<PlayerHealth>();
            return player != null ? Vector2.Distance(BodyCenter, player.transform.position) : 0f;
        }
    }

    // 자동 발사 조건: 깨어있고 다른 행동 중이 아님 + 플레이어가 멀리 있음 (+ requireOnScreen이면 보스가 화면 안)
    public bool CanAutoLaunch()
    {
        if (!anim.IsAwake || anim.IsBusy) return false;
        if (player == null) player = FindAnyObjectByType<PlayerHealth>();
        if (player == null) return false;
        if (DistanceToPlayer < triggerDistance) return false;
        return !requireOnScreen || IsBossOnScreen();
    }

    // 몸통 중심과 (발사 자세로 올라간) 물감통 입구가 모두 카메라 안에 있는지
    public bool IsBossOnScreen()
    {
        var cam = Camera.main;
        if (cam == null) return true;
        Vector3 muzzle = MuzzlePosition + Vector3.up * muzzleRaiseHeight;
        return InView(cam, BodyCenter) && InView(cam, muzzle);
    }

    private bool InView(Camera cam, Vector3 worldPos)
    {
        if (cam.orthographic)
        {
            float h = cam.orthographicSize - screenMargin;
            float w = cam.orthographicSize * cam.aspect - screenMargin;
            Vector3 c = cam.transform.position;
            return Mathf.Abs(worldPos.x - c.x) <= w && Mathf.Abs(worldPos.y - c.y) <= h;
        }
        Vector3 v = cam.WorldToViewportPoint(worldPos);
        return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
    }

    // 물감통 입구 월드 좌표
    public Vector3 MuzzlePosition
    {
        get
        {
            if (muzzleBone == null) return transform.position;
            return muzzleBone.TransformPoint(muzzleLocalOffset);
        }
    }

    // 물감통이 향하는 방향 (본의 x축)
    public Vector2 MuzzleDirection => muzzleBone != null ? (Vector2)muzzleBone.right : Vector2.up;

    // ───────────── 진행 ─────────────

    private void HandleStateEntered(string state)
    {
        if (state == BossAnimStates.LaunchCharge && !shooting)
        {
            BeginShooting();
        }
        else if (shooting && state != BossAnimStates.LaunchCharge && state != BossAnimStates.LaunchShot)
        {
            // 발사 동작이 끝남 (또는 중간에 끊김)
            shooting = false;
            if (orbsAlive <= 0 && shotsFired > 0) StartStrikes();
        }
    }

    private void BeginShooting()
    {
        if (strikeRoutine != null) StopCoroutine(strikeRoutine);
        strikeRoutine = null;
        IsAttacking = true;
        shooting = true;
        shotsFired = 0;
        lastShotLoop = -1;
        orbsAlive = 0;
    }

    void Update()
    {
        if (autoTrigger && !IsAttacking && Time.time >= nextAutoTime && CanAutoLaunch())
        {
            Execute();
        }

        if (!shooting || anim.CurrentState != BossAnimStates.LaunchShot) return;

        float nt = anim.CurrentNormalizedTime;
        int loop = Mathf.FloorToInt(nt);
        float frac = nt - loop;

        if (loop > lastShotLoop && frac >= shotPoint && shotsFired < shotCount)
        {
            lastShotLoop = loop;
            Shoot();
            // 마지막 발사면 이번 반복이 끝난 뒤 Idle로
            if (shotsFired >= shotCount) anim.ReleaseLaunch();
        }
    }

    private void Shoot()
    {
        int index = shotsFired++;
        Vector3 muzzle = MuzzlePosition;
        Vector2 bucketDir = MuzzleDirection;

        Vector2 dir = Vector2.Lerp(bucketDir, Vector2.up, launchUpBias).normalized;
        dir = Quaternion.Euler(0, 0, UnityEngine.Random.Range(-launchSpreadDegrees, launchSpreadDegrees) * 0.5f) * dir;

        var sr = BossFx.CreateSprite("LaunchOrb", BossFx.OrbSprite, muzzle, orbDiameter, Color.white, orbSortingOrder);
        var orb = sr.gameObject.AddComponent<BossLaunchOrb>();
        orb.Init(dir * orbSpeed, orbAcceleration, orbSortingOrder - 1);
        orb.OnExitScreen += HandleOrbExit;
        orbsAlive++;

        // 물감통에서 터지는 흰 안개: 발사 방향으로 강하게 + 주변으로 약하게
        BossFx.Burst(muzzle, dir, mistPuffCount, mistColor, orbDiameter * 0.7f, orbDiameter * 2.6f,
                     7f, 70f, 0.6f, mistSortingOrder);
        BossFx.Burst(muzzle, bucketDir, Mathf.Max(2, mistPuffCount / 3), mistColor * new Color(1, 1, 1, 0.6f),
                     orbDiameter * 0.5f, orbDiameter * 2f, 3f, 200f, 0.8f, mistSortingOrder);

        onShot?.Invoke(index);
    }

    private void HandleOrbExit(BossLaunchOrb orb)
    {
        orbsAlive = Mathf.Max(0, orbsAlive - 1);
        if (orbsAlive == 0 && !shooting && shotsFired > 0) StartStrikes();
    }

    private void StartStrikes()
    {
        if (strikeRoutine != null) return;
        onAllOrbsGone?.Invoke();
        strikeRoutine = StartCoroutine(StrikeRoutine(shotsFired));
    }

    private IEnumerator StrikeRoutine(int count)
    {
        yield return new WaitForSeconds(strikeDelay);
        strikePoints.Clear();
        int remaining = count;

        for (int i = 0; i < count; i++)
        {
            Vector2 point = PickStrikePoint(i);
            strikePoints.Add(point);
            var s = BossLaunchStrike.Spawn(point, strike);
            s.OnImpact += (_, hit) =>
            {
                onStrikeImpact?.Invoke(hit);
                remaining--;
                if (remaining <= 0) FinishAttack();
            };
            onStrikeWarn?.Invoke(point);
            if (i < count - 1) yield return new WaitForSeconds(strikeInterval);
        }
        strikeRoutine = null;
    }

    private void FinishAttack()
    {
        IsAttacking = false;
        nextAutoTime = Time.time + autoCooldown;
        shotsFired = 0;
        onAttackFinished?.Invoke();
    }

    // 첫 번째는 플레이어 현재 위치, 나머지는 플레이어 주변 (서로 너무 겹치지 않게)
    private Vector2 PickStrikePoint(int index)
    {
        var player = FindAnyObjectByType<PlayerHealth>();
        Vector2 center = player != null ? (Vector2)player.transform.position : (Vector2)transform.position;
        if (index == 0) return center;

        Vector2 best = center;
        float bestDist = -1f;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 p = center + UnityEngine.Random.insideUnitCircle * strikeScatterRadius;
            float nearest = float.MaxValue;
            foreach (var q in strikePoints) nearest = Mathf.Min(nearest, Vector2.Distance(p, q));
            if (nearest >= strikeMinSpacing) return p;
            if (nearest > bestDist) { bestDist = nearest; best = p; }
        }
        return best;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawMuzzleGizmo) return;
        var bone = muzzleBone != null ? muzzleBone : transform.Find(muzzleBonePath);
        if (bone == null) return;
        Vector3 p = bone.TransformPoint(muzzleLocalOffset);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(p, orbDiameter * 0.5f);
        Gizmos.DrawLine(p, p + bone.right * 1.5f);

        // 자동 발사 거리
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Vector3 c = bodyCollider != null ? bodyCollider.bounds.center : (GetComponent<Collider2D>() is Collider2D col ? col.bounds.center : transform.position);
        Gizmos.DrawWireSphere(c, triggerDistance);
    }

    [ContextMenu("Test/Execute Launch")] void TestExecute() => Execute();
}
