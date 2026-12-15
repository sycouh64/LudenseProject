using System;
using UnityEngine;

// 보스 방어막이 깨진 뒤 보스에게서 빠져나와 플레이어에게 돌아가는 색 에너지 구체
//  - 보스 몸에서 사방으로 튀어나온 뒤 점점 빨라지며 플레이어 쪽으로 휘어 들어감
//  - 닿으면(또는 너무 오래 걸리면) onArrive 호출 -> 플레이어 에너지 회복
public class BossReturnOrb : MonoBehaviour
{
    private Func<Vector3> target;
    private Action onArrive;
    private Color color;
    private Vector2 velocity;
    private float speed, maxSpeed, acceleration, steer;
    private float baseSize, age, wobbleSeed;
    private SpriteRenderer sr, glow;
    private float baseAlpha, glowAlpha;
    private bool arrived;

    private const float MaxLifetime = 3.5f;
    private const float ArriveDistance = 0.3f;

    public static BossReturnOrb Spawn(Vector3 pos, Color color, float size, float alpha, int order,
                                      Func<Vector3> target, Action onArrive, Vector2 startVelocity,
                                      float maxSpeed, float acceleration, float steer)
    {
        var core = BossFx.CreateSprite("ReturnOrb", BossFx.DiscSprite, pos, size, new Color(color.r, color.g, color.b, alpha), order);
        BossFx.CreateSprite("Glow", BossFx.SoftSprite, pos, 2.2f, new Color(color.r, color.g, color.b, alpha * 0.7f), order - 1, core.transform)
              .transform.localPosition = Vector3.zero;
        var orb = core.gameObject.AddComponent<BossReturnOrb>();
        orb.target = target;
        orb.onArrive = onArrive;
        orb.color = color;
        orb.velocity = startVelocity;
        orb.speed = startVelocity.magnitude;
        orb.maxSpeed = maxSpeed;
        orb.acceleration = acceleration;
        orb.steer = steer;
        orb.baseSize = size;
        orb.sr = core;
        orb.glow = core.transform.GetChild(0).GetComponent<SpriteRenderer>();
        orb.baseAlpha = alpha;
        orb.glowAlpha = alpha * 0.7f;
        orb.wobbleSeed = UnityEngine.Random.Range(0f, 100f);
        return orb;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (target == null || age > MaxLifetime)
        {
            Arrive(); // 도착 못 해도 에너지는 잃지 않음
            return;
        }

        Vector3 goal = target();
        Vector2 pos = transform.position;
        Vector2 to = (Vector2)goal - pos;
        float dist = to.magnitude;

        // 처음엔 퍼져 나가다가 점점 빨라지며 플레이어 쪽으로 방향을 틈
        speed = Mathf.Min(maxSpeed, speed + acceleration * dt);
        float homing = Mathf.Clamp01((age - 0.15f) / 0.35f); // 나오자마자 바로 꺾이지 않게
        Vector2 desired = to / Mathf.Max(dist, 0.0001f) * speed;
        velocity = Vector2.Lerp(velocity, desired, (1f - Mathf.Exp(-steer * dt)) * homing);

        Vector2 perp = new Vector2(-velocity.y, velocity.x).normalized;
        float wobble = Mathf.Sin((age + wobbleSeed) * 12f) * 0.8f * Mathf.Clamp01(dist / 4f);
        Vector2 step = (velocity + perp * wobble) * dt;
        if (dist <= ArriveDistance || (homing >= 1f && step.magnitude >= dist))
        {
            transform.position = goal;
            Arrive();
            return;
        }
        transform.position = pos + step;

        // 반짝이며 날아감
        float appear = Mathf.Clamp01(age / 0.1f);
        float twinkle = 0.85f + 0.15f * Mathf.Sin((age + wobbleSeed) * 25f);
        transform.localScale = Vector3.one * baseSize * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(dist / 2f));
        SetAlpha(sr, baseAlpha * appear * twinkle);
        if (glow != null) SetAlpha(glow, glowAlpha * appear);
    }

    private void Arrive()
    {
        if (arrived) return;
        arrived = true;
        onArrive?.Invoke();
        Destroy(gameObject);
    }

    private static void SetAlpha(SpriteRenderer r, float a)
    {
        var c = r.color;
        c.a = a;
        r.color = c;
    }
}
