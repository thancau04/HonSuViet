using UnityEngine;

/// <summary>
/// Phát bụi chân liên tục khi Sơn Tinh chạy trên mặt đất và tung bụi khi đáp đất từ trên cao.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
public class PlayerDust : MonoBehaviour
{
    public ParticleSystem runDust;
    public float minRunSpeed = 2f;
    public float runRate = 18f;
    public float landSpeed = 6f;

    PlayerController player;
    Rigidbody2D rb;
    bool wasGrounded = true;
    float minAirVelY;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
        {
            SetRunRate(0f);
            return;
        }

        bool grounded = player.IsGrounded;
        float vx = rb.linearVelocity.x;
        float vy = rb.linearVelocity.y;

        if (!grounded)
            minAirVelY = Mathf.Min(minAirVelY, vy);

        SetRunRate(grounded && !player.IsDashing && Mathf.Abs(vx) > minRunSpeed ? runRate : 0f);

        if (!wasGrounded && grounded && minAirVelY < -landSpeed)
        {
            Vector3 footPos = player.groundCheck != null ? player.groundCheck.position : transform.position;
            FxLibrary.Play("dust", footPos, 1.3f);
        }

        if (grounded)
            minAirVelY = 0f;
        wasGrounded = grounded;
    }

    void SetRunRate(float rate)
    {
        if (runDust == null) return;
        var emission = runDust.emission;
        emission.rateOverTime = rate;
    }
}

