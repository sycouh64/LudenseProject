using System;
using UnityEngine;

// 물감통에서 하늘로 발사되는 검은 구체. 화면 위로 나가면 사라짐 (피해 없음, 연출용)
public class BossLaunchOrb : MonoBehaviour
{
    public event Action<BossLaunchOrb> OnExitScreen;

    private Vector2 velocity;
    private float acceleration;
    private float maxLifetime = 5f;
    private float age;
    private float trailTimer;
    private int trailOrder;

    public void Init(Vector2 velocity, float acceleration, int trailSortingOrder)
    {
        this.velocity = velocity;
        this.acceleration = acceleration;
        trailOrder = trailSortingOrder;
    }

    void Update()
    {
        age += Time.deltaTime;
        // 진행 방향으로 가속하면서 점점 위쪽으로 휘어 올라감
        velocity += (velocity.normalized * acceleration + Vector2.up * acceleration * 0.5f) * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);

        // 옅은 연기 꼬리
        trailTimer -= Time.deltaTime;
        if (trailTimer <= 0f)
        {
            trailTimer = 0.035f;
            float d = transform.localScale.x;
            BossFx.Burst(transform.position, -velocity, 1, new Color(0.85f, 0.85f, 0.85f, 0.35f),
                         d * 0.6f, d * 1.2f, 1f, 40f, 0.35f, trailOrder);
        }

        float radius = transform.localScale.x * 0.5f;
        if (transform.position.y - radius > BossFx.CameraTopY(0.5f) || age > maxLifetime)
        {
            OnExitScreen?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
