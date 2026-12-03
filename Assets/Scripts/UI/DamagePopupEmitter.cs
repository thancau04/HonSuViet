using UnityEngine;

/// <summary>
/// Lắng nghe Health trên nhân vật / quái / Boss để phát số sát thương & hồi máu qua DamagePopupManager.
/// </summary>
[RequireComponent(typeof(Health))]
public class DamagePopupEmitter : MonoBehaviour
{
    public float popupOffsetY = 1.4f;
    public bool isPlayerTarget;

    Health health;
    bool subscribed;

    void Awake()
    {
        health = GetComponent<Health>();
    }

    void OnEnable()
    {
        Subscribe();
    }

    void Start()
    {
        Subscribe();
    }

    void OnDisable()
    {
        if (!subscribed || health == null) return;
        health.OnDamagedDetailed -= HandleDamagedDetailed;
        health.OnHealed -= HandleHealed;
        subscribed = false;
    }

    void Subscribe()
    {
        if (subscribed || health == null) return;
        health.OnDamagedDetailed += HandleDamagedDetailed;
        health.OnHealed += HandleHealed;
        subscribed = true;
    }

    void HandleDamagedDetailed(int damage, Vector2 knockback, DamageKind kind)
    {
        if (kind == DamageKind.SilentKill) return;
        DamagePopupManager.SpawnDamage(transform.position + Vector3.up * popupOffsetY, damage, kind, isPlayerTarget);
    }

    void HandleHealed(int amount)
    {
        DamagePopupManager.SpawnHeal(transform.position + Vector3.up * popupOffsetY, amount);
    }
}

