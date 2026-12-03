using System.Collections;
using UnityEngine;

/// <summary>
/// Triều dâng cục bộ trong sương (Màn 2): chu kỳ 7.5s gồm nghỉ (3.2s) -> sủi bọt + vạch cảnh báo (1.3s)
/// -> dâng cao +1.6u (0.4s) -> giữ (2.2s, gây 15 dmg) -> rút (0.4s). Luôn có bệ trú +2.4u bên trên.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class TidalSurge : MonoBehaviour
{
    public enum SurgePhase { Rest, Warn, Rise, Hold, Recede }

    [Header("Hiển thị & Kích thước")]
    public SpriteRenderer waterRenderer;
    public SpriteRenderer warnLineRenderer;
    public BoxCollider2D damageTrigger;
    public float width = 8.0f;
    public float riseHeight = 1.6f;

    [Header("Chu kỳ (tổng 7.5s)")]
    public float restTime = 3.2f;
    public float warnTime = 1.3f;
    public float riseTime = 0.4f;
    public float holdTime = 2.2f;
    public float recedeTime = 0.4f;

    [Header("Sát thương")]
    public int damage = 15;
    public float tickCooldown = 0.7f;
    public LayerMask playerLayer;

    public SurgePhase CurrentPhase { get; private set; }
    public float CurrentHeight { get; private set; }

    float nextTickTime = -10f;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
    }

    void Awake()
    {
        if (damageTrigger == null) damageTrigger = GetComponent<BoxCollider2D>();
        if (damageTrigger != null)
        {
            damageTrigger.isTrigger = true;
            damageTrigger.enabled = false;
        }
        SetWaterHeight(0f, false);
    }

    void OnEnable()
    {
        StartCoroutine(SurgeRoutine());
    }

    void OnDisable()
    {
        StopAllCoroutines();
        SetWaterHeight(0f, false);
    }

    IEnumerator SurgeRoutine()
    {
        while (true)
        {
            CurrentPhase = SurgePhase.Rest;
            SetWaterHeight(0f, false);
            yield return new WaitForSeconds(restTime);

            CurrentPhase = SurgePhase.Warn;
            float wt = 0f;
            while (wt < warnTime)
            {
                wt += Time.deltaTime;
                float pulse = 0.35f + 0.5f * Mathf.Abs(Mathf.Sin(wt * 10f));
                SetWaterHeight(0.18f, true, pulse);
                yield return null;
            }

            CurrentPhase = SurgePhase.Rise;
            yield return LerpHeight(0.18f, riseHeight, riseTime);

            CurrentPhase = SurgePhase.Hold;
            SetWaterHeight(riseHeight, false);
            yield return new WaitForSeconds(holdTime);

            CurrentPhase = SurgePhase.Recede;
            yield return LerpHeight(riseHeight, 0f, recedeTime);
        }
    }

    IEnumerator LerpHeight(float from, float to, float dur)
    {
        float t = 0f;
        float d = Mathf.Max(0.05f, dur);
        while (t < d)
        {
            t += Time.deltaTime;
            SetWaterHeight(Mathf.Lerp(from, to, Mathf.Clamp01(t / d)), false);
            yield return null;
        }
        SetWaterHeight(to, false);
    }

    void SetWaterHeight(float h, bool showWarn, float warnAlpha = 0.6f)
    {
        CurrentHeight = h;
        bool dangerous = CurrentPhase == SurgePhase.Rise || CurrentPhase == SurgePhase.Hold;

        if (waterRenderer != null)
        {
            bool visible = h > 0.02f;
            waterRenderer.enabled = visible;
            if (visible)
            {
                waterRenderer.drawMode = SpriteDrawMode.Tiled;
                waterRenderer.tileMode = SpriteTileMode.Continuous;
                waterRenderer.size = new Vector2(width, h);
                waterRenderer.transform.localScale = Vector3.one;
                waterRenderer.transform.localPosition = new Vector3(0f, 0f, 0f);
            }
        }

        if (warnLineRenderer != null)
        {
            warnLineRenderer.enabled = showWarn;
            if (showWarn)
            {
                Color c = new Color(1f, 0.38f, 0.28f, warnAlpha);
                warnLineRenderer.color = c;
                warnLineRenderer.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                warnLineRenderer.transform.localScale = new Vector3(width, 0.16f, 1f);
            }
        }

        if (damageTrigger != null)
        {
            damageTrigger.enabled = dangerous && h > 0.25f;
            if (damageTrigger.enabled)
            {
                damageTrigger.size = new Vector2(width, h);
                damageTrigger.offset = new Vector2(0f, h * 0.5f);
            }
        }
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time < nextTickTime) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, new Vector2(0f, 5.5f), DamageKind.Hazard))
            nextTickTime = Time.time + tickCooldown;
    }
}

