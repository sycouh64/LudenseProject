using UnityEngine;

// 독무: 반투명한 네모난 초록 장판 + 부글부글 올라와 터지는 독 거품 + 낮게 깔리는 독 안개
public class PoisonFieldProjectile : SquareFieldSkill
{
    [SerializeField] private Color bubbleColor = new Color(0.55f, 1f, 0.25f, 0.75f);
    [SerializeField] private Color mistColor = new Color(0.45f, 0.85f, 0.2f, 0.3f);

    // 기본 색 (인스펙터에서 바꾸면 그 값이 우선)
    public PoisonFieldProjectile()
    {
        fillColor = new Color(0.3f, 0.8f, 0.15f, 0.28f);
        borderColor = new Color(0.45f, 0.95f, 0.2f, 0.75f);
    }

    protected override void SpawnParticle(Vector3 p)
    {
        if (Random.value < 0.6f)
        {
            // 거품: 작은 원이 부풀다가 테두리 고리로 터짐
            float d = Random.Range(0.25f, 0.5f);
            SkillFx.Flash(p, bubbleColor, d * 0.3f, d, 0.35f, FxOrder);
            SkillFx.Ring(p, bubbleColor, d * 0.8f, d * 1.8f, 0.3f, FxOrder + 1);
        }
        else
        {
            // 낮게 흐르는 독 안개
            BossFx.Burst(p, Random.value < 0.5f ? Vector2.left : Vector2.right, 1, mistColor, 0.8f, 1.8f,
                         0.6f, 40f, Random.Range(0.8f, 1.2f), FxOrder - 1);
        }
    }
}
