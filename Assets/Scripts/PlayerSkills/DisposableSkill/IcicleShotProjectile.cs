using UnityEngine;
using static SkillList;

// 고드름: 차가운 서리 꼬리 + 반짝이를 남기며 날아감. 맞으면 얼음 파편이 튀고 서리가 퍼짐
public class IcicleShotProjectile : DisposableProjectile
{
    [Header("이펙트")]
    [SerializeField] private Color frostColor = new Color(0.6f, 0.88f, 1f, 0.45f);
    [SerializeField] private Color shardColor = new Color(0.85f, 0.96f, 1f, 0.95f);
    [SerializeField] private int fxOrder = 148;

    void Update()
    {
        transform.Translate(Vector2.right * projectileSpeed * Time.deltaTime); // 지정 방향으로 이동
    }

    protected override void OnFire()
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        var trail = SkillTrail.Attach(gameObject, frostColor, 0.25f, 0.6f, 0.3f, 0.03f, fxOrder);
        trail.sparkleColor = shardColor;
        trail.sparkleChance = 0.5f;
        trail.sparkleSize = 0.09f;
    }

    protected override void OnHit()
    {
        Vector3 p = transform.position;
        SkillFx.Shards(p, shardColor, 9, 0.15f, 7f, 0.4f, fxOrder + 4, -direction, 160f);
        SkillFx.Flash(p, frostColor, 0.4f, 1.6f, 0.3f, fxOrder + 3);
        SkillFx.Ring(p, new Color(shardColor.r, shardColor.g, shardColor.b, 0.7f), 0.3f, 1.5f, 0.3f, fxOrder + 4);
    }
}
