using UnityEngine;

/// <summary>
/// Nối trạng thái & sự kiện nhận sát thương/chết của kẻ thù và Boss với AudioManager + FxLibrary.
/// </summary>
[RequireComponent(typeof(EnemyBase), typeof(Health))]
public class EnemyAudio : MonoBehaviour
{
    public string hitSfx = "enemy_hit";
    public string attackSfx = "";
    public string deathSfx = "enemy_death";
    public float fxOffsetY = 0.5f;

    EnemyBase enemy;
    Health health;
    EnemyState lastState = EnemyState.Idle;

    void Awake()
    {
        enemy = GetComponent<EnemyBase>();
        health = GetComponent<Health>();
    }

    void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
        health.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        health.OnDeath -= HandleDeath;
    }

    void Update()
    {
        EnemyState s = enemy.State;
        if (s == lastState) return;
        lastState = s;

        if (s == EnemyState.Attack && !string.IsNullOrEmpty(attackSfx))
            AudioManager.Play(attackSfx);
    }

    void HandleDamaged(int damage, Vector2 knockback)
    {
        if (health.CurrentHealth <= 0) return;
        if (!string.IsNullOrEmpty(hitSfx))
            AudioManager.Play(hitSfx);
        FxLibrary.Play("hit", transform.position + Vector3.up * fxOffsetY);
    }

    void HandleDeath()
    {
        if (!string.IsNullOrEmpty(deathSfx))
            AudioManager.Play(deathSfx);
        FxLibrary.Play("death", transform.position + Vector3.up * fxOffsetY, enemy is ThuyTinh ? 1.8f : 1f);
    }
}

