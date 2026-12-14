using UnityEngine;
using static UnityEngine.GraphicsBuffer;
using static PlayerStats;

public class FrozenDebuff : DebuffBase
{
    protected override void ApplyDebuff()
    {
        // 감속량 50% (차가운걸음 등 파랑 강화가 있으면 감속량이 커짐, 최대 90%)
        float slowAmount = 0.5f;
        float boosted = Mathf.Clamp(PlayerStats_Instance.CalculatePlayerDebuffSkillValue(SkillElement.Blue, slowAmount), 0f, 0.9f);
        target.currentSpeed = target.originalSpeed * (1f - boosted);
    }
    public void FrozenBreak()
    {
        target.currentHP -= 100;
    }
    protected override void RemoveDebuff()
    {
        target.currentSpeed = target.originalSpeed;
        Destroy(this);
    }
}
