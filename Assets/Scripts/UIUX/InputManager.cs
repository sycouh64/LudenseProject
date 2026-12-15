using UnityEngine;
using UnityEngine.InputSystem;
using System;
using static SkillList;
using static EnemyList;
using static SkillArbiter;
using static PlayerElementManager;
using NUnit.Framework.Constraints;
using System.Collections.Generic;

public class InputManager : MonoBehaviour
{
    // 스킬 사용 입력 스크립트

    private Enemy enemy_1;
    private EnemySpawnManager spawnManager;

    private List<Action> tabActionList;
    private int tabIndex = 0;

    [Header("맵")]
    [SerializeField] private GameObject mapPanel; // M키로 토글할 맵 UI


    void Start()
    {
        tabActionList = new List<Action>()
        {
            () => PlayerElementManager_Instance.ElementChange(1), // Red
            () => PlayerElementManager_Instance.ElementChange(2), // Green
            () => PlayerElementManager_Instance.ElementChange(3), // Blue
        };
        spawnManager = GetComponent<EnemySpawnManager>();
        enemy_1 = new Enemy_1(spawnManager);
    }
    public void OnSkill_1(InputValue value)
    {
        SkillArbiter_Instance.SkillDecider(0);
    }
    public void OnSkill_2(InputValue value)
    {
        SkillArbiter_Instance.SkillDecider(1);
    }
    public void OnSkill_3(InputValue value)
    {
        SkillArbiter_Instance.SkillDecider(2);
    }
    public void OnSkill_4(InputValue value)
    {
        SkillArbiter_Instance.SkillDecider(3);
    }

    public void OnEnemy(InputValue value)
    {
        enemy_1.Activate(new Vector2(1f, 0f));
    }

    public void OnTab(InputValue value)
    {
        if (!value.isPressed) return;

        // 현재 색 다음 색으로 (빨강 -> 초록 -> 파랑 -> 빨강). 에너지가 없는 색은 건너뜀
        var manager = PlayerElementManager_Instance;
        var before = manager.playerCurrentElement;
        tabIndex = (int)before % tabActionList.Count; // None(0)/Red(1) -> 다음은 각각 Red/Green
        if (before == PlayerElement.None) tabIndex = 0;
        for (int i = 0; i < tabActionList.Count; i++)
        {
            tabActionList[tabIndex].Invoke();
            tabIndex = (tabIndex + 1) % tabActionList.Count;
            if (manager.playerCurrentElement != before) break;
        }

        // 색이 바뀌면 켜져 있던 걸음 스킬은 자동으로 꺼짐
        if (manager.playerCurrentElement != before) ElementWalkerSkill.TurnOff();
    }


    public void OnMap(InputValue value)
    {
        if (!value.isPressed) return;
        // 미니맵(내 위치·보스 위치)이 있으면 그걸 여닫음
        if (MinimapHUD.Instance != null) { MinimapHUD.Instance.Toggle(); return; }
        if (mapPanel == null) return;

        mapPanel.SetActive(!mapPanel.activeSelf);
    }
}
