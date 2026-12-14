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

    [Header("발밑 이펙트")]
    [Tooltip("불의걸음 사용 중 플레이어 발밑에 깔리는 이펙트 색")]
    [SerializeField] private Color fireAuraColor = new Color(1f, 0.18f, 0.1f, 1f);
    [Tooltip("발밑 이펙트 정렬 순서 (플레이어보다 아래)")]
    [SerializeField] private int auraSortingOrder = 4;
    private WalkerAura aura;


    public void Init(Skill skill) // SkillExecutor 에서 실행함
    {
        if (walkerModifier != null && walkerModifier.Element == skill.SkillElement)
        {
            RemoveCurrentModifier();
            usingWalkerSkill = false;
            return;
        }
        RemoveCurrentModifier();
        StopAllCoroutines();

        usingWalkerSkill = true;
        walkerModifier = new StatModifier(skill.skillDamage, ModifierType.Flat, 0, skill.skillName, skill.SkillElement);
        PlayerStats_Instance.AddModifier(walkerModifier);
        StartCoroutine(UseEnergy(skill));

        // 불의걸음: 발밑에 빨간 이펙트
        if (skill.SkillElement == SkillElement.Red)
            aura = WalkerAura.Create(transform, fireAuraColor, auraSortingOrder);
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
