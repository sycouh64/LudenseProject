using UnityEngine;
using static EnemyList;
using static SkillList;
public class EntitySpawnController : MonoBehaviour
{
    private Enemy enemy_1;
    private EnemySpawnManager enemySpawnManager;
    void Start()
    {
        enemySpawnManager = GetComponent<EnemySpawnManager>();
        enemy_1 = new Enemy_1(enemySpawnManager);

        // 게임 시작 시 기본 적(Enemy 프리팹, sinclair) 자동 생성은 하지 않음
    }

}
