using UnityEngine;

// 잡몹 처치 보상: 죽은 자리에서 색 에너지 구체가 사방으로 튀어나온 뒤 플레이어에게 휘어 날아가 흡수됨
//  (보스 스포이드 흡입 기믹의 에너지 구체와 같은 느낌을 반대 방향으로)
//  - 보상 에너지를 구체 개수로 나눠 담고, 구체가 플레이어에게 닿을 때마다 그 몫만큼 에너지가 참
//  - 플레이어가 사라졌거나 너무 오래 걸려도 에너지는 잃지 않음
public class MinionEnergyOrb : MonoBehaviour
{
    public static readonly Color RedColor = new Color(1f, 0.25f, 0.22f);
    public static readonly Color GreenColor = new Color(0.3f, 1f, 0.35f);
    public static readonly Color BlueColor = new Color(0.3f, 0.55f, 1f);

    const int SortingOrder = 160;
    const float OrbAlpha = 0.75f;
    const float StartSpeed = 4.5f;
    const float MaxSpeed = 18f;
    const float Acceleration = 22f;
    const float Steer = 5f;
    const float MaxLifetime = 4f;
    const float ArriveDistance = 0.3f;
    const float AbsorbDuration = 0.12f;

    private SkillElement element;
    private Color color;
    private float amount;
    private bool delivered;
    private Vector2 velocity;
    private float speed, maxSpeed, steer;
    private float baseSize, age, wobbleSeed;
    private SpriteRenderer sr, glow;
    private float baseAlpha, glowAlpha;
    private bool absorbing;
    private float absorbTime;

    private static Transform player;
    private static Collider2D playerCollider;

    public static Color ColorOf(SkillElement e)
    {
        switch (e)
        {
            case SkillElement.Red: return RedColor;
            case SkillElement.Green: return GreenColor;
            case SkillElement.Blue: return BlueColor;
            default: return Color.white;
        }
    }

