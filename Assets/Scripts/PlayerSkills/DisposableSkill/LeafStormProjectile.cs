using UnityEngine;
using static SkillList;

// 리프스톰: 나뭇잎이 초록 바람 꼬리를 남기며 날아감. 맞으면 잎 조각이 흩어짐
public class LeafStormProjectile : DisposableProjectile
{
    [Header("이펙트")]
    [SerializeField] private Color windColor = new Color(0.45f, 0.95f, 0.3f, 0.4f);
    [SerializeField] private Color leafColor = new Color(0.5f, 0.9f, 0.2f, 0.9f);
    [SerializeField] private int fxOrder = 148;

    void Update()
    {
        transform.Translate(Vector2.right * projectileSpeed * Time.deltaTime); // 지정 방향으로 이동
    }

    protected override void OnFire()
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        var trail = SkillTrail.Attach(gameObject, windColor, 0.3f, 0.7f, 0.3f, 0.035f, fxOrder);
        trail.sparkleColor = leafColor;
        trail.sparkleChance = 0.35f;
        trail.sparkleSize = 0.13f;
    }

    protected override void OnHit()
    {
        Vector3 p = transform.position;
        SkillFx.Shards(p, leafColor, 7, 0.17f, 6f, 0.45f, fxOrder + 4);
        SkillFx.Ring(p, new Color(windColor.r, windColor.g, windColor.b, 0.7f), 0.3f, 1.4f, 0.3f, fxOrder + 3);
    }
}
