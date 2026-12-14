using System;
using UnityEngine;
using UnityEngine.Events;

// 보스 애니메이션을 일으키는 이벤트 종류
public enum BossAnimEvent
{
    BattleStart, // 앉은 상태 -> Sitting_Idle(일어서기) 재생 -> Idle
    WalkStart,   // 걷기 시작
    WalkStop,    // 걷기 멈춤
    Launch,      // 발사 공격 (Launch_Pre -> Launch_Shot)
    Swallow,     // 삼키기 공격 (Swallow_Pre -> Swallow_jjuap)
    Groggy,      // 그로기 (Lay_Front -> Laying), 일정 시간 후 자동 기상
    GetUp,       // 그로기에서 즉시 기상 (Lay_back)
    Hit,         // 피격 경직 (Idle/Walk 중에만)
}

// 보스(PaintBot) 애니메이션 실행 함수를 한곳에서 관리하는 매니저
//
// 사용법
//  - 다른 스크립트에서:  BossAnimManager.Raise(BossAnimEvent.BattleStart);
//                       또는 BossAnimManager.Instance.PlayLaunch();
//  - UnityEvent(버튼 등 인스펙터)에서: HandleEvent(int) 연결 (enum 순서 번호, 0 = BattleStart)
//  - 플레이어가 구역에 들어오면 발생: BossAnimEventTrigger 컴포넌트 사용
//  - 애니메이션 타이밍(발사 순간 등)은 인스펙터의 콜백 UnityEvent 또는 C# 이벤트로 받는다.
//
// 시작 시 보스는 Sitting(앉은 자세로 정지)을 유지하며, BattleStart 이벤트 전까지 다른 행동은 무시된다.
[RequireComponent(typeof(BossAnimationController))]
public class BossAnimManager : MonoBehaviour
{
    public static BossAnimManager Instance { get; private set; }

    [Header("시작")]
    [Tooltip("켜면 씬 시작 시 바로 BattleStart (테스트용)")]
    [SerializeField] private bool battleStartOnPlay = false;

    [Header("그로기")]
    [Tooltip("Groggy 이벤트 시 엎드려 있는 시간. 0 이하면 GetUp 이벤트로만 기상")]
    [SerializeField] private float groggyDuration = 3f;

    [Header("애니메이션 타이밍 콜백")]
    public UnityEvent onStandUpStart = new UnityEvent();  // Sitting_Idle 재생 시작
    public UnityEvent onAwakened = new UnityEvent();      // 일어서기 완료, 전투 행동 가능
    public UnityEvent onLaunchShot = new UnityEvent();    // 발사 순간 (투사체 생성)
    public UnityEvent onSwallowSuck = new UnityEvent();   // 흡입 순간 (빨아들이기 판정)
    public UnityEvent onGroggyStart = new UnityEvent();   // 엎드린 상태 시작
    public UnityEvent onActionFinished = new UnityEvent(); // 행동 종료 후 Idle 복귀

    // 이벤트가 처리(애니메이션 실행)됐을 때 / 무시됐을 때 알림
    public event Action<BossAnimEvent> OnEventHandled;
    public event Action<BossAnimEvent> OnEventRejected;

    public BossAnimationController Controller => controller;
    public string CurrentState => controller.CurrentState;
    public bool IsSitting => controller.CurrentState == BossAnimStates.Sitting;
    public bool IsAwake => controller.IsAwake;
    public bool IsBusy => controller.IsBusy;
    public bool IsGroggy => controller.IsGroggy;

