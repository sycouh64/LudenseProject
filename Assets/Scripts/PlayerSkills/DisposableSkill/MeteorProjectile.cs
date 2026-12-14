using UnityEngine;
using static SkillList;

public class MeteorProjectile : DisposableProjectile
{
    [SerializeField] private float speed = 5f;

    private Vector3 startPos;
    private Vector3 targetPos;
    private float journeyLength;    // 전체 이동 거리
    private float distanceCovered;  // 현재까지 이동한 거리

    [SerializeField] private Vector3 startScale = new Vector3(0.3f, 0.3f, 1f); // 시작 크기
    [SerializeField] private Vector3 endScale = new Vector3(10f, 10f, 1f);        // 도착 크기
    [Tooltip("도착 지점 폭발 반경")]
    [SerializeField] private float explosionRadius = 3f;
    [SerializeField] private Color explosionColor = new Color(1f, 0.45f, 0.15f, 0.75f);

    private bool exploded;

    // 탑뷰: 하늘에서 떨어지는 메테오는 날아가는 도중이 아니라 도착 지점에서 터짐
    protected override bool HitOnContact => false;


    public override void Init(Vector2 dir, Skill skill, float finalDmg)
    {
        finalDamage = finalDmg;
        // 마우스 위치 (목표 지점)
        Vector3 mousePos = SkillExecutor.MouseWorld();
        
        startPos = dir;
        targetPos = mousePos;
        projectileSpeed = skill.skillSpeed;
        skillDestroyTime = skill.skillTime;

        journeyLength = Vector3.Distance(startPos, targetPos);
        transform.localScale = startScale;

        // 회전 적용 없이 방향 벡터만 저장
        direction = (targetPos - startPos).normalized;

        // anim.Play("MeteorFly");
    }

    void Update()
    {
        if (exploded) return;
        transform.Translate(direction * speed * Time.deltaTime, Space.World);

        distanceCovered = Vector3.Distance(startPos, transform.position);
        float progress = Mathf.Clamp01(distanceCovered / journeyLength);
        transform.localScale = Vector3.Lerp(startScale, endScale, progress);

        if (progress >= 1f) Explode();
    }

    private void Explode()
    {
        exploded = true;
        transform.position = targetPos;

        // 반경 안의 적에게 한 번씩 피해
        var hit = new System.Collections.Generic.HashSet<EnemyScript>();
        foreach (var col in Physics2D.OverlapCircleAll(targetPos, explosionRadius))
        {
            var target = col.GetComponentInParent<EnemyScript>();
            if (target != null && hit.Add(target)) target.TakeDamage(finalDamage);
        }

        // 폭발 연기
        BossFx.Burst(targetPos, Vector2.up, 14, explosionColor, explosionRadius * 0.5f, explosionRadius * 1.6f,
                     explosionRadius * 3f, 360f, 0.6f, 160);
        BossFx.Burst(targetPos, Vector2.up, 8, new Color(0.25f, 0.2f, 0.2f, 0.6f), explosionRadius * 0.4f, explosionRadius * 1.3f,
                     explosionRadius * 2f, 360f, 0.9f, 159);
        OnHit();
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(exploded || targetPos != Vector3.zero ? targetPos : transform.position, explosionRadius);
    }

    protected override void OnHit()
    {
        // animator.Play("LeafHit");
    }

}
