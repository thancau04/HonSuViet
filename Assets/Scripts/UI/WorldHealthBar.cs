using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh máu World-Space gắn trực tiếp dưới Root của quái (không bị lật theo Visual).
/// Tự ẩn khi đầy máu hoặc khi chết, kèm thanh tụt chậm (trail) cập nhật bằng unscaledDeltaTime.
/// </summary>
public class WorldHealthBar : MonoBehaviour
{
    public Health targetHealth;
    public GameObject visualRoot;
    public Image mainFill;
    public Image trailFill;
    public bool hideWhenFull = true;
    public float trailDelay = 0.14f;
    public float trailSpeed = 4.5f;

    float trailTimer;
    float lastRatio = 1f;
    bool subscribed;

    void Awake()
    {
        if (targetHealth == null)
            targetHealth = GetComponentInParent<Health>();
    }

    void OnEnable()
    {
        Subscribe();
    }

    void Start()
    {
        Subscribe();
        if (targetHealth != null)
            Refresh(targetHealth.CurrentHealth, targetHealth.maxHealth, immediate: true);
        else if (visualRoot != null)
            visualRoot.SetActive(false);
    }

    void OnDisable()
    {
        Unsubscribe();
    }

    void Update()
    {
        if (visualRoot == null || !visualRoot.activeSelf) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;
        if (trailFill == null || mainFill == null) return;

        if (trailFill.fillAmount > mainFill.fillAmount)
        {
            if (trailTimer > 0f)
            {
                trailTimer -= Time.unscaledDeltaTime;
                return;
            }
            float next = Mathf.Lerp(trailFill.fillAmount, mainFill.fillAmount, Time.unscaledDeltaTime * trailSpeed);
            trailFill.fillAmount = Mathf.Abs(next - mainFill.fillAmount) < 0.002f ? mainFill.fillAmount : next;
        }
        else
        {
            trailFill.fillAmount = mainFill.fillAmount;
        }
    }

    void Subscribe()
    {
        if (subscribed || targetHealth == null) return;
        targetHealth.OnHealthChanged += HandleHealthChanged;
        targetHealth.OnDeath += HandleDeath;
        subscribed = true;
    }

    void Unsubscribe()
    {
        if (!subscribed || targetHealth == null) return;
        targetHealth.OnHealthChanged -= HandleHealthChanged;
        targetHealth.OnDeath -= HandleDeath;
        subscribed = false;
    }

    void HandleHealthChanged(int current, int max)
    {
        Refresh(current, max, immediate: false);
    }

    void HandleDeath()
    {
        if (visualRoot != null)
            visualRoot.SetActive(false);
    }

    void Refresh(int current, int max, bool immediate)
    {
        if (targetHealth != null && targetHealth.IsDead)
        {
            if (visualRoot != null) visualRoot.SetActive(false);
            return;
        }

        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        bool shouldShow = current > 0 && (!hideWhenFull || current < max);
        if (visualRoot != null)
            visualRoot.SetActive(shouldShow);

        if (mainFill != null)
            mainFill.fillAmount = ratio;

        if (trailFill != null)
        {
            if (immediate || ratio >= lastRatio)
            {
                trailFill.fillAmount = ratio;
                trailTimer = 0f;
            }
            else if (trailFill.fillAmount > ratio)
            {
                trailTimer = trailDelay;
            }
        }

        lastRatio = ratio;
    }
}

