using UnityEngine;

/// <summary>
/// Luồng gió núi Tản Viên: đẩy Sơn Tinh vọt lên cao ~5.2u (vượt trần nhảy thường 3.0u) để lên tầng trên/lối bí mật.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class UpdraftGeyser : MonoBehaviour
{
    public float launchVelocityY = 17.6f;
    public float triggerCooldown = 0.25f;

    float nextLaunchTime = -10f;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(1.8f, 2.6f);
            col.offset = new Vector2(0f, 1.3f);
        }
    }

    void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other) => TryLaunch(other);
    void OnTriggerStay2D(Collider2D other) => TryLaunch(other);

    void TryLaunch(Collider2D other)
    {
        if (Time.time < nextLaunchTime) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;

        Rigidbody2D rb = other.GetComponentInParent<Rigidbody2D>();
        Health h = other.GetComponentInParent<Health>();
        if (rb == null || (h != null && h.IsDead)) return;

        if (rb.linearVelocity.y < launchVelocityY * 0.9f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, launchVelocityY);
            nextLaunchTime = Time.time + triggerCooldown;
            PlayerStatusTracker tracker = other.GetComponentInParent<PlayerStatusTracker>();
            if (tracker != null)
                tracker.ApplyUpdraft(0.75f);
            AudioManager.Play("player_dash");
            FxLibrary.Play("dust", transform.position + Vector3.up * 0.4f, 1.15f);
        }
    }
}

