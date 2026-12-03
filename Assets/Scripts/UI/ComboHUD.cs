using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị Combo Counter ở góc trên-phải HUD cùng thanh đếm ngược & mốc thưởng Linh Khí.
/// </summary>
public class ComboHUD : MonoBehaviour
{
    public GameObject root;
    public TMP_Text countText;
    public TMP_Text bonusText;
    public Image decayFill;

    ComboTracker tracker;
    float punchScale = 1f;
    bool subscribed;

    static readonly Color ColorBase = new Color(1.00f, 0.96f, 0.86f, 1f);
    static readonly Color ColorMid = new Color(1.00f, 0.82f, 0.25f, 1f);
    static readonly Color ColorHigh = new Color(1.00f, 0.56f, 0.16f, 1f);

    void Start()
    {
        TrySubscribe();
        if (root != null)
            root.SetActive(false);
    }

    void OnEnable()
    {
        TrySubscribe();
    }

    void OnDisable()
    {
        if (subscribed && tracker != null)
            tracker.OnComboChanged -= HandleComboChanged;
        subscribed = false;
    }

    void Update()
    {
        if (!subscribed) TrySubscribe();
        if (root == null || !root.activeSelf) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        if (punchScale > 1.001f)
        {
            punchScale = Mathf.Lerp(punchScale, 1f, Time.unscaledDeltaTime * 14f);
            if (punchScale < 1.005f) punchScale = 1f;
            if (countText != null)
                countText.transform.localScale = Vector3.one * punchScale;
        }

        if (decayFill != null && tracker != null)
            decayFill.fillAmount = tracker.DecayNormalized;
    }

    void TrySubscribe()
    {
        if (subscribed) return;
        tracker = ComboTracker.Instance;
        if (tracker == null) return;
        tracker.OnComboChanged += HandleComboChanged;
        subscribed = true;
    }

    void HandleComboChanged(int combo, float bonusMul)
    {
        if (root == null) return;
        if (combo < 2)
        {
            root.SetActive(false);
            return;
        }

        root.SetActive(true);
        punchScale = 1.32f;

        if (countText != null)
        {
            countText.text = $"{combo} HIT";
            countText.color = combo >= 15 ? ColorHigh : (combo >= 10 ? ColorMid : ColorBase);
            countText.transform.localScale = Vector3.one * punchScale;
        }

        if (bonusText != null)
        {
            int pct = Mathf.RoundToInt((bonusMul - 1f) * 100f);
            if (pct > 0)
            {
                bonusText.gameObject.SetActive(true);
                bonusText.text = $"+{pct}% LINH KHÍ";
            }
            else
            {
                bonusText.gameObject.SetActive(false);
            }
        }

        if (decayFill != null && tracker != null)
            decayFill.fillAmount = tracker.DecayNormalized;
    }
}

