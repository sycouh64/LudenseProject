using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 애니메이터 파라미터 이름
public static class BossAnimParams
{
    public const string Wake = "Wake";
    public const string IsWalking = "IsWalking";
    public const string Launch = "Launch";
    public const string LaunchHold = "LaunchHold"; // true인 동안 LaunchShot 반복
    public const string Swallow = "Swallow";
    public const string SwallowHold = "SwallowHold"; // true인 동안 SwallowSuck(Swallow_jjuap) 반복
    public const string Lay = "Lay";
    public const string GetUp = "GetUp";
    public const string Hit = "Hit";
}

// 애니메이터 상태 이름
public static class BossAnimStates
{
    public const string Sitting = "Sitting";
    public const string StandUp = "StandUp"; // Sitting_Idle 재생 (일어서기)
    public const string Idle = "Idle";
    public const string WalkStart = "WalkStart";
    public const string Walk = "Walk";
    public const string LaunchCharge = "LaunchCharge";
    public const string LaunchShot = "LaunchShot";
    public const string SwallowCharge = "SwallowCharge";
    public const string SwallowSuck = "SwallowSuck";
    public const string LayDown = "LayDown";
    public const string Laying = "Laying";
    public const string GetUp = "GetUp";
    public const string Hit = "Hit";

    public static readonly string[] All =
    {
        Sitting, StandUp, Idle, WalkStart, Walk, LaunchCharge, LaunchShot,
        SwallowCharge, SwallowSuck, LayDown, Laying, GetUp, Hit
    };
}

[RequireComponent(typeof(Animator))]
public class BossAnimationController : MonoBehaviour
{
    // 보스(PaintBot) 애니메이션 제어
    // AI/패턴 스크립트는 이 컴포넌트의 함수만 호출하고, 이벤트를 구독해서 타이밍을 맞춘다.

    [Header("그로기")]
    [SerializeField] private float defaultLayDuration = 3f; // Lay 후 자동으로 일어나기까지 시간 (0 이하면 수동)

    [Header("흡입")]
    [SerializeField] private float defaultSwallowDuration = 3f; // Swallow_jjuap 반복 시간 (0 이하면 ReleaseSwallow() 직접 호출 필요)

    [Header("디버그")]
    [SerializeField] private bool logStateChanges = false; // 상태 전환/행동 요청을 콘솔에 출력

    public event Action<string> OnStateEntered; // 모든 상태 진입
    public event Action OnStandUpStart;         // Sitting_Idle(일어서기) 재생 시작
    public event Action OnAwakened;             // 일어서기가 끝나고 처음 Idle 도달 (전투 행동 가능)
    public event Action OnLaunchShot;           // 발사 순간 (투사체 생성 타이밍)
    public event Action OnSwallowSuck;          // 흡입 순간 (빨아들이기 판정 타이밍)
    public event Action OnGroggyStart;          // 엎드린 상태 시작
    public event Action OnActionFinished;       // 공격/그로기/피격이 끝나고 Idle로 복귀

    public string CurrentState { get; private set; }
    // 현재 상태의 normalizedTime (반복 상태면 정수부 = 반복 횟수)
    public float CurrentNormalizedTime => anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
    public bool IsInTransition => anim.IsInTransition(0);
    public bool IsAwake => CurrentState != null && CurrentState != BossAnimStates.Sitting && CurrentState != BossAnimStates.StandUp;
    public bool IsBusy => pendingAction != null || !(CurrentState == BossAnimStates.Idle || CurrentState == BossAnimStates.Walk || CurrentState == BossAnimStates.WalkStart);
    public bool IsGroggy => CurrentState == BossAnimStates.LayDown || CurrentState == BossAnimStates.Laying || CurrentState == BossAnimStates.GetUp;

    private Animator anim;
    private Vector3 originalScale;
    private readonly Dictionary<int, string> stateByHash = new Dictionary<int, string>();
    private int lastStateHash;
    private Coroutine getUpRoutine;
    private Coroutine swallowRoutine;

    // 트리거를 걸었지만 아직 상태가 바뀌지 않은 행동 (같은 프레임 중복 입력 방지)
    private const float PendingTimeout = 0.5f;
    private static readonly string[] ActionTriggers =
    {
        BossAnimParams.Launch, BossAnimParams.Swallow, BossAnimParams.Lay, BossAnimParams.Hit
    };
    private string pendingAction;
    private float pendingTime;

