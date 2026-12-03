using UnityEngine;

/// <summary>
/// Mị Nương trong Điện Phong Châu: Idle & Walk mặc định quay mặt PHẢI (+1),
/// đứng nhìn TRÁI lúc đầu và lật PHẢI đi sánh bước theo Sơn Tinh khi được gả hôn.
/// </summary>
public class MiNuongFollower : MonoBehaviour
{
    public Transform visual;
    public Animator animator;
    public float moveSpeed = 5.8f;
    public float followDistance = 1.6f;
    public float startWalkThreshold = 1.75f;
    public float stopWalkThreshold = 1.45f;

    public bool IsFollowing { get; private set; }
    public float CurrentFacingSign => visual != null ? Mathf.Sign(visual.localScale.x) : 1f;

    static readonly int HashSpeed = Animator.StringToHash("Speed");

    Transform followTarget;
    float baseScaleX = 1f;
    bool isWalking;

    void Awake()
    {
        if (visual == null)
        {
            Transform v = transform.Find("Visual");
            if (v != null) visual = v;
        }
        if (visual != null)
        {
            baseScaleX = Mathf.Max(0.01f, Mathf.Abs(visual.localScale.x));
            // Khởi đầu đứng cạnh Vua Hùng nhìn sang trái về phía Sơn Tinh
            visual.localScale = new Vector3(-baseScaleX, visual.localScale.y, 1f);
        }
        if (animator == null && visual != null)
            animator = visual.GetComponentInChildren<Animator>();
    }

    public void StartFollowing(Transform target)
    {
        followTarget = target;
        IsFollowing = true;
        isWalking = false;
        SetFacing(1);
    }

    public void SetFacing(int dir)
    {
        int d = dir >= 0 ? 1 : -1;
        if (visual != null)
            visual.localScale = new Vector3(d * baseScaleX, visual.localScale.y, 1f);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (!IsFollowing || followTarget == null)
        {
            UpdateAnim(0f);
            return;
        }

        float desiredX = followTarget.position.x - followDistance;
        float dx = desiredX - transform.position.x;
        float absDx = Mathf.Abs(dx);

        if (!isWalking && absDx > startWalkThreshold)
            isWalking = true;
        else if (isWalking && absDx <= stopWalkThreshold)
            isWalking = false;

        if (isWalking)
        {
            float dir = dx >= 0f ? 1f : -1f;
            SetFacing(dir >= 0f ? 1 : -1);
            float step = Mathf.Min(absDx, moveSpeed * Time.deltaTime);
            Vector3 p = transform.position;
            p.x += dir * step;
            transform.position = p;
            UpdateAnim(moveSpeed);
        }
        else
        {
            SetFacing(1);
            UpdateAnim(0f);
        }
    }

    void UpdateAnim(float spd)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetFloat(HashSpeed, spd);
    }
}

