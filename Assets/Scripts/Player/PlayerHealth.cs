using UnityEngine;

public class PlayerHealth : MonoBehaviour, IHasHP
{
    [SerializeField] public float maxHP = 100;
    [SerializeField] private float currentHP;

    [SerializeField] public float speed = 20;
    [SerializeField] public static float currentSpeed;
    [Range(0f, 1f)] public float defense = 0f; // 0 to 1 사이의 값


    // 플레이어가 죽었을 때 (사망 화면 등이 구독)
    public static event System.Action<PlayerHealth> OnPlayerDied;
    public bool IsDead { get; private set; }

    public float CurrentHP => currentHP;
    public float MaxHP => maxHP;
    public float CurrentSpeed=> currentSpeed;
    public float OriginalSpeed => speed;
    private void Awake()
    {
        currentHP = maxHP;
    }

    public void TakeDamage(float damage)
    {
        if (IsDead) return;
        float finalDamage = damage * (1f - defense);
        currentHP -= Mathf.RoundToInt(finalDamage);

        if (currentHP <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (IsDead) return;
        IsDead = true;
        currentHP = 0;
        Debug.Log("Player Died!");
        // 죽은 자리에서 색 에너지가 하늘로 흩어지며 플레이어가 사라짐
        gameObject.AddComponent<PlayerDeathDissolve>();
        OnPlayerDied?.Invoke(this);
    }
}