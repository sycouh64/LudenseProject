using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 마우스 왼쪽 클릭(Light 액션)으로 원형 투사체(일반공격)를 발사한다.
/// 우렴검 스킬이 활성화되면 일반공격 4회 동안 그 뒤로 파란 투사체를 추가로 발사한다.
/// </summary>
public class PlayerNormalAttack : MonoBehaviour
{
    public static PlayerNormalAttack Instance { get; private set; }

    [Header("투사체 프리팹")]
    [SerializeField] private GameObject normalProjectilePrefab; // 원형 일반공격
    [SerializeField] private GameObject swordProjectilePrefab;  // 우렴검 파란 투사체

    [Header("일반공격 설정")]
    [SerializeField] private float normalDamage = 1f;
    [SerializeField] private float projectileSpeed = 12f;
    [SerializeField] private Transform firePoint; // 없으면 자신의 위치 사용

    [Header("우렴검 설정")]
    [SerializeField] private int swordAttackCount = 4; // 지속 공격 횟수
    [SerializeField] private float swordBehindOffset = 0.6f; // 일반공격 뒤로 나오는 거리

    private int swordAttacksRemaining = 0;

    [Header("우렴검 이펙트")]
    [SerializeField] private Color swordColor = new Color(0.35f, 0.7f, 1f, 0.55f);
    [SerializeField] private Color swordSparkColor = new Color(0.85f, 0.95f, 1f, 0.95f);
    [SerializeField] private int swordFxOrder = 148;

    private void Awake()
    {
        Instance = this;
    }

    // PlayerInput(SendMessages) — 마우스 왼쪽 클릭(Light 액션)
    public void OnLight(InputValue value)
    {
        if (value != null && !value.isPressed) return;
        // 설정 버튼·조작법 패널을 누른 클릭은 공격으로 치지 않음
        if (GameMenuHUD.PointerOverMenu) return;

        Vector2 dir = AimDirection();
        Vector3 origin = firePoint != null ? firePoint.position : transform.position;

        FireNormal(origin, dir);

        // 우렴검 버프가 남아 있으면 뒤로 파란 투사체 추가 발사
        if (swordAttacksRemaining > 0)
        {
            FireSword(origin, dir);
            swordAttacksRemaining--;
        }
    }

    private void FireNormal(Vector3 origin, Vector2 dir)
    {
        if (normalProjectilePrefab == null) return;
        var obj = Instantiate(normalProjectilePrefab, origin, Quaternion.identity);
        obj.GetComponent<NormalAttackProjectile>()?.Init(dir, normalDamage, projectileSpeed);
    }

    private void FireSword(Vector3 origin, Vector2 dir)
    {
        if (swordProjectilePrefab == null) return;
        // 일반공격 "뒤"에서 나오도록 진행 방향 반대편으로 살짝 offset
        Vector3 spawnPos = origin - (Vector3)(dir * swordBehindOffset);
        var obj = Instantiate(swordProjectilePrefab, spawnPos, Quaternion.identity);
        var proj = obj.GetComponent<NormalAttackProjectile>();
        proj?.Init(dir, swordDamage, projectileSpeed);

        // 파란 검기 꼬리 + 명중 시 푸른 섬광
        var trail = SkillTrail.Attach(obj, swordColor, 0.35f, 0.8f, 0.25f, 0.025f, swordFxOrder);
        trail.sparkleColor = swordSparkColor;
        trail.sparkleChance = 0.45f;
        trail.sparkleSize = 0.1f;
        SkillFx.Flash(spawnPos, swordColor, 0.4f, 1.4f, 0.2f, swordFxOrder + 2);
        if (proj != null)
        {
            Color c = swordColor, s = swordSparkColor;
            int order = swordFxOrder;
            proj.onHit = p =>
            {
                SkillFx.Flash(p, c, 0.5f, 2f, 0.25f, order + 3);
                SkillFx.Ring(p, s, 0.3f, 1.8f, 0.3f, order + 4);
                SkillFx.Shards(p, s, 8, 0.13f, 7f, 0.35f, order + 4, dir, 150f);
            };
        }
    }

    // 우렴검 데미지 (스킬 발동 시 SkillExecutor가 전달)
    private float swordDamage = 2f;

    /// <summary>
    /// 우렴검 스킬 발동 — 이후 일반공격 swordAttackCount회 동안 파란 투사체가 추가된다.
    /// </summary>
    public void ActivateWeolyeomSword(float damage)
    {
        swordDamage = damage;
        swordAttacksRemaining = swordAttackCount;

        // 발동: 플레이어 주변으로 푸른 기운이 퍼지고 파편이 솟음
        Vector3 p = transform.position;
        SkillFx.Flash(p, swordColor, 0.8f, 3.2f, 0.4f, swordFxOrder + 2);
        SkillFx.Ring(p, swordSparkColor, 0.6f, 3.4f, 0.45f, swordFxOrder + 3);
        SkillFx.Shards(p, swordSparkColor, 12, 0.14f, 7f, 0.45f, swordFxOrder + 3);
    }

    private Vector2 AimDirection()
    {
        if (Camera.main == null) return Vector2.right;
        Vector3 mouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mouse.z = 0f;
        Vector3 basePos = firePoint != null ? firePoint.position : transform.position;
        Vector2 dir = (mouse - basePos);
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
    }
}
