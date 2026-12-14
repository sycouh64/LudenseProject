using UnityEngine;

// 불바다: 반투명한 네모난 빨간 장판 + 피어오르는 불씨 연기
public class FireFieldProjectile : SquareFieldSkill
{
    [SerializeField] private Color emberColor = new Color(1f, 0.3f, 0.12f, 0.5f);

    // 기본 색 (인스펙터에서 바꾸면 그 값이 우선)
    public FireFieldProjectile()
    {
        fillColor = new Color(1f, 0.12f, 0.08f, 0.3f);
        borderColor = new Color(1f, 0.25f, 0.12f, 0.75f);
    }

    protected override void SpawnParticle(Vector3 p)
    {
        BossFx.Burst(p, Vector2.up, 1, emberColor, Random.Range(0.25f, 0.45f), Random.Range(0.7f, 1.1f),
                     Random.Range(1f, 2f), 30f, Random.Range(0.4f, 0.7f), FxOrder);
    }
}
