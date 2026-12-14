using UnityEngine;
using System.Collections;
using static SkillEnergyManager;
using static SkillList;
using static PlayerStats;
using System;

public class SkillExecutor : MonoBehaviour
{
    // 모노싱글톤
    private static SkillExecutor _Instance;

    // 외부에서 접근할 통로 (get 프로퍼티)
    public static SkillExecutor SkillExecutor_Instance
    {
        get
        {
            // 1. 인스턴스가 아직 없다면 씬에서 찾아본다.
            if (_Instance == null)
            {
                _Instance = FindFirstObjectByType<SkillExecutor>();

                // 2. 씬에도 없다면, 하이어라키에 새로 오브젝트를 만든다.
                if (_Instance == null)
                {
                    GameObject go = new GameObject("GameManager");
                    _Instance = go.AddComponent<SkillExecutor>();
                }
            }
            return _Instance;
        }
    }

    // 유니티 초기화 함수
    private void Awake()
    {
        if (_Instance != null && _Instance != this)
        {
            // 이미 인스턴스가 존재하면 자신을 파괴
            Destroy(gameObject);
            return;
        }

        _Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    [SerializeField] GameObject fireballPrefab; // 프리팹 연결
    [SerializeField] GameObject risingVinePrefab;
    [SerializeField] GameObject icicleShotPrefab;
    [SerializeField] GameObject leafStormPrefab;
    [SerializeField] GameObject FireFieldPrefab;
    [SerializeField] GameObject PoisonFieldPrefab;
    [SerializeField] GameObject FrozenFieldPrefab;
    [SerializeField] ElementWalkerSkill elementWalkerSkill;


    [Header("정렬 순서 (탑뷰)")]
    [Tooltip("투사체가 보스/적 위에 보이도록")]
    [SerializeField] private int projectileSortingOrder = 150;
    [Tooltip("장판은 바닥 바로 위 (캐릭터 아래)")]
    [SerializeField] private int fieldSortingOrder = -500;

    // 테스트/디버그용: 값이 있으면 마우스 대신 이 월드 좌표를 조준
    public static Vector3? DebugAimOverride;

    // 스킬 조준 지점 (마우스 월드 좌표)
    public static Vector3 MouseWorld()
    {
        if (DebugAimOverride.HasValue) return DebugAimOverride.Value;
        Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0;
        return mousePos;
    }

    private static void SetSortingOrder(GameObject obj, int order)
    {
        foreach (var r in obj.GetComponentsInChildren<SpriteRenderer>(true)) r.sortingOrder = order;
    }

    private int leafCount = 3; // 잎 개수
    private float leafInterval = 0.1f; // 잎 간의 시간 텀 (초)
    [SerializeField] private GameObject meteorPrefab;
    public void Execute(Skill skill)
    {
        switch (skill.skillName)
        {
            case "파이어볼":
                SpawnFireball(skill);
                break;
            case "메테오":
                SpawnMeteor(skill);
                break;
            case "무기발화":
                // ActivateIgniteWeapon();
                break;
            case "고드름발사":
                StartCoroutine(SpawnIcicleShot(skill));
                break;
            case "솟아오르는덩쿨":
                SpawnRisingVine(skill);
                break;
            case "리프스톰":
                StartCoroutine(SpawnLeafStorm(skill));
                break;
            case "불의걸음":
                FireWalker(skill);
                break;
            case "자연의걸음":
                NatureWalker(skill);
                break;
            case "차가운걸음":
                FrozenWalker(skill);
                break;
            case "불바다":
                SpawnFireField(skill);
                break;
            case "독무":
                SpawnPoisonField(skill);
                break;
            case "블리자드":
                SpawnFrozenField(skill);
                break;
            case "만년설":
                ActivateWeolyeomSword(skill);
                break;
        }
    }

    void SpawnFireball(Skill skill)
    {
        float finalDamage = PlayerStats_Instance.CalculateDamage(skill);
        // 마우스 위치 (조준 지점)
        Vector3 mousePos = MouseWorld();

        // 캐릭터 → 마우스 방향 벡터 계산
        Vector2 direction = (mousePos - transform.position).normalized;
        // 파이어볼 생성
        var obj = Instantiate(fireballPrefab, transform.position, Quaternion.identity);
        SetSortingOrder(obj, projectileSortingOrder);
        obj.GetComponent<FireballProjectile>().Init(direction, skill, finalDamage); // 파이어볼 스크립트의 Init 호출
    }

    void SpawnMeteor(Skill skill) 
    {
        float finalDamage = PlayerStats_Instance.CalculateDamage(skill);
        // 마우스 위치 (조준 지점)
        Vector3 mousePos = MouseWorld();

        // 시작 위치: 목표 지점 기준 왼쪽 위
        Vector3 startOffset = new Vector3(-8f, 6f, 0);  // 좌측 상단 거리 조절
        Vector3 startPos = mousePos + startOffset;

        var obj = Instantiate(meteorPrefab, startPos, Quaternion.identity);
        SetSortingOrder(obj, projectileSortingOrder);
        obj.GetComponent<MeteorProjectile>().Init(startPos, skill, finalDamage);
    }
    void SpawnRisingVine(Skill skill)
    {
        // 탑뷰: 바닥 감지 없이 마우스 위치에 바로 생성
        Vector3 spawnPos = MouseWorld();
        var obj = Instantiate(risingVinePrefab, spawnPos, Quaternion.identity);
        SetSortingOrder(obj, projectileSortingOrder);
        obj.GetComponent<RisingVineProjectile>().Init(PlayerStats_Instance.CalculateDamage(skill), skill.skillSpeed, skill.skillTime);
    }

    private IEnumerator SpawnLeafStorm(Skill skill)
    {
        // 마우스 위치 (조준 지점)
        Vector3 mousePos = MouseWorld();
        Vector2 baseDirection = (mousePos - transform.position).normalized;
        float finalDamage = PlayerStats_Instance.CalculateDamage(skill);
        for (int i = 0; i < leafCount; i++)
        {
            float yOffset = 0;
            yOffset = (i % 2) * 0.2f;
            Vector3 spawnPos = transform.position + new Vector3(0, yOffset, 0);
            var obj = Instantiate(leafStormPrefab, spawnPos, Quaternion.identity);
            SetSortingOrder(obj, projectileSortingOrder);
            obj.GetComponent<LeafStormProjectile>().Init(baseDirection, skill, finalDamage);

            // 다음 잎까지 대기
            yield return new WaitForSeconds(leafInterval);
        }
    }
    private IEnumerator SpawnIcicleShot(Skill skill)
    {
        float finalDamage = PlayerStats_Instance.CalculateDamage(skill);
        // 마우스 위치 (조준 지점)
        Vector3 mousePos = MouseWorld();
        Vector2 baseDirection = (mousePos - transform.position).normalized;

        for (int i = 0; i < leafCount; i++)
        {
            float yOffset = 0;
            yOffset = (i % 2) * 0.2f;
            Vector3 spawnPos = transform.position + new Vector3(0, yOffset, 0);

            var obj = Instantiate(icicleShotPrefab, spawnPos, Quaternion.identity);
            SetSortingOrder(obj, projectileSortingOrder);
            obj.GetComponent<IcicleShotProjectile>().Init(baseDirection, skill, finalDamage);

            // 다음 잎까지 대기
            yield return new WaitForSeconds(leafInterval);
        }
    }
    void ActivateWeolyeomSword(Skill skill)
    {
        float finalDamage = PlayerStats_Instance.CalculateDamage(skill);
        if (PlayerNormalAttack.Instance != null)
        {
            PlayerNormalAttack.Instance.ActivateWeolyeomSword(finalDamage);
        }
    }

    void FireWalker(Skill skill)
    {
        elementWalkerSkill.Init(skill);
    }
    void NatureWalker(Skill skill)
    {
        elementWalkerSkill.Init(skill);
    }
    void FrozenWalker(Skill skill)
    {
        elementWalkerSkill.Init(skill);
    }

    void SpawnFireField(Skill skill)
    {
        // 탑뷰: 바닥 감지 없이 마우스 위치에 바로 생성
        Vector3 spawnPos = MouseWorld();
        var obj = Instantiate(FireFieldPrefab, spawnPos, Quaternion.identity);
        SetSortingOrder(obj, fieldSortingOrder);
    }
    void SpawnPoisonField(Skill skill)
    {
        // 탑뷰: 바닥 감지 없이 마우스 위치에 바로 생성
        Vector3 spawnPos = MouseWorld();
        var obj = Instantiate(PoisonFieldPrefab, spawnPos, Quaternion.identity);
        SetSortingOrder(obj, fieldSortingOrder);
    }
    void SpawnFrozenField(Skill skill)
    {
        // 탑뷰: 바닥 감지 없이 마우스 위치에 바로 생성
        Vector3 spawnPos = MouseWorld();
        var obj = Instantiate(FrozenFieldPrefab, spawnPos, Quaternion.identity);
        SetSortingOrder(obj, fieldSortingOrder);
    }
}
