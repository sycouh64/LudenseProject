using UnityEngine;
using static SkillList;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public abstract class ElementFieldSkill : MonoBehaviour
{
    protected float projectileSpeed; // 값 받아오기
    protected float interval = 1;
    [SerializeField] protected Animator anim;
    protected float skillDestroyTime = 5;


    [SerializeField] protected DebuffType debuffType;

    private List<EnemyScript> targetsInField = new List<EnemyScript>();


    // Update is called once per frame
    protected virtual void Awake()
    {
        StartCoroutine(TickDebuffApply());
        anim = GetComponent<Animator>();
        Destroy(gameObject, skillDestroyTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<EnemyScript>(out var target))
        {
            target.AddDebuff(debuffType, 5);
            if (!targetsInField.Contains(target)) targetsInField.Add(target);
            OnEnemyEnterField(other);
        }
        if (other.CompareTag("Player"))
        {
            OnPlayerEnterField();
        }
    }
    void OnTriggerExit2D(Collider2D other)
    {
        if (other.TryGetComponent<EnemyScript>(out var target))
        {
            // 장판을 벗어난 적은 더 이상 디버프를 갱신하지 않음
            targetsInField.Remove(target);
            OnEnemyExitField(other);
        }

        if (other.CompareTag("Player"))
        {
            OnPlayerExitField();
        }
    }

    private IEnumerator TickDebuffApply()
    {
        while (true) 
        {
            targetsInField.RemoveAll(t => t == null); // 죽어서 사라진 적 정리
            foreach (var target in targetsInField.ToList())
            {
                target.AddDebuff(debuffType, 5);
            }
            yield return new WaitForSeconds(1);
        }
    }
    protected void OnEnemyEnterField(Collider2D other) { }
    protected void OnEnemyExitField(Collider2D other) { }
    protected void OnPlayerEnterField() { }
    protected void OnPlayerExitField() { }


}
