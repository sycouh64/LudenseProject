using UnityEngine;

/// <summary>
/// 일반공격(원형 투사체)과 우렴검(파란 투사체)에서 공통으로 사용하는 투사체.
/// 지정된 방향으로 직선 이동하며, 적(EnemyScript)과 충돌 시 데미지를 입히고 사라진다.
/// </summary>
public class NormalAttackProjectile : MonoBehaviour
{
    private Vector2 direction = Vector2.right;
    private float speed = 12f;
    private float damage = 5f;
    [SerializeField] private float lifeTime = 5f;

    // 적에게 맞았을 때 위치를 알려줌 (우렴검 명중 이펙트 등)
    public System.Action<Vector3> onHit;

    public void Init(Vector2 dir, float dmg, float spd)
    {
        direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        damage = dmg;
        speed = spd;

        // 진행 방향으로 스프라이트 회전
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        transform.Translate(direction * speed * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<EnemyScript>(out var target))
        {
            target.TakeDamage(damage);
            onHit?.Invoke(transform.position);
            Destroy(gameObject);
        }
    }
}
