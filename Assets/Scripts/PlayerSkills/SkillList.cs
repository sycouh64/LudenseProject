using JetBrains.Annotations;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.WSA;
using static SkillExecutor;
using static SkillList;

public enum SkillElement
{
    All,    // 전체 적용
    Red,
    Green,
    Blue,
    None,
}
public enum SkillType
{
    None,
    Attack,
    Utility,
    CC,
}
public class SkillList : MonoBehaviour
{
    // 스킬 기본값 지정 스크립트

    public class Skill
    {
        public string skillName;
        public SkillElement SkillElement;
        public SkillType skillType;
        public float skillDamage;
        public float skillValue;
        public float skillSpeed;
        public float skillTime;
        public float cooldown;     // 쿨타임(초). 0이면 쿨타임 없음
        public Skill(string name, SkillElement element, SkillType type, float damage, float value, float speed, float time)
        {
            skillName = name;
            SkillElement = element;
            skillType = type;
            skillDamage = damage;
            skillValue = value;
            skillSpeed = speed;
            skillTime = time;
        }
    }

    public static List<Skill> skillList = new List<Skill>()
    {
        new FireBall(),
        new Meteor(),
        new RisingVine(),
        new LeafStorm(),
        new IcicleShot(),
        new FireWallker(),
        new NatureWalker(),
        new FrozenWalker(),
        new FireField(),
        new PoisonField(),
        new FrozenField(),
        new WeolyeomSword()
    };

    // 생성자 인자 순서: (이름, 색, 종류, 피해량, 에너지 비용, 속도, 지속시간), 중괄호 안 cooldown = 쿨타임(초)
    public class FireBall : Skill
    {
        public FireBall() : base("파이어볼", SkillElement.Red, SkillType.Attack, 15, 10, 10, 5) { cooldown = 2f; }
    }

    public class Meteor : Skill
    {
        public Meteor() : base("메테오", SkillElement.Red, SkillType.Attack, 50, 25, 10, 10) { cooldown = 5f; }
    }

    public class IcicleShot : Skill
    {
        public IcicleShot() : base("고드름발사", SkillElement.Blue, SkillType.Attack, 12, 10, 30, 5) { cooldown = 0.5f; }
    }
    public class RisingVine : Skill
    {
        public RisingVine() : base("솟아오르는덩쿨", SkillElement.Green, SkillType.CC, 10, 15, 30, 5) { cooldown = 5f; }
    }
    public class LeafStorm : Skill
    {
        public LeafStorm() : base("리프스톰", SkillElement.Green, SkillType.Attack, 10, 10, 20, 5) { cooldown = 0.5f; }
    }
    // 걸음 스킬: 피해량 칸 = 켜져 있는 동안 같은 색 스킬 피해 증가율(%)
    public class FireWallker : Skill
    {
        public FireWallker() : base("불의걸음", SkillElement.Red, SkillType.Utility, 30, 1, 20, 5) { cooldown = 0f; }
    }
    public class NatureWalker : Skill
        {
            public NatureWalker() : base("자연의걸음", SkillElement.Green, SkillType.Utility, 30, 1, 20, 5) { cooldown = 0f; }
        }

    public class FrozenWalker : Skill
    {
        public FrozenWalker() : base("차가운걸음", SkillElement.Blue, SkillType.Utility, 30, 1, 20, 5) { cooldown = 0f; }
    }

    public class FireField : Skill
    {
        public FireField() : base("불바다", SkillElement.Red, SkillType.CC, 0, 30, 10, 5) { cooldown = 8f; }
    }
    public class PoisonField : Skill
    {
        public PoisonField() : base("독무", SkillElement.Green, SkillType.CC, 0, 30, 10, 5) { cooldown = 8f; }
    }
    public class FrozenField : Skill
    {
        public FrozenField() : base("블리자드", SkillElement.Blue, SkillType.CC, 0, 30, 10, 5) { cooldown = 8f; }
    }

    public class WeolyeomSword : Skill
    {
        // 만년설 (구 우렴검): 사용 후 일반공격 4회 동안 파란 투사체를 추가로 발사하는 버프 스킬
        public WeolyeomSword() : base("만년설", SkillElement.Blue, SkillType.Utility, 8, 10, 12, 5) { cooldown = 0f; }
    }
}
