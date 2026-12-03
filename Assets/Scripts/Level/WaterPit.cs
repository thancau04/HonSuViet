using UnityEngine;

/// <summary>
/// Hố nước nguy hiểm: gây sát thương và đưa Player tức thì về respawnPoint kèm triệt tiêu vận tốc rơi.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class WaterPit : MonoBehaviour
{
    public int damage = 10;
    public Transform respawnPoint;
    public int enemyKillEnergyReward = 15;

    void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Enemy"))
        {
            EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
            if (enemy != null && enemy.State != EnemyState.Dead)
            {
                FxLibrary.Play("splash", other.transform.position, 1.2f);
                Health eh = enemy.GetComponent<Health>();
                if (eh != null && !eh.IsDead)
                    eh.TakeDamage(eh.maxHealth + 999, Vector2.zero, DamageKind.SilentKill);
                PlayerEnergy pe = FindAnyObjectByType<PlayerEnergy>();
                if (pe != null && enemyKillEnergyReward > 0)
                    pe.Add(enemyKillEnergyReward);
            }
            return;
        }

        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;

        FxLibrary.Play("splash", other.transform.position, 1.2f);
        Health h = other.GetComponentInParent<Health>();
        if (h != null && damage > 0)
            h.TakeDamage(damage, Vector2.zero, DamageKind.Hazard);

        if (respawnPoint != null && (h == null || !h.IsDead))
        {
            Transform root = h != null ? h.transform : other.transform;
            root.position = respawnPoint.position;
            Rigidbody2D rb = root.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
    }
}

