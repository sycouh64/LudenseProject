using UnityEngine;
using static UnityEngine.GraphicsBuffer;
using static PlayerStats;

public class PoisonDebuff : DebuffBase
{
    // 독 1회(1초마다) 피해 상한
    public const float MaxTickDamage = 20f;

    protected override void ApplyDebuff()
    {
        float poisonPercent = 10;

        // 초당 최대체력의 10% 독 데미지 (자연의걸음 등 초록 강화가 있으면 증가)
        // 기존엔 10(%)을 비율로 바꾸지 않고 그대로 곱해 최대체력의 10배 피해가 들어갔음
        float percent = PlayerStats_Instance.CalculatePlayerDebuffSkillValue(SkillElement.Green, poisonPercent);
        // 체력이 큰 적(보스 등)에게 너무 세지 않도록 1회 피해는 최대 20으로 고정 (강화 효과가 있어도 동일)
        target.TakeDamage(Mathf.Min(target.MaxHP * percent / 100f, MaxTickDamage));
    }

    protected override void RemoveDebuff()
    {
        Destroy(this);
    }
}
