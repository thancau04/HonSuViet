using UnityEngine;

/// <summary>
/// Sóng nước lớn của Boss Thủy Tinh: trượt dài dọc mặt đấu trường (22u), có thể lướt xuyên qua khi đang bất tử.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class WaveShot : MonoBehaviour
{
    [SerializeField] float speed = 9.5f;
    [SerializeField] float maxDistance = 22f;
    [SerializeField] int damage = 14;
    [SerializeField] float knockbackForce = 7f;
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

    public void Init(int dir, int dmg, float spd, float range, LayerMask pLayer, LayerMask gLayer, float kb = 7f)
    {
        direction = dir >= 0 ? 1 : -1;
        damage = dmg;
        speed = Mathf.Max(1f, spd);
        maxDistance = Mathf.Max(1f, range);
        playerLayer = pLayer;
        groundLayer = gLayer;
        knockbackForce = kb;
        traveled = 0f;
        hitPlayer = false;
        initialized = true;

        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(s.x) * direction, s.y, s.z);

        if (rb == null) rb = GetComponent<Rigidbody2D>();
        rb.linearVelocity = new Vector2(direction * speed, 0f);
        AudioManager.Play("boss_wave");
    }

    void FixedUpdate()
    {
        if (!initialized) return;

        float step = speed * Time.fixedDeltaTime;
        traveled += step;
        rb.linearVelocity = new Vector2(direction * speed, 0f);

        if (traveled >= maxDistance || WallAhead())
            Destroy(gameObject);
    }

    bool WallAhead()
    {
        if (groundLayer == 0) return false;
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.55f);
        return Physics2D.Raycast(origin, Vector2.right * direction, 0.7f, groundLayer).collider != null;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hitPlayer) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, new Vector2(direction * knockbackForce, 3.5f)))
        {
            hitPlayer = true;
            PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
            if (tracker != null)
                tracker.ApplySlow(1.2f, 0.80f);
        }
    }
}

