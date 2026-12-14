using UnityEngine;

// 블리자드: 반투명한 네모난 파란 장판 + 비스듬히 흩날리는 눈송이 + 반짝이는 서리
public class FrozenFieldProjetile : SquareFieldSkill
{
    [SerializeField] private Color snowColor = new Color(0.92f, 0.97f, 1f, 0.9f);
    [SerializeField] private Color frostColor = new Color(0.55f, 0.85f, 1f, 0.8f);
    [Tooltip("눈바람 방향")]
    [SerializeField] private Vector2 wind = new Vector2(-1.6f, -1.2f);

    // 기본 색 (인스펙터에서 바꾸면 그 값이 우선)
    public FrozenFieldProjetile()
    {
        fillColor = new Color(0.35f, 0.7f, 1f, 0.28f);
        borderColor = new Color(0.65f, 0.9f, 1f, 0.8f);
        particleInterval = new Vector2(0.03f, 0.07f);
    }

    protected override void SpawnParticle(Vector3 p)
    {
        if (Random.value < 0.75f)
        {
            // 눈송이: 바람 방향으로 흩날림
            SkillFx.Shards(p, snowColor, 1, Random.Range(0.08f, 0.15f), wind.magnitude, Random.Range(0.6f, 1f), FxOrder + 1,
                           wind, 30f);
        }
        else
        {
            // 서리 반짝임
            SkillFx.Flash(p, frostColor, 0.1f, 0.45f, 0.3f, FxOrder);
        }
    }

    protected override void OnSpawn()
    {
        base.OnSpawn();
        // 깔릴 때 얼음 조각이 사방으로 튐
        SkillFx.Shards(transform.position, frostColor, 14, 0.18f, 7f, 0.45f, FxOrder + 1);
    }
}
