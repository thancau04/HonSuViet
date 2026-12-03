using UnityEngine;

/// <summary>
/// Bệ đá di chuyển mượt giữa pointA ↔ pointB (gắn PlatformEffector2D 1 chiều để không cản raycast Linh Thú),
/// kéo Sơn Tinh theo delta trong FixedUpdate và tự gỡ bám tức thì khi nhảy/chết/respawn.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlatformEffector2D))]
public class MovingPlatform : MonoBehaviour
{
    public Vector2 offsetA = Vector2.zero;
    public Vector2 offsetB = new Vector2(4f, 0f);
    public float cycleDuration = 4.0f;
    [Range(0f, 6.283f)] public float startPhase = 0f;

    public bool IsPlayerRiding => ridingPlayer != null;
    public Vector2 CurrentDelta { get; private set; }

    Rigidbody2D rb;
    BoxCollider2D col;
    Vector2 basePos;
    float elapsed;

    PlayerController ridingPlayer;
    Rigidbody2D ridingPlayerRb;
    Health ridingPlayerHealth;
    float lastContactFixedTime = -10f;

    void Reset()
    {
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
        }
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box != null) box.usedByEffector = true;
        PlatformEffector2D eff = GetComponent<PlatformEffector2D>();
        if (eff != null)
        {
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        col = GetComponent<BoxCollider2D>();
        if (col != null) col.usedByEffector = true;

        PlatformEffector2D eff = GetComponent<PlatformEffector2D>();
        if (eff != null)
        {
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }

        basePos = rb.position;
    }

    void FixedUpdate()
    {
        elapsed += Time.fixedDeltaTime;
        float period = Mathf.Max(0.4f, cycleDuration);
        float t = 0.5f - 0.5f * Mathf.Cos(elapsed * (2f * Mathf.PI / period) + startPhase);
        Vector2 targetPos = Vector2.Lerp(basePos + offsetA, basePos + offsetB, t);
        Vector2 prevPos = rb.position;
        CurrentDelta = targetPos - prevPos;
        rb.MovePosition(targetPos);

        if (ridingPlayer != null)
        {
            bool stale = (Time.fixedTime - lastContactFixedTime) > 0.14f;
            bool dead = ridingPlayerHealth != null && ridingPlayerHealth.IsDead;
            bool jumping = ridingPlayerRb != null && ridingPlayerRb.linearVelocity.y > 0.6f;
            float maxHoriz = (col != null ? col.bounds.extents.x : 1.5f) + 1.4f;
            float dx = Mathf.Abs(ridingPlayer.transform.position.x - targetPos.x);
            float dy = Mathf.Abs(ridingPlayer.transform.position.y - targetPos.y);

            if (stale || dead || jumping || ridingPlayer.IsDashing || dx > maxHoriz || dy > 2.4f)
            {
                ClearRider();
            }
            else if (ridingPlayerRb != null)
            {
                ridingPlayerRb.position += CurrentDelta;
            }
        }
    }

    void OnCollisionEnter2D(Collision2D collision) => CheckRider(collision);
    void OnCollisionStay2D(Collision2D collision) => CheckRider(collision);

    void OnCollisionExit2D(Collision2D collision)
    {
        if (ridingPlayer != null && collision.gameObject == ridingPlayer.gameObject)
            ClearRider();
    }

    void CheckRider(Collision2D collision)
    {
        if (collision.gameObject.layer != LayerMask.NameToLayer("Player")) return;

        bool stoodOnTop = false;
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y < -0.5f)
            {
                stoodOnTop = true;
                break;
            }
        }
        if (!stoodOnTop) return;

        PlayerController pc = collision.gameObject.GetComponent<PlayerController>();
        if (pc == null || pc.IsDashing) return;

        Rigidbody2D prb = collision.gameObject.GetComponent<Rigidbody2D>();
        if (prb != null && prb.linearVelocity.y > 0.6f) return;

        ridingPlayer = pc;
        ridingPlayerRb = prb;
        ridingPlayerHealth = collision.gameObject.GetComponent<Health>();
        lastContactFixedTime = Time.fixedTime;
    }

    public void ClearRider()
    {
        ridingPlayer = null;
        ridingPlayerRb = null;
        ridingPlayerHealth = null;
    }
}

