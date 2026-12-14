using UnityEngine;
using static SkillList;

public abstract class DisposableProjectile : MonoBehaviour
{
    [SerializeField] protected float projectileSpeed; // 값 받아오기
    [SerializeField] protected Vector2 direction;
    [SerializeField] protected Animator anim;
    [SerializeField] protected float skillDestroyTime;
    [SerializeField] protected float finalDamage;
    protected virtual void Awake()
    {   
        anim = GetComponent<Animator>();
        Destroy(gameObject, 10f);
    }

    public virtual void Init(Vector2 dir, Skill skill, float finalDmg)
    {
        finalDamage = finalDmg;
        direction = dir.normalized;
        projectileSpeed = skill.skillSpeed;
        skillDestroyTime = skill.skillTime;
        OnFire();
    }

    // false면 날아가는 도중에 닿은 적에게 피해를 주지 않음 (메테오처럼 도착 지점에서 터지는 스킬)
    protected virtual bool HitOnContact => true;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!HitOnContact) return;
        if (other.TryGetComponent<EnemyScript>(out var target))
        {
            target.TakeDamage(finalDamage);
            OnHit();
            Destroy(gameObject);
        }
    }

    protected virtual void OnFire() { }
    // 충돌 시 추가 처리 — 필요하면 자식 클래스에서 오버라이드
    protected virtual void OnHit() { }
}
