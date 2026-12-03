using TMPro;
using UnityEngine;

/// <summary>
/// Dải gợi ý điều khiển ở đầu màn chơi: hiển thị theo thời gian thực rồi mờ dần bằng unscaledDeltaTime.
/// </summary>
public class ControlsHint : MonoBehaviour
{
    public CanvasGroup canvasGroup;
    public TMP_Text label;
    public float showSeconds = 10f;
    public float fadeSeconds = 1.5f;

    float timer;
    bool dismissed;

    void Awake()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
    }

    void Update()
    {
        if (dismissed) return;

        if ((UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) ||
            RelicUnlockModal.IsAnyOpen ||
            (GameManager.Instance != null && GameManager.Instance.HasEnded))
        {
            dismissed = true;
            gameObject.SetActive(false);
            return;
        }

        timer += Time.unscaledDeltaTime;
        if (timer < showSeconds) return;

        float t = fadeSeconds > 0.01f ? (timer - showSeconds) / fadeSeconds : 1f;
        if (canvasGroup != null)
            canvasGroup.alpha = 1f - Mathf.Clamp01(t);

        if (t >= 1f)
        {
            dismissed = true;
            gameObject.SetActive(false);
        }
    }
}

