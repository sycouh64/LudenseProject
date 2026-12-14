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
        OnHit();
    }

    protected float CalculateDamage()
    {
        return damage;
    }
    protected void OnHit()
    {
        // animator.Play("LeafHit");
    }
}
