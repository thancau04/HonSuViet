using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh máu Boss Thủy Tinh: gắn trên object cha luôn bật, ẩn/hiện Root khi vào đấu trường,
/// đổi màu khi xuống dưới mốc 50% Phase 2.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    public static BossHealthBar Instance { get; private set; }

    public GameObject root;
    public Image fillImage;
    public TMP_Text nameText;
    public TMP_Text hpText;
    public TMP_Text statusBadgeText;
    public RectTransform phaseMarker;
    public float smoothSpeed = 10f;
    public Color phase1Color = new Color(0.15f, 0.82f, 1.0f, 1f);
    public Color phase2Color = new Color(0.90f, 0.22f, 0.21f, 1f);

    Health boundHealth;
    float targetFill = 1f;
    Color currentPhaseColor;

    void Awake()
    {
        Instance = this;
        currentPhaseColor = phase1Color;
        if (statusBadgeText != null)
            statusBadgeText.gameObject.SetActive(false);
        if (root != null)
            root.SetActive(false);
    }

    void OnDestroy()
    {
        Unbind();
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (root == null || !root.activeSelf || fillImage == null) return;
        if (Mathf.Abs(fillImage.fillAmount - targetFill) > 0.0001f)
        {
            float next = Mathf.Lerp(fillImage.fillAmount, targetFill, Time.unscaledDeltaTime * smoothSpeed);
            fillImage.fillAmount = Mathf.Abs(next - targetFill) < 0.001f ? targetFill : next;
        }

        bool vuln = boundHealth != null && boundHealth.IsVulnerable;
        if (statusBadgeText != null && statusBadgeText.gameObject.activeSelf != vuln)
            statusBadgeText.gameObject.SetActive(vuln);
        if (vuln)
        {
            float pulse = 0.30f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f);
            fillImage.color = Color.Lerp(currentPhaseColor, new Color(1f, 0.72f, 0.24f, 1f), pulse);
        }
        else
        {
            fillImage.color = currentPhaseColor;
        }
    }

    public void Bind(Health bossHealth, string displayName)
    {
        Unbind();
        if (bossHealth == null) return;

        boundHealth = bossHealth;
        boundHealth.OnHealthChanged += HandleHealthChanged;
        boundHealth.OnDeath += HandleBossDeath;

        if (nameText != null)
            nameText.text = string.IsNullOrEmpty(displayName) ? "THỦY TINH" : displayName.ToUpper();
        if (root != null)
            root.SetActive(true);

        HandleHealthChanged(boundHealth.CurrentHealth, boundHealth.maxHealth);
        if (fillImage != null)
            fillImage.fillAmount = targetFill;
    }

    public void Unbind()
    {
        if (boundHealth != null)
        {
            boundHealth.OnHealthChanged -= HandleHealthChanged;
            boundHealth.OnDeath -= HandleBossDeath;
            boundHealth = null;
        }
        if (statusBadgeText != null)
            statusBadgeText.gameObject.SetActive(false);
        if (root != null)
            root.SetActive(false);
    }

    void HandleHealthChanged(int current, int max)
    {
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        targetFill = ratio;
        if (fillImage != null)
        {
            currentPhaseColor = ratio <= 0.5f ? phase2Color : phase1Color;
            currentPhaseColor.a = 1f;
            fillImage.color = currentPhaseColor;
        }
        if (hpText != null)
            hpText.text = $"{current} / {max}";
    }

    void HandleBossDeath()
    {
        Unbind();
    }
}

