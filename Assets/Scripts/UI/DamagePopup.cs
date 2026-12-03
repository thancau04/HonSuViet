using System;
using TMPro;
using UnityEngine;

public enum PopupStyle { Normal, Crit, Deflect, Special, PlayerHurt, Heal, Status }

/// <summary>
/// Một số sát thương / hồi máu bay lên trong không gian 2D, cập nhật bằng unscaledDeltaTime
/// để mượt qua HitStop và tự đóng băng khi Pause/Upgrade/End.
/// </summary>
public class DamagePopup : MonoBehaviour
{
    public TMP_Text label;

    Vector3 originPos;
    Color baseColor;
    float baseScale = 1f;
    PopupStyle style;
    float sideSign = 1f;
    float duration = 0.65f;
    float elapsed;
    bool active;
    Action<DamagePopup> onFinished;

    void Awake()
    {
        if (label == null)
            label = GetComponent<TMP_Text>();
    }

    public void Show(string text, Color color, float scale, PopupStyle popupStyle, Vector3 worldPos, float sideDir, Action<DamagePopup> finishCallback)
    {
        if (label == null)
            label = GetComponent<TMP_Text>();

        originPos = worldPos;
        baseColor = color;
        baseScale = scale;
        style = popupStyle;
        sideSign = sideDir >= 0f ? 1f : -1f;
        onFinished = finishCallback;
        elapsed = 0f;
        active = true;

        duration = popupStyle switch
        {
            PopupStyle.Crit => 0.80f,
            PopupStyle.Deflect => 0.75f,
            PopupStyle.Special => 0.80f,
            PopupStyle.PlayerHurt => 0.75f,
            PopupStyle.Heal => 0.85f,
            PopupStyle.Status => 0.95f,
            _ => 0.65f
        };

        transform.position = originPos;
        transform.localScale = Vector3.one * baseScale;

        if (label != null)
        {
            label.text = text;
            label.color = baseColor;
        }

        gameObject.SetActive(true);
    }

    void Update()
    {
        if (!active) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        Vector3 offset = Vector3.zero;
        float scaleMul = 1f;

        switch (style)
        {
            case PopupStyle.Crit:
                offset = new Vector3(sideSign * 0.14f * t, 1.25f * EaseOutCubic(t), 0f);
                scaleMul = t < 0.22f
                    ? Mathf.Lerp(1.50f, 1.15f, t / 0.22f)
                    : Mathf.Lerp(1.15f, 0.96f, (t - 0.22f) / 0.78f);
                break;

            case PopupStyle.Deflect:
                offset = new Vector3(sideSign * 0.45f * EaseOutCubic(t), 0.95f * Mathf.Sin(t * Mathf.PI * 0.65f) + 0.35f * t, 0f);
                scaleMul = t < 0.20f ? Mathf.Lerp(1.35f, 1.0f, t / 0.20f) : 1.0f;
                break;

            case PopupStyle.Special:
                float shakeX = t < 0.16f ? Mathf.Sin(elapsed * 95f) * 0.08f * (1f - t / 0.16f) : 0f;
                offset = new Vector3(shakeX, 1.20f * EaseOutCubic(t), 0f);
                scaleMul = t < 0.24f
                    ? Mathf.Lerp(1.40f, 1.05f, t / 0.24f)
                    : Mathf.Lerp(1.05f, 0.96f, (t - 0.24f) / 0.76f);
                break;

            case PopupStyle.PlayerHurt:
                float arcY = 0.65f * t - 0.95f * t * t;
                offset = new Vector3(sideSign * 0.48f * t, arcY, 0f);
                scaleMul = t < 0.18f ? Mathf.Lerp(1.22f, 1.0f, t / 0.18f) : 1.0f;
                break;

            case PopupStyle.Heal:
                offset = new Vector3(0f, 1.15f * EaseOutQuad(t), 0f);
                scaleMul = t < 0.20f ? Mathf.Lerp(0.88f, 1.04f, t / 0.20f) : 1.0f;
                break;

            case PopupStyle.Status:
                offset = new Vector3(0f, 1.10f * EaseOutCubic(t), 0f);
                scaleMul = t < 0.20f
                    ? Mathf.Lerp(1.35f, 1.05f, t / 0.20f)
                    : 1.05f;
                break;

            default:
                offset = new Vector3(sideSign * 0.10f * t, 0.95f * EaseOutQuad(t), 0f);
                scaleMul = t < 0.18f ? Mathf.Lerp(1.18f, 1.0f, t / 0.18f) : 1.0f;
                break;
        }

        transform.position = originPos + offset;
        transform.localScale = Vector3.one * (baseScale * scaleMul);

        if (label != null)
        {
            float alpha = t < 0.55f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f);
            Color c = baseColor;
            c.a = baseColor.a * alpha;
            label.color = c;
        }

        if (elapsed >= duration)
        {
            active = false;
            gameObject.SetActive(false);
            onFinished?.Invoke(this);
        }
    }

    static float EaseOutQuad(float x) => 1f - (1f - x) * (1f - x);
    static float EaseOutCubic(float x) { float inv = 1f - x; return 1f - inv * inv * inv; }
}