    void Awake()
    {
        anim = GetComponent<Animator>();
        originalScale = transform.localScale;

        foreach (string state in BossAnimStates.All)
        {
            stateByHash[Animator.StringToHash("Base Layer." + state)] = state;
        }
    }

    void Update()
    {
        // 상태 변경 감지 후 이벤트 발생
        int hash = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
        if (hash == lastStateHash)
        {
            // 트리거가 소비되지 않고 남아있으면 나중에 엉뚱하게 발동하지 않도록 정리
            if (pendingAction != null && !anim.IsInTransition(0) && Time.time - pendingTime > PendingTimeout)
            {
                anim.ResetTrigger(pendingAction);
                pendingAction = null;
            }
            return;
        }

        string previous = CurrentState;
        lastStateHash = hash;
        stateByHash.TryGetValue(hash, out string current);
        CurrentState = current;

        // 요청한 행동의 상태에 실제로 들어갔을 때만 처리 완료
        // (WalkStart -> Walk 같은 다른 전환으로는 해제하지 않음)
        if (pendingAction != null && current == ActionEntryState(pendingAction))
        {
            pendingAction = null;
        }

        // 발사 동작이 끝났거나 끊겼으면 반복 플래그 정리 (다음 발사가 바로 끝나지 않도록)
        if (current != BossAnimStates.LaunchCharge && current != BossAnimStates.LaunchShot)
        {
            anim.SetBool(BossAnimParams.LaunchHold, false);
        }
        if (current != BossAnimStates.SwallowCharge && current != BossAnimStates.SwallowSuck)
        {
            anim.SetBool(BossAnimParams.SwallowHold, false);
        }

        if (logStateChanges) Debug.Log($"[BossAnim] {Time.time:F2} {previous} -> {current}");
        OnStateEntered?.Invoke(current);

        switch (current)
        {
            case BossAnimStates.StandUp:
                OnStandUpStart?.Invoke();
                break;
            case BossAnimStates.LaunchShot:
                OnLaunchShot?.Invoke();
                break;
            case BossAnimStates.SwallowSuck:
                OnSwallowSuck?.Invoke();
                break;
            case BossAnimStates.Laying:
                OnGroggyStart?.Invoke();
                break;
            case BossAnimStates.Idle:
                if (previous == BossAnimStates.StandUp)
                    OnAwakened?.Invoke();
                else if (previous != null && previous != BossAnimStates.Walk && previous != BossAnimStates.WalkStart && previous != BossAnimStates.StandUp)
                    OnActionFinished?.Invoke();
                break;
        }
    }

    // 앉아있는 보스를 깨움: Sitting_Idle(일어서기) 재생 후 Idle
    public bool WakeUp()
    {
        if (CurrentState != BossAnimStates.Sitting) return false;
        anim.SetTrigger(BossAnimParams.Wake);
        return true;
    }

    public void SetWalking(bool walking)
    {
        anim.SetBool(BossAnimParams.IsWalking, walking);
    }

    // x 방향(양수: 오른쪽, 음수: 왼쪽)을 바라보게 함. 원본 클립이 오른쪽 기준
    public void Face(float x)
    {
        if (Mathf.Approximately(x, 0f)) return;
        float sign = Mathf.Sign(x);
        transform.localScale = new Vector3(Mathf.Abs(originalScale.x) * sign, originalScale.y, originalScale.z);
    }

    public void FaceTarget(Vector3 targetPosition)
    {
        Face(targetPosition.x - transform.position.x);
    }

    // 발사: Launch_Pre -> Launch_Shot 반복. ReleaseLaunch()를 호출하면 현재 반복이 끝난 뒤 Idle로 복귀
    public bool PlayLaunch()
    {
        if (!FireAction(BossAnimParams.Launch)) return false;
        anim.SetBool(BossAnimParams.LaunchHold, true);
        return true;
    }

    public void ReleaseLaunch()
    {
        anim.SetBool(BossAnimParams.LaunchHold, false);
    }

    // 흡입: Swallow_Pre -> Swallow_jjuap 반복. duration 동안 반복한 뒤 현재 반복이 끝나면 Idle로 복귀
    // (0 이하면 ReleaseSwallow() 호출 전까지 계속 반복)
    public bool PlaySwallow(float duration = -1f)
    {
        if (!FireAction(BossAnimParams.Swallow)) return false;
        anim.SetBool(BossAnimParams.SwallowHold, true);

        if (duration < 0f) duration = defaultSwallowDuration;
        if (swallowRoutine != null) StopCoroutine(swallowRoutine);
        swallowRoutine = duration > 0f ? StartCoroutine(ReleaseSwallowAfter(duration)) : null;
        return true;
    }

