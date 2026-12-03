using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hiệu ứng di chuột & bấm chọn (Scale + Highlight + Outline/Glow + Icon) chạy bằng unscaledDeltaTime,
/// hoạt động mượt ngay cả khi Time.timeScale == 0f và tự động reset sạch khi bật/tắt panel.
/// </summary>
public class UIHoverEffect : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler
{
    [Header("Tỉ lệ & Tốc độ (Unscaled)")]
    public float hoverScale = 1.06f;
    public float pressScale = 0.97f;
    public float smoothSpeed = 16f;

    [Header("Đồ họa & Màu sắc")]
    public Graphic targetGraphic;
    public Color hoverColor = Color.white;
    public Color pressColor = new Color(0.88f, 0.84f, 0.78f, 1f);

    [Header("Viền phát sáng (Tùy chọn)")]
    public CanvasGroup glowOverlay;
    public Outline hoverOutline;
    public Color glowColor = new Color(1f, 0.851f, 0.490f, 1f);
    [Range(0f, 1f)] public float glowMaxAlpha = 0.85f;

    [Header("Icon bên trong (Tùy chọn)")]
    public RectTransform optionalIconTransform;
    public float iconHoverScale = 1.07f;
    public Color iconHoverColor = Color.white;

    [Header("Âm thanh UI")]
    public bool playHoverAudio = true;
    public bool playClickAudio = true;

    public event Action OnHovered;
    public event Action OnClicked;

    Selectable selectable;
    Graphic iconGraphic;
    Vector3 baseScale = Vector3.one;
    Vector3 iconBaseScale = Vector3.one;
    Color baseColor = Color.white;
    Color iconBaseColor = Color.white;

    bool initialized;
    bool isHovered;
    bool isSelected;
    bool isPressed;
    float currentGlowAlpha;

    bool CanInteract => selectable == null || selectable.IsInteractable();

    void Awake()
    {
        CacheInitialState();
    }

    void OnEnable()
    {
        ResetImmediate();
    }

    void OnDisable()
    {
        ResetImmediate();
    }

    void CacheInitialState()
    {
        if (initialized) return;
        initialized = true;

        selectable = GetComponent<Selectable>();
        if (targetGraphic == null)
            targetGraphic = GetComponent<Graphic>();

        baseScale = transform.localScale;
        if (targetGraphic != null)
            baseColor = targetGraphic.color;

        if (optionalIconTransform != null)
        {
            iconBaseScale = optionalIconTransform.localScale;
            iconGraphic = optionalIconTransform.GetComponent<Graphic>();
            if (iconGraphic != null)
                iconBaseColor = iconGraphic.color;
        }
    }

    public void ResetImmediate()
    {
        CacheInitialState();

        isHovered = false;
        isSelected = false;
        isPressed = false;
        currentGlowAlpha = 0f;

        transform.localScale = baseScale;
        if (targetGraphic != null)
            targetGraphic.color = baseColor;

        if (optionalIconTransform != null)
            optionalIconTransform.localScale = iconBaseScale;
        if (iconGraphic != null)
            iconGraphic.color = iconBaseColor;

        if (glowOverlay != null)
            glowOverlay.alpha = 0f;

        if (hoverOutline != null)
        {
            Color oc = glowColor;
            oc.a = 0f;
            hoverOutline.effectColor = oc;
            hoverOutline.enabled = false;
        }
    }

    void Update()
    {
        bool active = CanInteract;
        if (!active)
        {
            if (isHovered || isSelected || isPressed)
                ResetImmediate();
            return;
        }

        bool highlighted = isHovered || isSelected;
        float targetScaleMul = isPressed ? pressScale : (highlighted ? hoverScale : 1f);
        float t = 1f - Mathf.Exp(-Mathf.Max(1f, smoothSpeed) * Time.unscaledDeltaTime);

        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * targetScaleMul, t);

        if (targetGraphic != null)
        {
            Color targetCol = isPressed ? pressColor : (highlighted ? hoverColor : baseColor);
            targetGraphic.color = Color.Lerp(targetGraphic.color, targetCol, t);
        }

        if (optionalIconTransform != null)
        {
            float iMul = isPressed ? pressScale : (highlighted ? iconHoverScale : 1f);
            optionalIconTransform.localScale = Vector3.Lerp(optionalIconTransform.localScale, iconBaseScale * iMul, t);
            if (iconGraphic != null)
            {
                Color icCol = highlighted ? iconHoverColor : iconBaseColor;
                iconGraphic.color = Color.Lerp(iconGraphic.color, icCol, t);
            }
        }

        float targetGlow = isPressed ? glowMaxAlpha * 0.5f : (highlighted ? glowMaxAlpha : 0f);
        currentGlowAlpha = Mathf.Lerp(currentGlowAlpha, targetGlow, t);

        if (glowOverlay != null)
            glowOverlay.alpha = currentGlowAlpha;

        if (hoverOutline != null)
        {
            bool showOutline = currentGlowAlpha > 0.01f || highlighted;
            hoverOutline.enabled = showOutline;
            if (showOutline)
            {
                Color oc = glowColor;
                oc.a = currentGlowAlpha;
                hoverOutline.effectColor = oc;
            }
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!CanInteract) return;
        bool wasHighlighted = isHovered || isSelected;
        isHovered = true;
        if (!wasHighlighted)
        {
            if (playHoverAudio) AudioManager.Play("ui_hover");
            OnHovered?.Invoke();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        isPressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!CanInteract) return;
        isPressed = true;
        if (playClickAudio) AudioManager.Play("ui_click");
        OnClicked?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!CanInteract) return;
        bool wasHighlighted = isHovered || isSelected;
        isSelected = true;
        if (!wasHighlighted)
        {
            if (playHoverAudio) AudioManager.Play("ui_hover");
            OnHovered?.Invoke();
        }
    }

    public void OnDeselect(BaseEventData eventData)
    {
        isSelected = false;
        isPressed = false;
    }
}

