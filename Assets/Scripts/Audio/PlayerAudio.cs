using UnityEngine;

/// <summary>
/// Nối các sự kiện hành động của Sơn Tinh với AudioManager và hiệu ứng hạt FxLibrary.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(PlayerCombat), typeof(PlayerSpecial))]
[RequireComponent(typeof(Health))]
public class PlayerAudio : MonoBehaviour
{
    PlayerController player;
    PlayerCombat combat;
    PlayerSpecial special;
    Health health;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        special = GetComponent<PlayerSpecial>();
        health = GetComponent<Health>();
    }

    void OnEnable()
    {
        player.OnJump += HandleJump;
        player.OnDash += HandleDash;
        combat.OnAttackStarted += HandleAttack;
        special.OnImpact += HandleSpecial;
        health.OnDamaged += HandleDamaged;
        health.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        player.OnJump -= HandleJump;
        player.OnDash -= HandleDash;
        combat.OnAttackStarted -= HandleAttack;
        special.OnImpact -= HandleSpecial;
        health.OnDamaged -= HandleDamaged;
        health.OnDeath -= HandleDeath;
    }

    void HandleJump() => AudioManager.Play("player_jump");

    void HandleDash()
    {
        AudioManager.Play("player_dash");
        Vector3 footPos = player.groundCheck != null ? player.groundCheck.position : transform.position;
        FxLibrary.Play("dust", footPos, 1.15f);
    }

    void HandleAttack(int combo) => AudioManager.Play("player_attack" + (combo + 1));

    void HandleSpecial() => AudioManager.Play("special");

    void HandleDamaged(int damage, Vector2 knockback)
    {
        if (health.CurrentHealth <= 0) return;
        AudioManager.Play("player_hurt");
        FxLibrary.Play("hurt", transform.position + Vector3.up * 0.8f);
    }

    void HandleDeath()
    {
        AudioManager.Play("player_death");
        FxLibrary.Play("hurt", transform.position + Vector3.up * 0.8f, 1.3f);
    }
}