    public void ReleaseSwallow()
    {
        if (swallowRoutine != null)
        {
            StopCoroutine(swallowRoutine);
            swallowRoutine = null;
        }
        anim.SetBool(BossAnimParams.SwallowHold, false);
    }

    private IEnumerator ReleaseSwallowAfter(float duration)
    {
        // 흡입 반복 상태에 도달한 뒤부터 시간 측정 (도중에 끊기면 종료)
        float wait = 0f;
        while (CurrentState != BossAnimStates.SwallowSuck)
        {
            wait += Time.deltaTime;
            if (wait > 2f) { swallowRoutine = null; yield break; }
            yield return null;
        }
        yield return new WaitForSeconds(duration);
        swallowRoutine = null;
        anim.SetBool(BossAnimParams.SwallowHold, false);
    }

    // 그로기 시작. duration 후 자동으로 일어남 (0 이하면 GetUp() 직접 호출 필요)
    public bool PlayLay(float duration = -1f)
    {
        if (!FireAction(BossAnimParams.Lay)) return false;
        anim.ResetTrigger(BossAnimParams.GetUp);

        if (duration < 0f) duration = defaultLayDuration;
        if (getUpRoutine != null) StopCoroutine(getUpRoutine);
        if (duration > 0f) getUpRoutine = StartCoroutine(GetUpAfter(duration));
        return true;
    }

    public void GetUp()
    {
        if (getUpRoutine != null)
        {
            StopCoroutine(getUpRoutine);
            getUpRoutine = null;
        }
        // 그로기 중이 아니면 트리거가 남아 다음 그로기를 즉시 끝내버리므로 무시
        if (!IsGroggy && pendingAction != BossAnimParams.Lay) return;
        anim.SetTrigger(BossAnimParams.GetUp);
    }

    // 피격 경직. 공격/그로기 중에는 무시 (슈퍼아머)
    public bool PlayHit()
    {
        return FireAction(BossAnimParams.Hit);
    }

    // 대기/걷기 상태에서만 행동 트리거 발동 (트리거가 쌓여 나중에 튀는 것 방지)
    private bool FireAction(string trigger)
    {
        if (!IsAwake || IsBusy)
        {
            if (logStateChanges) Debug.Log($"[BossAnim] {Time.time:F2} {trigger} 거부 (state={CurrentState}, pending={pendingAction})");
            return false;
        }
        if (logStateChanges) Debug.Log($"[BossAnim] {Time.time:F2} {trigger} 요청 (state={CurrentState})");

        SetWalking(false);
        foreach (string t in ActionTriggers) anim.ResetTrigger(t);
        anim.SetTrigger(trigger);
        pendingAction = trigger;
        pendingTime = Time.time;
        return true;
    }

    private static string ActionEntryState(string trigger)
    {
        switch (trigger)
        {
            case BossAnimParams.Launch: return BossAnimStates.LaunchCharge;
            case BossAnimParams.Swallow: return BossAnimStates.SwallowCharge;
            case BossAnimParams.Lay: return BossAnimStates.LayDown;
            case BossAnimParams.Hit: return BossAnimStates.Hit;
            default: return null;
        }
    }

    private IEnumerator GetUpAfter(float duration)
    {
        // 엎드린 상태에 도달할 때까지 대기 후 시간 측정
        while (CurrentState != BossAnimStates.Laying) yield return null;
        yield return new WaitForSeconds(duration);
        getUpRoutine = null;
        anim.SetTrigger(BossAnimParams.GetUp);
    }

    // 인스펙터 우클릭 메뉴로 테스트 (Play 모드에서)
    [ContextMenu("Test/Wake Up")] void TestWake() => WakeUp();
    [ContextMenu("Test/Walk On")] void TestWalkOn() => SetWalking(true);
    [ContextMenu("Test/Walk Off")] void TestWalkOff() => SetWalking(false);
    [ContextMenu("Test/Launch")] void TestLaunch() => PlayLaunch();
    [ContextMenu("Test/Swallow")] void TestSwallow() => PlaySwallow();
    [ContextMenu("Test/Lay")] void TestLay() => PlayLay();
    [ContextMenu("Test/Hit")] void TestHit() => PlayHit();
}
