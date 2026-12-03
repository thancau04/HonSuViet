using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Nước dâng theo chu kỳ trong Phase 2 của Boss Thủy Tinh: neo đáy tại y = -0.05,
/// cảnh báo 1s -> dâng 1.95u trong 4s -> giữ 5s -> rút 3s -> nghỉ 6s; tự rút khi Boss chết.
/// Đồng bộ thắp sáng đèn trú ẩn trên bệ cao khi nước sắp dâng.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class WaterRise : MonoBehaviour, IRespawnResettable
{
    [Header("Hiển thị & Va chạm")]
    public Transform waterBodyVisual;
    public SpriteRenderer bodyRenderer;
    public Animator bodyAnimator;
    public Transform waveCrestVisual;
    public SpriteRenderer crestRenderer;
    public BoxCollider2D damageTrigger;

    [Header("Đèn trú ẩn Phase 2")]
    public Light2D[] refugeLights;
    public float idleLightIntensity = 0.9f;
    public float activeLightIntensity = 2.4f;
    public Color idleLightColor = new Color(0.95f, 0.85f, 0.55f, 1f);
    public Color alertLightColor = new Color(0.28f, 1f, 0.82f, 1f);

    [Header("Chế độ Sóng lũ Mask (không ép dẹt)")]
    public bool useSlideMaskMode = true;
    public float warnPeekHeight = 0.22f;
    [Range(0f, 1f)] public float bodyAlpha = 0.84f;

    [Header("Thông số Chu kỳ & Sát thương")]
    public float arenaWidth = 18.5f;
    public float riseHeight = 1.95f;
    public float warnTime = 1.0f;
    public float riseTime = 4.0f;
    public float holdTime = 5.0f;
    public float recedeTime = 3.0f;
    public float restTime = 6.0f;
    public int tickDamage = 6;
    public float tickInterval = 0.6f;
    public Vector2 knockUp = new Vector2(0f, 4f);
    public LayerMask playerLayer;

    public float CurrentHeight { get; private set; }
    public bool IsActive { get; private set; }

    Coroutine cycleCo;
    float nextTickTime;
    bool isWarning;
    bool lightsAlerted;
    float currentLightBlend;
    PlayerStatusTracker submergedTracker;

    void Awake()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        if (damageTrigger == null)
            damageTrigger = GetComponent<BoxCollider2D>();
        if (damageTrigger != null)
            damageTrigger.isTrigger = true;

        if (bodyAnimator == null && waterBodyVisual != null)
            bodyAnimator = waterBodyVisual.GetComponent<Animator>();

        if (useSlideMaskMode && bodyRenderer != null)
        {
            bodyRenderer.drawMode = SpriteDrawMode.Tiled;
            bodyRenderer.tileMode = SpriteTileMode.Continuous;
            bodyRenderer.size = new Vector2(arenaWidth, riseHeight);
            bodyRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            bodyRenderer.color = new Color(1f, 1f, 1f, bodyAlpha);
        }

        SetLevel(0f);
        ApplyRefugeLights(0f);
    }

    void Update()
    {
        float target = lightsAlerted ? 1f : 0f;
        if (Mathf.Abs(currentLightBlend - target) > 0.001f)
        {
            currentLightBlend = Mathf.MoveTowards(currentLightBlend, target, Time.deltaTime * 3.0f);
            ApplyRefugeLights(currentLightBlend);
        }
    }

    void ApplyRefugeLights(float blend)
    {
        if (refugeLights == null) return;
        float intensity = Mathf.Lerp(idleLightIntensity, activeLightIntensity, blend);
        Color col = Color.Lerp(idleLightColor, alertLightColor, blend);
        for (int i = 0; i < refugeLights.Length; i++)
        {
            if (refugeLights[i] == null) continue;
            refugeLights[i].intensity = intensity;
            refugeLights[i].color = col;
        }
    }

    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        if (cycleCo != null) StopCoroutine(cycleCo);
        cycleCo = StartCoroutine(CycleRoutine());
    }

    public void StopAndRecede()
    {
        IsActive = false;
        isWarning = false;
        lightsAlerted = false;
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }
        StartCoroutine(RecedeNowRoutine());
    }

    public void ResetForRespawn()
    {
        StopAllCoroutines();
        cycleCo = null;
        IsActive = false;
        isWarning = false;
        lightsAlerted = false;
        currentLightBlend = 0f;
        nextTickTime = 0f;
        if (submergedTracker != null)
            SetPlayerSubmerged(submergedTracker, false);
        SetLevel(0f);
        ApplyRefugeLights(0f);
    }

    IEnumerator CycleRoutine()
    {
        while (IsActive)
        {
            // 1. Cảnh báo mặt nước sủi bọt nhô nhẹ ở chân đấu trường
            isWarning = true;
            lightsAlerted = true;
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.Shake(0.35f, 0.09f);
            float wt = 0f;
            while (wt < warnTime && IsActive)
            {
                wt += Time.deltaTime;
                SetLevel(0f, Mathf.Sin(wt * 26f) * 0.03f);
                yield return null;
            }
            isWarning = false;

            // 2. Nước dâng
            yield return LerpLevel(0f, riseHeight, riseTime);

            // 3. Giữ mực nước đỉnh
            yield return new WaitForSeconds(holdTime);

            // 4. Nước rút
            lightsAlerted = false;
            yield return LerpLevel(riseHeight, 0f, recedeTime);

            // 5. Nghỉ trước đợt kế tiếp
            yield return new WaitForSeconds(restTime);
        }
    }

    IEnumerator RecedeNowRoutine()
    {
        float startH = CurrentHeight;
        if (startH > 0.01f)
            yield return LerpLevel(startH, 0f, 1.5f);
        SetLevel(0f);
    }

    IEnumerator LerpLevel(float from, float to, float duration)
    {
        float dur = Mathf.Max(0.05f, duration);
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            SetLevel(Mathf.Lerp(from, to, p));
            yield return null;
        }
        SetLevel(to);
    }

    public void SetLevel(float h) => SetLevel(h, 0f);

    void SetLevel(float h, float warnJitterY)
    {
        h = Mathf.Clamp(h, 0f, riseHeight);
        CurrentHeight = h;

        bool activeWater = h > 0.01f;

        if (useSlideMaskMode)
        {
            bool visibleBody = activeWater || isWarning;
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = visibleBody;
                if (visibleBody)
                {
                    bodyRenderer.size = new Vector2(arenaWidth, riseHeight);
                    bodyRenderer.color = new Color(1f, 1f, 1f, bodyAlpha);
                }
            }
            if (waterBodyVisual != null && visibleBody)
            {
                float targetY = activeWater
                    ? (h - riseHeight)
                    : (-riseHeight + warnPeekHeight + warnJitterY);
                waterBodyVisual.localPosition = new Vector3(0f, targetY, 0f);
                waterBodyVisual.localScale = Vector3.one;
            }
            if (crestRenderer != null)
                crestRenderer.enabled = false;
        }
        else
        {
            bool visibleCrest = activeWater || isWarning;
            float crestY = activeWater ? Mathf.Max(0.04f, h - 0.08f) : 0.06f;

            if (bodyRenderer != null)
                bodyRenderer.enabled = activeWater;
            if (waterBodyVisual != null && activeWater)
            {
                waterBodyVisual.localScale = new Vector3(arenaWidth, h, 1f);
                waterBodyVisual.localPosition = new Vector3(0f, h * 0.5f, 0f);
            }

            if (crestRenderer != null)
                crestRenderer.enabled = visibleCrest;
            if (waveCrestVisual != null && visibleCrest)
                waveCrestVisual.localPosition = new Vector3(0f, crestY, 0f);
        }

        if (damageTrigger != null)
        {
            damageTrigger.enabled = activeWater;
            if (activeWater)
            {
                damageTrigger.size = new Vector2(arenaWidth, h);
                damageTrigger.offset = new Vector2(0f, h * 0.5f);
            }
        }

        if (h <= 0.05f && submergedTracker != null)
            SetPlayerSubmerged(submergedTracker, false);
    }

    void OnDisable()
    {
        if (submergedTracker != null)
            SetPlayerSubmerged(submergedTracker, false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayerWaterContact(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        HandlePlayerWaterContact(other);

        if (CurrentHeight <= 0.05f || Time.time < nextTickTime) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        int dmg = DamageUtil.CalcDamage(tickDamage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, knockUp))
            nextTickTime = Time.time + tickInterval;
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;
        SetPlayerSubmerged(other.GetComponentInParent<PlayerStatusTracker>(), false);
    }

    void HandlePlayerWaterContact(Collider2D other)
    {
        if (CurrentHeight <= 0.05f) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;
        PlayerStatusTracker tracker = other.GetComponentInParent<PlayerStatusTracker>();
        if (tracker != null)
            SetPlayerSubmerged(tracker, true);
    }

    void SetPlayerSubmerged(PlayerStatusTracker tracker, bool submerged)
    {
        if (submerged)
        {
            submergedTracker = tracker;
            if (tracker != null)
                tracker.SetWaterRise(true);
        }
        else
        {
            if (tracker != null)
                tracker.SetWaterRise(false);
            if (submergedTracker == tracker)
                submergedTracker = null;
        }
    }
}
