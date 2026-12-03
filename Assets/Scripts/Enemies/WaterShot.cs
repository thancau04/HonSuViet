using UnityEngine;

/// <summary>
/// Đạn tia nước của Cá Phun Nước: hỗ trợ bay 2D (xiên tối đa ±35°),
/// có thể bị Sơn Tinh đánh phản ngược lại quái (gây 2x sát thương + khựng + cộng Linh Khí).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class WaterShot : MonoBehaviour
{
    [SerializeField] float lifetime = 4f;

    Rigidbody2D rb;
    SpriteRenderer sr;
    int damage;
    Vector2 moveDir = Vector2.right;
    float speed;
    float knockbackForce = 4f;
    LayerMask playerLayer;
    LayerMask groundLayer;
    bool initialized;
    bool consumed;
    bool deflected;
    float elapsed;

    public bool IsDeflected => deflected;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        sr = GetComponentInChildren<SpriteRenderer>();

        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    public void Init(int damage, int direction, float speed, LayerMask playerLayer, LayerMask groundLayer, float knockbackForce = 4f)
    {
        Init(damage, new Vector2(direction >= 0 ? 1f : -1f, 0f), speed, playerLayer, groundLayer, knockbackForce);
    }

    public void Init(int damage, Vector2 dir, float speed, LayerMask playerLayer, LayerMask groundLayer, float knockbackForce = 4f)
    {
        this.damage = damage;
        this.moveDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        this.speed = Mathf.Max(0f, speed);
        this.playerLayer = playerLayer;
        this.groundLayer = groundLayer;
        this.knockbackForce = knockbackForce;
        this.initialized = true;
        this.consumed = false;
        this.deflected = false;
        this.elapsed = 0f;

        ApplyOrientation();

        if (rb == null) rb = GetComponent<Rigidbody2D>();
        rb.linearVelocity = this.moveDir * this.speed;
        AudioManager.Play("water_shot");
    }

    public bool Deflect(int deflectDirX, PlayerEnergy rewardEnergy = null)
    {
        if (consumed || deflected) return false;

        deflected = true;
        elapsed = 0f;

        Vector2 rev = -moveDir;
        if (deflectDirX != 0)
        {
            float targetSign = deflectDirX >= 0 ? 1f : -1f;
            if (Mathf.Abs(rev.x) < 0.25f) rev.x = targetSign;
            else rev.x = Mathf.Abs(rev.x) * targetSign;
        }
        moveDir = rev.normalized;
        speed *= 1.4f;
        damage = Mathf.Max(damage * 2, 20);
        knockbackForce = Mathf.Max(knockbackForce * 1.5f, 6f);

        ApplyOrientation();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.color = new Color(0.55f, 1f, 0.78f, 1f);

        if (rb != null) rb.linearVelocity = moveDir * speed;
        if (ComboTracker.Instance != null) ComboTracker.Instance.RegisterHit();
        if (rewardEnergy != null) rewardEnergy.AddWithCombo(12);
        if (FeedbackManager.Instance != null)
        {
            FeedbackManager.Instance.HitStop(0.06f);
            FeedbackManager.Instance.Shake(0.10f, 0.14f);
        }
        AudioManager.Play("deflect");
        FxLibrary.Play("deflect", transform.position);
        DamagePopupManager.SpawnStatus(transform.position + Vector3.up * 0.4f, "PHẢN ĐÒN!", new Color(0.302f, 1f, 0.792f, 1f), 1.15f);
        return true;
    }

    void ApplyOrientation()
    {
        int signX = moveDir.x >= 0f ? 1 : -1;
        float localAngle = Mathf.Atan2(moveDir.y, Mathf.Abs(moveDir.x)) * Mathf.Rad2Deg;
        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(s.x) * signX, Mathf.Abs(s.y), s.z);
        transform.rotation = Quaternion.Euler(0f, 0f, signX > 0 ? localAngle : -localAngle);
    }

    void Update()
    {
        if (!initialized || consumed) return;
        elapsed += Time.deltaTime;
        if (elapsed >= lifetime)
            Destroy(gameObject);
    }

    void FixedUpdate()
    {
        if (!initialized || consumed) return;
        rb.linearVelocity = moveDir * speed;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (consumed) return;
        int layerBit = 1 << other.gameObject.layer;

        if ((layerBit & groundLayer) != 0)
        {
            consumed = true;
            FxLibrary.Play("splash", transform.position);
            Destroy(gameObject);
            return;
        }

        if (!deflected && (layerBit & playerLayer) != 0)
        {
            Health h = other.GetComponentInParent<Health>();
            if (h != null && !h.IsDead)
            {
                int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
                float pushX = (moveDir.x >= 0f ? 1f : -1f) * knockbackForce;
                if (h.TakeDamage(dmg, new Vector2(pushX, 2f)))
                {
                    PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
                    if (tracker != null)
                        tracker.ApplySlow(1.2f, 0.80f);
                }
            }
            consumed = true;
            FxLibrary.Play("splash", transform.position);
            Destroy(gameObject);
            return;
        }

        if (deflected && other.gameObject.layer == LayerMask.NameToLayer("Enemy"))
        {
            IWorldInteractableHit interactable = other.GetComponentInParent<IWorldInteractableHit>();
            if (interactable != null && interactable.OnWorldHit(WorldHitSource.DeflectedWaterShot, transform.position, null, null))
            {
                consumed = true;
                FxLibrary.Play("splash", transform.position);
                Destroy(gameObject);
                return;
            }

            EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
            Health h = other.GetComponentInParent<Health>();
            if (h != null && !h.IsDead)
            {
                if (enemy != null) enemy.ForceInterrupt();
                float pushX = (moveDir.x >= 0f ? 1f : -1f) * knockbackForce;
                // Phản đạn xuyên giáp gây sát thương trực tiếp
                if (h.TakeDamage(damage, new Vector2(pushX, 3f), DamageKind.Deflected))
                {
                    if (ComboTracker.Instance != null) ComboTracker.Instance.RegisterHit();
                }
                consumed = true;
                FxLibrary.Play("splash", transform.position);
                Destroy(gameObject);
            }
        }
    }
}
