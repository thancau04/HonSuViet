using UnityEngine;

/// <summary>
/// Sóng nước trượt sát mặt đất do Cua Tướng phóng ra khi bổ càng: buộc Sơn Tinh nhảy né.
/// Tự hủy khi đi hết tầm, gặp mép vực hoặc đụng tường/rào chắn.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class CrabWave : MonoBehaviour
{
    [SerializeField] float speed = 7.5f;
    [SerializeField] float maxDistance = 4.5f;
    [SerializeField] int damage = 12;
    [SerializeField] float knockbackForce = 5f;
    [SerializeField] LayerMask playerLayer;
    [SerializeField] LayerMask groundLayer;

    Rigidbody2D rb;
    int direction = 1;
    float traveled;
    bool initialized;
    bool hitPlayer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
    }

    public void Init(int dir, int dmg, float spd, float range, LayerMask pLayer, LayerMask gLayer)
    {
        direction = dir >= 0 ? 1 : -1;
        damage = dmg;
        speed = Mathf.Max(0.5f, spd);
        maxDistance = Mathf.Max(0.5f, range);
        playerLayer = pLayer;
        groundLayer = gLayer;
        traveled = 0f;
        hitPlayer = false;
        initialized = true;

        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(s.x) * direction, s.y, s.z);

        if (rb == null) rb = GetComponent<Rigidbody2D>();
        rb.linearVelocity = new Vector2(direction * speed, 0f);
    }

    void FixedUpdate()
    {
        if (!initialized) return;

        float step = speed * Time.fixedDeltaTime;
        traveled += step;
        rb.linearVelocity = new Vector2(direction * speed, 0f);

        if (traveled >= maxDistance || !GroundBelow() || WallAhead())
            Destroy(gameObject);
    }

    bool GroundBelow()
    {
        if (groundLayer == 0) return true;
        Vector2 origin = (Vector2)transform.position + new Vector2(direction * 0.45f, 0.2f);
        return Physics2D.Raycast(origin, Vector2.down, 1.0f, groundLayer).collider != null;
    }

    bool WallAhead()
    {
        if (groundLayer == 0) return false;
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.35f);
        return Physics2D.Raycast(origin, Vector2.right * direction, 0.55f, groundLayer).collider != null;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hitPlayer) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, new Vector2(direction * knockbackForce, 3f)))
        {
            hitPlayer = true;
            PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
            if (tracker != null)
                tracker.ApplySlow(1.2f, 0.80f);
        }
    }
}

