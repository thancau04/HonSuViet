using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Điều khiển Sơn Tinh đi bộ nhẹ nhàng trong cảnh kết thúc Điện Phong Châu (tách biệt hoàn toàn khỏi Combat/HUD).
/// </summary>
public class EndingPlayerWalk : MonoBehaviour
{
    public Transform visual;
    public Animator animator;
    public ParticleSystem runDust;
    public float moveSpeed = 6.5f;
    public float minX = -12.2f;
    public float maxX = 1.4f;

    public bool CanMove { get; set; } = true;
    public int FacingDir { get; private set; } = 1;
    public float MinX => minX;
    public float MaxX => maxX;

    static readonly int HashSpeed = Animator.StringToHash("Speed");
    static readonly int HashVelocityY = Animator.StringToHash("VelocityY");
    static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");

    float baseVisualScaleX = 1.15f;

    void Awake()
    {
        if (visual != null)
            baseVisualScaleX = Mathf.Max(0.01f, Mathf.Abs(visual.localScale.x));
        if (animator == null && visual != null)
            animator = visual.GetComponentInChildren<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    public void SetBounds(float min, float max)
    {
        minX = min;
        maxX = Mathf.Max(min, max);
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, minX, maxX);
        transform.position = p;
    }

    public void SetPositionX(float x)
    {
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(x, minX, maxX);
        transform.position = p;
    }

    public void SetFacing(int dir)
    {
        FacingDir = dir >= 0 ? 1 : -1;
        if (visual != null)
            visual.localScale = new Vector3(FacingDir * baseVisualScaleX, visual.localScale.y, 1f);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        float inputX = 0f;
        if (CanMove && Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) inputX -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) inputX += 1f;
        }

        if (Mathf.Abs(inputX) > 0.01f)
            SetFacing(inputX > 0f ? 1 : -1);

        Vector3 p = transform.position;
        float prevX = p.x;
        p.x = Mathf.Clamp(p.x + inputX * moveSpeed * Time.deltaTime, minX, maxX);
        transform.position = p;

        float actualSpeed = Time.deltaTime > 0.0001f ? Mathf.Abs(p.x - prevX) / Time.deltaTime : 0f;
        bool moving = CanMove && actualSpeed > 0.1f;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.SetBool(HashIsGrounded, true);
            animator.SetFloat(HashVelocityY, 0f);
            animator.SetFloat(HashSpeed, moving ? actualSpeed : 0f);
        }

        if (runDust != null)
        {
            if (moving && !runDust.isPlaying) runDust.Play();
            else if (!moving && runDust.isPlaying) runDust.Stop();
        }
    }
}

