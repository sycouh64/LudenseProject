using System.Collections.Generic;
using UnityEngine;

public class RisingVineProjectile : MonoBehaviour
{
    [SerializeField] private float lifetime = 2f;   // 지속 시간
    [SerializeField] private float riseTime = 0.5f; // 솟아오르는 시간

    [SerializeField] protected float projectileSpeed; // 값 받아오기
    [SerializeField] protected float damage;
    [SerializeField] protected Vector2 direction;
    [SerializeField] protected Animator anim;
    [SerializeField] protected float skillDestroyTime;

    [Header("이펙트")]
    [SerializeField] private Color groundColor = new Color(0.35f, 0.85f, 0.2f, 0.75f);
    [SerializeField] private Color leafColor = new Color(0.55f, 0.95f, 0.25f, 0.9f);
    [SerializeField] private Color dirtColor = new Color(0.45f, 0.32f, 0.18f, 0.8f);
    [SerializeField] private int fxOrder = 148;

    // 한 번 솟아오를 때 같은 적은 한 번만 맞음
    private readonly HashSet<EnemyScript> hitTargets = new HashSet<EnemyScript>();
    private bool active;

    protected void Awake()
    {
        anim = GetComponent<Animator>();
        // 탑뷰: 덩굴이 적을 밀어내지 않고 겹쳐서 판정하도록 트리거로 사용
        foreach (var col in GetComponents<Collider2D>()) col.isTrigger = true;
        Destroy(gameObject, 10f);
    }

    public void Init(float dmg, float speed, float time)
    {
        damage = dmg;
        projectileSpeed = speed;
        skillDestroyTime = time;
        active = true;
        anim.SetInteger("fire", 1); // 애니메이션 실행
        Destroy(gameObject, lifetime);

        // 솟아오를 때: 바닥에 초록 파동 + 흙/잎 조각이 튐
        Vector3 basePos = transform.position;
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) basePos = new Vector3(sr.bounds.center.x, sr.bounds.min.y + 0.2f, 0f);
        SkillFx.Ring(basePos, groundColor, 0.5f, 3f, 0.45f, fxOrder, 0.4f);
        SkillFx.Flash(basePos, new Color(groundColor.r, groundColor.g, groundColor.b, 0.5f), 0.6f, 2.4f, 0.4f, fxOrder - 1, 0.4f);
        SkillFx.Shards(basePos, dirtColor, 8, 0.16f, 6f, 0.5f, fxOrder + 1, Vector2.up, 140f, 14f);
        SkillFx.Shards(basePos, leafColor, 6, 0.15f, 5f, 0.6f, fxOrder + 1, Vector2.up, 100f, 6f);

        // 생성 순간 이미 겹쳐 있는 적도 맞춤
        foreach (var col in GetComponents<Collider2D>())
        {
            var results = new List<Collider2D>();
            col.Overlap(ContactFilter2D.noFilter, results);
            foreach (var other in results) TryHit(other);
        }
    }

    void OnTriggerEnter2D(Collider2D other) => TryHit(other);
    void OnTriggerStay2D(Collider2D other) => TryHit(other);

    private void TryHit(Collider2D other)
    {
        if (!active || other == null) return;
        var target = other.GetComponentInParent<EnemyScript>();
        if (target == null || hitTargets.Contains(target)) return;
        hitTargets.Add(target);
        target.TakeDamage(CalculateDamage());
        OnHit(other.bounds.center);
    }

    protected float CalculateDamage()
    {
        return damage;
    }
    protected void OnHit(Vector3 at)
    {
        SkillFx.Shards(at, leafColor, 7, 0.17f, 6f, 0.45f, fxOrder + 4);
        SkillFx.Ring(at, groundColor, 0.4f, 1.8f, 0.3f, fxOrder + 3);
    }
}
