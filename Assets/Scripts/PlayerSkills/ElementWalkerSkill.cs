using Unity.VisualScripting;
using UnityEngine;
using System.Collections;
using static UnityEngine.GraphicsBuffer;
using static SkillEnergyManager;
using static SkillList;
using static PlayerStats;
public class ElementWalkerSkill : MonoBehaviour
{
    [SerializeField] protected float walkerSpeed;
    [SerializeField] protected float damage;
    [SerializeField] protected SkillElement skillElement;
    [SerializeField] protected float skillDestroyTime;
    protected static bool usingWalkerSkill = false;
    static StatModifier walkerModifier = null;

    // 지금 켜져 있는 걸음 스킬의 색 (없으면 None). 스킬창 UI 표시용
    public static SkillElement ActiveElement => walkerModifier != null ? walkerModifier.Element : SkillElement.None;

    [Header("발밑 이펙트")]
    [Tooltip("걸음 스킬 사용 중 플레이어 발밑에 깔리는 이펙트 색")]
    [SerializeField] private Color fireAuraColor = new Color(1f, 0.18f, 0.1f, 1f);
    [SerializeField] private Color natureAuraColor = new Color(0.3f, 0.9f, 0.2f, 1f);
    [SerializeField] private Color frostAuraColor = new Color(0.35f, 0.75f, 1f, 1f);
    [Tooltip("발밑 이펙트 정렬 순서 (플레이어보다 아래)")]
    [SerializeField] private int auraSortingOrder = 4;
    private WalkerAura aura;
    private static ElementWalkerSkill current;

    // 게임 시작 시 이전 플레이에서 남은 걸음 스킬 상태 초기화 (static 값이 Play 사이에 유지되는 설정 대응)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLaunch()
    {
        usingWalkerSkill = false;
        walkerModifier = null;
        current = null;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 사망 후 재시작 등 씬을 다시 불러오면 꺼진 상태로 시작
    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        if (current != null) TurnOff();
        usingWalkerSkill = false;
        walkerModifier = null;
    }

    // 켜져 있는 걸음 스킬을 끔 (Tab으로 색을 바꿀 때 InputManager가 호출)
    public static void TurnOff()
    {
        if (current == null || walkerModifier == null) return;
        current.RemoveCurrentModifier();
        current.StopAllCoroutines();
        usingWalkerSkill = false;
    }


    public void Init(Skill skill) // SkillExecutor 에서 실행함
    {
        current = this;
        if (walkerModifier != null && walkerModifier.Element == skill.SkillElement)
        {
            RemoveCurrentModifier();
            usingWalkerSkill = false;
            return;
        }
        RemoveCurrentModifier();
        StopAllCoroutines();

        usingWalkerSkill = true;
        // 같은 색 스킬 피해 +skillDamage% (기존 고정 +100은 기본 피해 10~50에 비해 너무 컸음)
        walkerModifier = new StatModifier(skill.skillDamage, ModifierType.Percent, 0, skill.skillName, skill.SkillElement);
        PlayerStats_Instance.AddModifier(walkerModifier);
        StartCoroutine(UseEnergy(skill));

        // 발밑 이펙트: 불(빨강) / 자연(초록 나뭇잎) / 냉기(파랑 서리)
        switch (skill.SkillElement)
        {
            case SkillElement.Red: aura = WalkerAura.Create(transform, fireAuraColor, auraSortingOrder, WalkerAura.Style.Fire); break;
            case SkillElement.Green: aura = WalkerAura.Create(transform, natureAuraColor, auraSortingOrder, WalkerAura.Style.Nature); break;
            case SkillElement.Blue: aura = WalkerAura.Create(transform, frostAuraColor, auraSortingOrder, WalkerAura.Style.Frost); break;
        }
    }

    private IEnumerator UseEnergy(Skill skill)
    {
        while (usingWalkerSkill == true)
        {
            // 에너지가 모자라면 자동으로 해제 (음수로 내려가지 않게)
            if (!SkillArbiter.SkillArbiter_Instance.SkillCostCaculater(skill))
            {
                RemoveCurrentModifier();
                usingWalkerSkill = false;
                yield break;
            }
            SkillEnergyManager_Instance.CosumeSkillEnergy(skill);
            yield return new WaitForSeconds(1);
        }
    }

    private void RemoveCurrentModifier()
    {
        if (aura != null)
        {
            aura.Close();
            aura = null;
        }
        if (walkerModifier != null)
        {
            PlayerStats_Instance.RemoveModifier(walkerModifier);
            walkerModifier = null;
        }
    }
}