    private BossAnimationController controller;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[BossAnimManager] 씬에 매니저가 둘 이상 있음: {name}");
        }
        Instance = this;

        controller = GetComponent<BossAnimationController>();
        controller.OnStandUpStart += onStandUpStart.Invoke;
        controller.OnAwakened += onAwakened.Invoke;
        controller.OnLaunchShot += onLaunchShot.Invoke;
        controller.OnSwallowSuck += onSwallowSuck.Invoke;
        controller.OnGroggyStart += onGroggyStart.Invoke;
        controller.OnActionFinished += onActionFinished.Invoke;
    }

    void Start()
    {
        if (battleStartOnPlay) StartCoroutine(BattleStartNextFrame());
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (controller == null) return;
        controller.OnStandUpStart -= onStandUpStart.Invoke;
        controller.OnAwakened -= onAwakened.Invoke;
        controller.OnLaunchShot -= onLaunchShot.Invoke;
        controller.OnSwallowSuck -= onSwallowSuck.Invoke;
        controller.OnGroggyStart -= onGroggyStart.Invoke;
        controller.OnActionFinished -= onActionFinished.Invoke;
    }

    // 컨트롤러가 첫 상태(Sitting)를 읽은 뒤에 깨워야 하므로 한 프레임 대기
    private System.Collections.IEnumerator BattleStartNextFrame()
    {
        yield return null;
        PlaySittingIdle();
    }

    // ───────────── 이벤트 진입점 ─────────────

    // 씬 어디서든 호출: BossAnimManager.Raise(BossAnimEvent.Launch)
    public static bool Raise(BossAnimEvent e)
    {
        if (Instance == null)
        {
            Debug.LogWarning($"[BossAnimManager] 매니저가 없어 이벤트 무시: {e}");
            return false;
        }
        return Instance.HandleEvent(e);
    }

    // 이벤트에 맞는 애니메이션 실행. 실행되면 true
    public bool HandleEvent(BossAnimEvent e)
    {
        bool handled;
        switch (e)
        {
            case BossAnimEvent.BattleStart: handled = PlaySittingIdle(); break;
            case BossAnimEvent.WalkStart: handled = StartWalk(); break;
            case BossAnimEvent.WalkStop: handled = StopWalk(); break;
            case BossAnimEvent.Launch: handled = PlayLaunch(); break;
            case BossAnimEvent.Swallow: handled = PlaySwallow(); break;
            case BossAnimEvent.Groggy: handled = PlayGroggy(); break;
            case BossAnimEvent.GetUp: handled = PlayGetUp(); break;
            case BossAnimEvent.Hit: handled = PlayHit(); break;
            default: handled = false; break;
        }

        if (handled) OnEventHandled?.Invoke(e);
        else OnEventRejected?.Invoke(e);
        return handled;
    }

    // UnityEvent(인스펙터)에서 enum 인자를 못 넘기므로 int 버전 제공
    public void HandleEvent(int e) => HandleEvent((BossAnimEvent)e);

    // ───────────── 애니메이션 실행 함수 ─────────────

    // 앉은 자세 -> Sitting_Idle(일어서기) 재생 -> Idle
    public bool PlaySittingIdle()
    {
        return controller.WakeUp();
    }

    public bool StartWalk()
    {
        if (!IsAwake || IsGroggy) return false;
        controller.SetWalking(true);
        return true;
    }

    // 방향을 지정해 걷기 (x < 0: Walk_Pre_Left -> Walk_Left_Loop, x > 0: 오른쪽 클립)
    public bool StartWalk(float directionX)
    {
        if (!IsAwake || IsGroggy) return false;
        controller.SetWalkDirection(directionX);
        controller.SetWalking(true);
        return true;
    }

    // 걷는 도중 방향만 변경 (반대 방향이면 걷기 시작 동작부터 다시 재생)
    public void SetWalkDirection(float directionX) => controller.SetWalkDirection(directionX);

    public bool StopWalk()
    {
        if (!IsAwake) return false;
        controller.SetWalking(false);
        return true;
    }

    public bool PlayLaunch() => controller.PlayLaunch();

    public bool PlaySwallow() => controller.PlaySwallow();

    // duration 생략 시 인스펙터의 groggyDuration 사용
    public bool PlayGroggy() => controller.PlayLay(groggyDuration > 0f ? groggyDuration : 0f);

    public bool PlayGroggy(float duration) => controller.PlayLay(Mathf.Max(0f, duration));

    public bool PlayGetUp()
    {
        if (!IsGroggy) return false;
        controller.GetUp();
        return true;
    }

    public bool PlayHit() => controller.PlayHit();

    public void Face(float x) => controller.Face(x);

    public void FaceTarget(Vector3 target) => controller.FaceTarget(target);

    // ───────────── 테스트 (Play 모드에서 컴포넌트 우클릭) ─────────────
    [ContextMenu("Test/Battle Start (Sitting_Idle)")] void TestBattleStart() => HandleEvent(BossAnimEvent.BattleStart);
    [ContextMenu("Test/Walk Start")] void TestWalkStart() => HandleEvent(BossAnimEvent.WalkStart);
    [ContextMenu("Test/Walk Stop")] void TestWalkStop() => HandleEvent(BossAnimEvent.WalkStop);
    [ContextMenu("Test/Launch")] void TestLaunch() => HandleEvent(BossAnimEvent.Launch);
    [ContextMenu("Test/Swallow")] void TestSwallow() => HandleEvent(BossAnimEvent.Swallow);
    [ContextMenu("Test/Groggy")] void TestGroggy() => HandleEvent(BossAnimEvent.Groggy);
    [ContextMenu("Test/Get Up")] void TestGetUp() => HandleEvent(BossAnimEvent.GetUp);
    [ContextMenu("Test/Hit")] void TestHit() => HandleEvent(BossAnimEvent.Hit);
}