    // from 위치에서 total 에너지를 count개 구체로 나눠 플레이어에게 날림
    public static void SpawnReward(Vector3 from, SkillElement element, float total, int count)
    {
        if (element != SkillElement.Red && element != SkillElement.Green && element != SkillElement.Blue) return;
        if (total <= 0f) return;
        count = Mathf.Max(1, count);
        Color c = ColorOf(element);

        // 터지는 순간: 색 번쩍임 + 물감 퍼프
        SkillFx.Flash(from, new Color(c.r, c.g, c.b, 0.7f), 0.4f, 2.2f, 0.3f, SortingOrder - 1);
        BossFx.Burst(from, Vector2.up, 8, new Color(c.r, c.g, c.b, 0.6f), 0.5f, 0.05f, 3f, 360f, 0.45f, SortingOrder - 2);

        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(0.3f, 0.55f);
            Vector3 pos = from + (Vector3)(Random.insideUnitCircle * 0.35f);
            var core = BossFx.CreateSprite("EnergyOrb", BossFx.DiscSprite, pos, size, new Color(c.r, c.g, c.b, OrbAlpha), SortingOrder);
            BossFx.CreateSprite("Glow", BossFx.SoftSprite, pos, 1.9f, new Color(c.r, c.g, c.b, OrbAlpha * 0.6f), SortingOrder - 1, core.transform)
                  .transform.localPosition = Vector3.zero;

            // 고르게 사방으로 튀어나온 뒤 플레이어 쪽으로 휘어 들어감
            float ang = (i + Random.Range(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
            Vector2 v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * StartSpeed * Random.Range(0.6f, 1.2f);
            core.gameObject.AddComponent<MinionEnergyOrb>()
                .Init(element, c, total / count, v, MaxSpeed * Random.Range(0.85f, 1.15f), Steer * Random.Range(0.8f, 1.25f));
        }
    }

    private void Init(SkillElement element, Color color, float amount, Vector2 velocity, float maxSpeed, float steer)
    {
        this.element = element;
        this.color = color;
        this.amount = amount;
        this.velocity = velocity;
        this.maxSpeed = maxSpeed;
        this.steer = steer;
        speed = velocity.magnitude;
        baseSize = transform.localScale.x;
        sr = GetComponent<SpriteRenderer>();
        glow = transform.childCount > 0 ? transform.GetChild(0).GetComponent<SpriteRenderer>() : null;
        baseAlpha = sr.color.a;
        glowAlpha = glow != null ? glow.color.a : 0f;
        wobbleSeed = Random.Range(0f, 100f);
    }

    private static bool FindPlayer()
    {
        if (player != null) return true;
        var go = GameObject.FindGameObjectWithTag("Player");
        if (go == null)
        {
            var health = FindAnyObjectByType<PlayerHealth>();
            if (health != null) go = health.gameObject;
        }
        if (go == null) return false;
        player = go.transform;
        playerCollider = go.GetComponent<Collider2D>();
        return true;
    }

    private static Vector3 TargetPosition => playerCollider != null ? (Vector3)playerCollider.bounds.center : player.position;

    void Update()
    {
        age += Time.deltaTime;
        if (!FindPlayer() || age > MaxLifetime)
        {
            Deliver();
            Destroy(gameObject);
            return;
        }

        Vector3 target = TargetPosition;

        if (absorbing)
        {
            // 플레이어 몸에 붙어 쪼그라들며 사라짐
            absorbTime += Time.deltaTime;
            float k = absorbTime / AbsorbDuration;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = Vector3.Lerp(transform.position, target, 0.6f);
            transform.localScale = Vector3.one * baseSize * 0.45f * (1f - k);
            return;
        }

        Vector2 pos = transform.position;
        Vector2 toTarget = (Vector2)target - pos;
        float dist = toTarget.magnitude;

        // 처음엔 퍼져 나가다 점점 빨라지며 플레이어 쪽으로 방향을 틈
        speed = Mathf.Min(maxSpeed, speed + Acceleration * Time.deltaTime);
        Vector2 desired = toTarget / Mathf.Max(dist, 0.0001f) * speed;
        float steerNow = steer * Mathf.Clamp01(age / 0.15f); // 터진 직후 잠깐은 바깥으로 퍼짐
        velocity = Vector2.Lerp(velocity, desired, 1f - Mathf.Exp(-steerNow * Time.deltaTime));

        Vector2 perp = new Vector2(-velocity.y, velocity.x).normalized;
        float wobble = Mathf.Sin((age + wobbleSeed) * 14f) * 0.6f * Mathf.Clamp01(dist / 3f);

        Vector2 step = (velocity + perp * wobble) * Time.deltaTime;
        if (age > 0.1f && (step.magnitude >= dist || dist <= ArriveDistance))
        {
            transform.position = target;
            absorbing = true;
            Deliver();
            return;
        }
        transform.position = pos + step;

        // 플레이어에 가까워질수록 작아지고 진해짐
        float near = Mathf.Clamp01(dist / 2.5f);
        transform.localScale = Vector3.one * baseSize * Mathf.Lerp(0.45f, 1f, near);
        float appear = Mathf.Clamp01(age / 0.12f);
        SetAlpha(sr, baseAlpha * appear);
        if (glow != null) SetAlpha(glow, glowAlpha * appear * near);
    }

    private void Deliver()
    {
        if (delivered) return;
        delivered = true;
        var energy = SkillEnergyManager.SkillEnergyManager_Instance;
        if (energy != null) energy.AddEnergy(element, amount);

        // 흡수되는 순간 플레이어 몸에서 작게 번쩍
        if (player != null) SkillFx.Flash(TargetPosition, new Color(color.r, color.g, color.b, 0.45f), 0.3f, 1.1f, 0.18f, SortingOrder - 1);
    }

    private static void SetAlpha(SpriteRenderer r, float a)
    {
        var c = r.color;
        c.a = a;
        r.color = c;
    }
}
