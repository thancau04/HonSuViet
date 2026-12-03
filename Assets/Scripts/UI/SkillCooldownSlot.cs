using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ô kỹ năng Triệu Hồi trên HUD (1 trong 3 slot): hiển thị trạng thái Khóa (?) hoặc Mở khóa,
/// icon linh thú, lớp phủ Radial360, số giây đếm ngược và hiệu ứng nháy sáng khi vừa mở / vừa hồi xong.
/// </summary>
public class SkillCooldownSlot : MonoBehaviour
{
    public PlayerSummon playerSummon;
    public int slotIndex = 0;
    public Image iconImage;
    public Image cooldownOverlay;
    public TMP_Text cooldownText;
    public Image readyFlash;
    public GameObject lockedOverlay;
    public TMP_Text keyBadgeText;
    public string unlockedKeyLabel = "1";

    static readonly Color LockedIconColor = new Color(0.08f, 0.08f, 0.08f, 0.30f);
    static readonly Color LockedBadgeColor = new Color(0.75f, 0.72f, 0.68f, 0.55f);

    bool wasCooling;
    bool wasUnlocked;
    float flashTimer;
    float punchScale = 1f;

    void Start()
    {
        ResolvePlayerSummon();
        RefreshImmediate();
    }

    void Update()
    {
        if (playerSummon == null)
        {
            ResolvePlayerSummon();
            if (playerSummon == null) return;
        }

        bool unlocked = playerSummon.IsSlotUnlocked(slotIndex);
        if (!unlocked)
        {
            if (wasUnlocked)
                ApplyLockedVisuals();
            wasUnlocked = false;
            wasCooling = false;
            return;
        }

        if (!wasUnlocked)
        {
            wasUnlocked = true;
            ApplyUnlockedVisuals();
            flashTimer = 0.45f;
            punchScale = 1.14f;
        }

        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        float remaining = playerSummon.GetCooldownRemaining(slotIndex);
        bool cooling = remaining > 0.001f;

        if (cooldownOverlay != null)
            cooldownOverlay.fillAmount = cooling ? playerSummon.GetCooldownNormalized(slotIndex) : 0f;

        if (cooldownText != null)
        {
            if (cooling)
            {
                if (!cooldownText.gameObject.activeSelf) cooldownText.gameObject.SetActive(true);
                cooldownText.text = remaining >= 1f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0");
            }
            else if (cooldownText.gameObject.activeSelf)
            {
                cooldownText.gameObject.SetActive(false);
            }
        }

        if (wasCooling && !cooling)
        {
            flashTimer = 0.45f;
            punchScale = 1.14f;
        }
        wasCooling = cooling;

        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - Time.unscaledDeltaTime);
            if (readyFlash != null)
            {
                Color c = readyFlash.color;
                c.a = Mathf.Clamp01(flashTimer / 0.45f) * 0.85f;
                readyFlash.color = c;
            }
        }
        else if (readyFlash != null && readyFlash.color.a > 0.001f)
        {
            Color c = readyFlash.color;
            c.a = 0f;
            readyFlash.color = c;
        }

        if (punchScale > 1.001f)
        {
            punchScale = Mathf.Lerp(punchScale, 1f, Time.unscaledDeltaTime * 12f);
            if (punchScale < 1.004f) punchScale = 1f;
            transform.localScale = Vector3.one * punchScale;
        }
    }

    void RefreshImmediate()
    {
        if (readyFlash != null)
        {
            Color c = readyFlash.color;
            c.a = 0f;
            readyFlash.color = c;
        }

        bool unlocked = playerSummon != null && playerSummon.IsSlotUnlocked(slotIndex);
        wasUnlocked = unlocked;
        wasCooling = false;

        if (unlocked)
            ApplyUnlockedVisuals();
        else
            ApplyLockedVisuals();
    }

    void ApplyLockedVisuals()
    {
        SummonSkillData data = playerSummon != null ? playerSummon.GetSlotData(slotIndex) : null;
        if (iconImage != null)
        {
            if (data != null && data.icon != null)
                iconImage.sprite = data.icon;
            iconImage.color = LockedIconColor;
        }
        if (cooldownOverlay != null) cooldownOverlay.fillAmount = 0f;
        if (cooldownText != null) cooldownText.gameObject.SetActive(false);
        if (lockedOverlay != null) lockedOverlay.SetActive(true);
        if (keyBadgeText != null)
        {
            keyBadgeText.text = "?";
            keyBadgeText.color = LockedBadgeColor;
        }
        transform.localScale = Vector3.one;
    }

    void ApplyUnlockedVisuals()
    {
        SummonSkillData data = playerSummon != null ? playerSummon.GetSlotData(slotIndex) : null;
        if (iconImage != null)
        {
            if (data != null && data.icon != null)
                iconImage.sprite = data.icon;
            iconImage.color = Color.white;
        }
        if (cooldownOverlay != null) cooldownOverlay.fillAmount = 0f;
        if (cooldownText != null) cooldownText.gameObject.SetActive(false);
        if (lockedOverlay != null) lockedOverlay.SetActive(false);
        if (keyBadgeText != null)
        {
            keyBadgeText.text = string.IsNullOrEmpty(unlockedKeyLabel) ? (slotIndex + 1).ToString() : unlockedKeyLabel;
            keyBadgeText.color = Color.white;
        }
    }

    void ResolvePlayerSummon()
    {
        if (playerSummon != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) p = GameObject.Find("SonTinh");
        if (p != null) playerSummon = p.GetComponent<PlayerSummon>();
    }
}
