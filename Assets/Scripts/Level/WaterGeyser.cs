using System.Collections;
using UnityEngine;

/// <summary>
/// Cơ chế #7 — Cột nước phun theo nhịp: Yên (1.6s) -> Sủi bọt báo trước (0.8s) -> Vọt lên (0.15s)
/// -> Phun cực đại gây sát thương + hất tung (1.1s) -> Hạ (0.12s). Có startOffset để lệch pha.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class WaterGeyser : MonoBehaviour
{
    public enum GeyserPhase { Idle, Telegraph, Rise, Active, Fall }

    [Header("Hiển thị & Va chạm")]
    public SpriteRenderer visualRenderer;
    public BoxCollider2D damageTrigger;
    [Tooltip("4 sprite theo thứ tự: 0 = Sủi bọt, 1 = Vọt lên, 2 & 3 = Phun cực đại")]
    public Sprite[] frames;

    [Header("Nhịp phun (giây)")]
    public float startOffset = 0f;
    public float idleTime = 1.6f;
    public float telegraphTime = 0.8f;
    public float riseTime = 0.15f;
    public float activeTime = 1.1f;
    public float fallTime = 0.12f;
    public float activeAnimFps = 10f;

    [Header("Sát thương")]
    public int damage = 12;
    public float knockbackX = 3f;
    public float knockbackY = 7f;
    public float tickCooldown = 0.6f;
    public LayerMask playerLayer;

    public GeyserPhase CurrentPhase { get; private set; }

    Vector3 visualBaseLocalPos;
    float nextTickTime;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
    }

    void Awake()
    {
        if (damageTrigger == null)
            damageTrigger = GetComponent<BoxCollider2D>();
        if (damageTrigger != null)
        {
            damageTrigger.isTrigger = true;
            damageTrigger.enabled = false;
        }
        if (visualRenderer == null)
            visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null)
        {
            visualBaseLocalPos = visualRenderer.transform.localPosition;
            visualRenderer.enabled = false;
        }
    }

    void OnEnable()
    {
        StartCoroutine(GeyserRoutine());
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (damageTrigger != null) damageTrigger.enabled = false;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.enabled = false;
        }
    }

    IEnumerator GeyserRoutine()
    {
        if (startOffset > 0f)
        {
            SetPhase(GeyserPhase.Idle, -1, false);
            yield return new WaitForSeconds(startOffset);
        }

        while (true)
        {
            // 1. Nghỉ yên
            SetPhase(GeyserPhase.Idle, -1, false);
            yield return new WaitForSeconds(idleTime);

            // 2. Sủi bọt báo trước (không gây sát thương)
            SetPhase(GeyserPhase.Telegraph, 0, false);
            float t = 0f;
            while (t < telegraphTime)
            {
                t += Time.deltaTime;
                if (visualRenderer != null)
                    visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(Mathf.Sin(t * 55f) * 0.04f, 0f, 0f);
                yield return null;
            }
            if (visualRenderer != null)
                visualRenderer.transform.localPosition = visualBaseLocalPos;

            // 3. Vọt lên
            SetPhase(GeyserPhase.Rise, 1, false);
            Camera cam = Camera.main;
            if (cam != null && Mathf.Abs(transform.position.x - cam.transform.position.x) <= 14f)
                AudioManager.Play("geyser_erupt");
            FxLibrary.Play("splash", transform.position + Vector3.up * 0.35f, 1.1f);
            yield return new WaitForSeconds(riseTime);

            // 4. Phun cực đại (bật hitbox trigger, lặp Frame 2-3)
            SetPhase(GeyserPhase.Active, 2, true);
            float activeElapsed = 0f;
            float frameStep = 1f / Mathf.Max(1f, activeAnimFps);
            int subIdx = 0;
            while (activeElapsed < activeTime)
            {
                SetSprite(2 + (subIdx % 2));
                subIdx++;
                float step = Mathf.Min(frameStep, activeTime - activeElapsed);
                activeElapsed += step;
                yield return new WaitForSeconds(step);
            }

            // 5. Hạ xuống nhanh qua Frame 1
            SetPhase(GeyserPhase.Fall, 1, false);
            yield return new WaitForSeconds(fallTime);
        }
    }

    void SetPhase(GeyserPhase phase, int frameIdx, bool triggerEnabled)
    {
        CurrentPhase = phase;
        if (damageTrigger != null)
            damageTrigger.enabled = triggerEnabled;

        if (visualRenderer != null)
        {
            bool show = frameIdx >= 0;
            visualRenderer.enabled = show;
            if (show) SetSprite(frameIdx);
        }
    }

    void SetSprite(int idx)
    {
        if (visualRenderer == null || frames == null || frames.Length == 0) return;
        int clamped = Mathf.Clamp(idx, 0, frames.Length - 1);
        if (frames[clamped] != null)
            visualRenderer.sprite = frames[clamped];
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (CurrentPhase != GeyserPhase.Active || Time.time < nextTickTime) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        float awayX = other.transform.position.x >= transform.position.x ? 1f : -1f;
        int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, new Vector2(awayX * knockbackX, knockbackY)))
            nextTickTime = Time.time + tickCooldown;
    }
}

