using UnityEngine;

// 2페이즈(보스 체력 2/3 이하, HP UI 하단 3색 줄의 초록 구간)부터 대포 공격과 적 소환을 무작위로 번갈아 사용
//
//  - 1페이즈: 기존대로 BossLaunchAttack이 거리 조건으로 대포를 쏨
//  - 2페이즈 진입: BossMinionSummon의 체력 조건 첫 소환이 끝난 뒤부터 이 컴포넌트가 패턴을 고름
//    (BossLaunchAttack의 거리 자동 발사는 끄고, 여기서 직접 발사 -> 거리와 상관없이 사용)
//  - interval 간격마다 대포/소환 중 하나를 무작위로 고름. 같은 패턴은 maxRepeat번까지만 연속
//  - 살아 있는 소환 적이 maxAliveMinions 이상이면 소환 대신 대포
//  - 3페이즈 흡입 기믹(BossSwallowDrain)이 아직 안 쓰였으면 그쪽이 먼저 나가도록 양보
[RequireComponent(typeof(BossAnimationController))]
public class BossPatternSelector : MonoBehaviour
{
    [Header("시작 조건")]
    [Tooltip("보스 체력이 이 비율 이하일 때부터 무작위 패턴 사용 (2/3 = 초록 구간부터)")]
    [Range(0f, 1f)]
    [SerializeField] private float startHPRatio = 2f / 3f;

    [Header("패턴 선택")]
    [Tooltip("패턴이 끝난 뒤 다음 패턴까지 대기 시간 (최소~최대, 초)")]
    [SerializeField] private Vector2 interval = new Vector2(4f, 7f);
    [Tooltip("소환을 고를 확률 (나머지는 대포)")]
    [Range(0f, 1f)]
    [SerializeField] private float summonChance = 0.4f;
    [Tooltip("같은 패턴을 연속으로 쓸 수 있는 최대 횟수")]
    [SerializeField] private int maxRepeat = 2;
    [Tooltip("살아 있는 소환 적이 이 수 이상이면 소환하지 않음")]
    [SerializeField] private int maxAliveMinions = 3;

    [Header("디버그")]
    [SerializeField] private bool logPatterns = false;

    public enum Pattern { None, Launch, Summon }
    public Pattern LastPattern { get; private set; }
    public bool Active { get; private set; }

    private BossAnimationController anim;
    private BossScript boss;
    private BossLaunchAttack launch;
    private BossMinionSummon summon;
    private BossSwallowDrain swallow;
    private float nextTime;
    private int repeatCount;

    void Awake()
    {
        anim = GetComponent<BossAnimationController>();
        boss = GetComponent<BossScript>();
        launch = GetComponent<BossLaunchAttack>();
        summon = GetComponent<BossMinionSummon>();
        swallow = GetComponent<BossSwallowDrain>();
    }

    void Update()
    {
        if (boss == null || boss.IsDead || boss.MaxHP <= 0f) return;
        if (boss.CurrentHP / boss.MaxHP > startHPRatio) return;

        if (!Active)
        {
            Active = true;
            if (launch != null) launch.AutoTrigger = false; // 이제부터는 여기서 직접 발사
            nextTime = Time.time + interval.x;
        }

        // 다른 행동 중이면 대기 (체력 조건 첫 소환, 진행 중인 대포 낙하, 흡입 등)
        if (summon != null && !summon.HPTriggerDone) { Delay(); return; }
        if (!anim.IsAwake || anim.IsBusy || anim.IsGroggy) { Delay(); return; }
        if (launch != null && launch.IsAttacking) { Delay(); return; }
        if (swallow != null && (swallow.IsSucking || (swallow.InPhase && !swallow.Used))) { Delay(); return; }
        if (Time.time < nextTime) return;

        Pattern pick = Choose();
        bool ok = pick == Pattern.Launch ? launch != null && launch.Execute()
                : pick == Pattern.Summon && summon != null && summon.Execute();
        if (!ok)
        {
            nextTime = Time.time + 0.5f; // 거부되면 잠시 뒤 다시 시도
            return;
        }

        repeatCount = pick == LastPattern ? repeatCount + 1 : 1;
        LastPattern = pick;
        nextTime = Time.time + Random.Range(interval.x, interval.y);
        if (logPatterns) Debug.Log($"[BossPatternSelector] {pick} (연속 {repeatCount})");
    }

    // 다른 행동이 끝난 뒤 최소 대기 시간은 지키도록
    private void Delay() => nextTime = Mathf.Max(nextTime, Time.time + interval.x * 0.5f);

    // 죽은 적(파괴됨)은 목록에 남아 있을 수 있어서 직접 셈
    private int CountAliveMinions()
    {
        int n = 0;
        foreach (var m in summon.AliveMinions) if (m != null) n++;
        return n;
    }

    private Pattern Choose()
    {
        bool canLaunch = launch != null;
        bool canSummon = summon != null && CountAliveMinions() < maxAliveMinions;
        if (!canSummon) return canLaunch ? Pattern.Launch : Pattern.None;
        if (!canLaunch) return Pattern.Summon;

        // 같은 패턴 연속 제한
        if (repeatCount >= maxRepeat)
            return LastPattern == Pattern.Launch ? Pattern.Summon : Pattern.Launch;

        return Random.value < summonChance ? Pattern.Summon : Pattern.Launch;
    }
}
