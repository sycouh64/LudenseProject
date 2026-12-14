using System.Collections.Generic;
using UnityEngine;
using static SkillList;

// 메테오: 보스의 낙하 공격(BossLaunchStrike)과 같은 방식
//  조준 지점에 주황색 위험 표시가 커지고 -> 하늘에서 불타는 구체가 떨어져 -> 반경 안의 적에게 피해 + 폭발 연기
public class MeteorProjectile : DisposableProjectile
{
    [Header("낙하")]
    [Tooltip("폭발(피해) 반경")]
    [SerializeField] private float explosionRadius = 3f;
    [Tooltip("위험 표시가 다 커지기까지 시간")]
    [SerializeField] private float warnGrowTime = 0.8f;
    [Tooltip("하늘에서 떨어지는 시간")]
    [SerializeField] private float fallTime = 0.4f;
    [SerializeField] private float orbDiameter = 2.2f;
    [SerializeField] private Color warnColor = new Color(1f, 0.4f, 0.1f, 0.3f);
    [SerializeField] private Color orbColor = new Color(1f, 0.45f, 0.12f, 1f);
    [SerializeField] private Color smokeColor = new Color(1f, 0.3f, 0.1f, 0.7f);
    [Tooltip("위험 표시 정렬 순서 (바닥 위, 캐릭터 아래)")]
    [SerializeField] private int groundSortingOrder = -400;
    [SerializeField] private int orbSortingOrder = 160;

    // 날아가는 투사체가 아니므로 닿는 적에게 피해를 주지 않음
    protected override bool HitOnContact => false;

    public override void Init(Vector2 dir, Skill skill, float finalDmg)
    {
        finalDamage = finalDmg;
        projectileSpeed = skill.skillSpeed;
        skillDestroyTime = skill.skillTime;

        Vector3 target = SkillExecutor.MouseWorld();
        float damage = finalDamage;
        float radius = explosionRadius;

        var settings = new BossLaunchStrike.Settings
        {
            radius = explosionRadius,
            damage = finalDamage,
            warnStartScale = 0.12f,
            warnGrowTime = warnGrowTime,
            fallTime = fallTime,
            orbDiameter = orbDiameter,
            warnColor = warnColor,
            groundSortingOrder = groundSortingOrder,
            orbSortingOrder = orbSortingOrder,
        };
        BossLaunchStrike.Spawn(target, settings, center => DamageEnemies(center, radius, damage), orbColor, smokeColor);

        // 기존 메테오 프리팹(대각선으로 날아오는 스프라이트)은 사용하지 않음
        Destroy(gameObject);
    }

    private static bool DamageEnemies(Vector2 center, float radius, float damage)
    {
        var hit = new HashSet<EnemyScript>();
        foreach (var col in Physics2D.OverlapCircleAll(center, radius))
        {
            var target = col.GetComponentInParent<EnemyScript>();
            if (target != null && hit.Add(target)) target.TakeDamage(damage);
        }
        return hit.Count > 0;
    }
}
