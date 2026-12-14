using UnityEngine;

// 플레이어 스킬 이펙트 공용 도구 (스프라이트는 BossFx가 코드로 생성한 것 사용, 이미지 에셋 불필요)
//  - Ring   : 퍼지면서 사라지는 테두리 원 (flatten < 1 이면 바닥에 깔린 납작한 원)
//  - Flash  : 퍼지면서 사라지는 부드러운 빛
//  - Shards : 사방으로 튀는 작은 조각 (얼음 파편, 나뭇잎 조각 등)
//  - SkillTrail : 움직이는 투사체 뒤로 연기/반짝이를 남기는 컴포넌트
public static class SkillFx
{
    public static void Ring(Vector3 pos, Color color, float startDiameter, float endDiameter, float life, int order, float flatten = 1f)
    {
        var sr = BossFx.CreateSprite("FxRing", BossFx.RingSprite, pos, 1f, color, order);
        sr.gameObject.AddComponent<SkillFxScaleFade>().Init(startDiameter, endDiameter, life, flatten, 0f);
    }

    public static void Flash(Vector3 pos, Color color, float startDiameter, float endDiameter, float life, int order, float flatten = 1f)
    {
        var sr = BossFx.CreateSprite("FxFlash", BossFx.SoftSprite, pos, 1f, color, order);
        sr.gameObject.AddComponent<SkillFxScaleFade>().Init(startDiameter, endDiameter, life, flatten, 0f);
    }

    // count개의 작은 조각이 사방(또는 dir 쪽 spread 각도 안)으로 튐
    public static void Shards(Vector3 pos, Color color, int count, float size, float speed, float life, int order,
                              Vector2 dir = default, float spreadDegrees = 360f, float gravity = 0f)
    {
        if (dir == Vector2.zero) dir = Vector2.up;
        dir.Normalize();
        for (int i = 0; i < count; i++)
        {
            float angle = Random.Range(-spreadDegrees, spreadDegrees) * 0.5f;
            Vector2 v = (Vector2)(Quaternion.Euler(0, 0, angle) * dir) * speed * Random.Range(0.45f, 1f);
            var sr = BossFx.CreateSprite("FxShard", BossFx.DiscSprite, pos, size, color, order);
            float s = size * Random.Range(0.6f, 1.2f);
            sr.gameObject.AddComponent<SkillFxShard>().Init(v, s, life * Random.Range(0.7f, 1.2f), gravity);
        }
    }
}

// 크기를 키우며 사라짐
public class SkillFxScaleFade : MonoBehaviour
{
    private float from, to, life, age, flatten, spin;
    private SpriteRenderer sr;
    private float startAlpha;

    public void Init(float from, float to, float life, float flatten, float spin)
    {
        this.from = from;
        this.to = to;
        this.life = Mathf.Max(0.05f, life);
        this.flatten = flatten;
        this.spin = spin;
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr.color.a;
        Apply(0f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / life;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        Apply(t);
    }

    private void Apply(float t)
    {
        float ease = 1f - (1f - t) * (1f - t);
        float d = Mathf.Lerp(from, to, ease);
        transform.localScale = new Vector3(d, d * flatten, 1f);
        if (spin != 0f) transform.Rotate(0f, 0f, spin * Time.deltaTime);
        var c = sr.color;
        c.a = startAlpha * (1f - t);
        sr.color = c;
    }
}

// 튀어나가며 작아지고 사라지는 조각
public class SkillFxShard : MonoBehaviour
{
    private Vector2 velocity;
    private float size, life, age, gravity;
    private SpriteRenderer sr;
    private float startAlpha;

    public void Init(Vector2 velocity, float size, float life, float gravity)
    {
        this.velocity = velocity;
        this.size = size;
        this.life = Mathf.Max(0.05f, life);
        this.gravity = gravity;
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr.color.a;
        // 길쭉한 조각 느낌
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        transform.localScale = new Vector3(size * 1.6f, size * 0.7f, 1f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / life;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        velocity.y -= gravity * Time.deltaTime;
        velocity *= 1f - 2.5f * Time.deltaTime; // 공기 저항
        transform.position += (Vector3)(velocity * Time.deltaTime);
        float s = size * (1f - t * 0.6f);
        transform.localScale = new Vector3(s * 1.6f, s * 0.7f, 1f);
        var c = sr.color;
        c.a = startAlpha * (1f - t * t);
        sr.color = c;
    }
}

// 투사체 꼬리: 일정 간격으로 연기 퍼프 + (선택) 반짝이 조각
public class SkillTrail : MonoBehaviour
{
    public Color smokeColor = new Color(1f, 1f, 1f, 0.5f);
    public float smokeStartSize = 0.4f;
    public float smokeEndSize = 0.9f;
    public float smokeLife = 0.4f;
    public float interval = 0.03f;
    public Color sparkleColor = new Color(1f, 1f, 1f, 0f); // 알파 0이면 반짝이 없음
    public float sparkleChance = 0.4f;
    public float sparkleSize = 0.12f;
    public int sortingOrder = 148;

    private float timer;
    private Vector3 lastPos;

    void Start() => lastPos = transform.position;

    void Update()
    {
        Vector3 pos = transform.position;
        Vector2 back = (Vector2)(lastPos - pos);
        lastPos = pos;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;

        BossFx.Burst(pos, back.sqrMagnitude > 0f ? back : Vector2.up, 1, smokeColor, smokeStartSize, smokeEndSize,
                     1.5f, 60f, smokeLife, sortingOrder);

        if (sparkleColor.a > 0f && Random.value < sparkleChance)
        {
            Vector3 p = pos + (Vector3)(Random.insideUnitCircle * smokeStartSize * 0.5f);
            SkillFx.Shards(p, sparkleColor, 1, sparkleSize, 1.2f, 0.35f, sortingOrder + 1, back, 120f);
        }
    }

    public static SkillTrail Attach(GameObject target, Color smoke, float startSize, float endSize, float life, float interval, int order)
    {
        var t = target.AddComponent<SkillTrail>();
        t.smokeColor = smoke;
        t.smokeStartSize = startSize;
        t.smokeEndSize = endSize;
        t.smokeLife = life;
        t.interval = interval;
        t.sortingOrder = order;
        return t;
    }
}
