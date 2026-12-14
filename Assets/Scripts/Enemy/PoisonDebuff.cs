using UnityEngine;
using static UnityEngine.GraphicsBuffer;
using static PlayerStats;

public class PoisonDebuff : DebuffBase
{
    protected override void ApplyDebuff()
    {
        float poisonPercent = 10;

        // 초당 최대체력의 10% 독 데미지 (자연의걸음 등 초록 강화가 있으면 증가)
        // 기존엔 10(%)을 비율로 바꾸지 않고 그대로 곱해 최대체력의 10배 피해가 들어갔음
        float percent = PlayerStats_Instance.CalculatePlayerDebuffSkillValue(SkillElement.Green, poisonPercent);
        target.TakeDamage(target.MaxHP * percent / 100f);
    }

    protected override void RemoveDebuff()
    {
        Destroy(this);
    }
}
