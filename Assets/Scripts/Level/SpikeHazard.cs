using System.Collections;
using UnityEngine;

/// <summary>
/// Bẫy Gai Đá Đông Sơn (cố định hoặc thụt thò theo nhịp):
/// Nghỉ (Frame 0) -> Rung cảnh báo 0.55s (Frame 1) -> Phóng gai 1.1s (Frame 2, 12 dmg) -> Rút.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SpikeHazard : MonoBehaviour, IRespawnResettable
{
    public enum SpikePhase { Idle, Telegraph, Active, Retract }

    [Header("Chế độ & Hiển thị")]
    public bool isRetractable = true;
    public SpriteRenderer visualRenderer;
    public BoxCollider2D damageTrigger;
    public Sprite frameIdle;
    public Sprite frameTelegraph;
    public Sprite frameActive;

    [Header("Nhịp thụt thò (giây)")]
    public float startOffset = 0f;
    public float idleTime = 1.6f;
    public float telegraphTime = 0.55f;
    public float activeTime = 1.1f;
    public float retractTime = 0.2f;

    [Header("Sát thương")]
    public int damage = 12;
    public float knockbackX = 2.5f;
    public float knockbackY = 6.0f;
    public float tickCooldown = 0.65f;
    public LayerMask playerLayer;

    public SpikePhase CurrentPhase { get; private set; }

    Vector3 visualBaseLocalPos;
    float nextTickTime = -10f;
    Coroutine cycleCo;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(1.42f, 1.18f);
            col.offset = new Vector2(0f, 0.59f);
        }
    }

    void Awake()
    {
        if (damageTrigger == null) damageTrigger = GetComponent<BoxCollider2D>();
        if (damageTrigger != null) damageTrigger.isTrigger = true;
        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null) visualBaseLocalPos = visualRenderer.transform.localPosition;
        if (playerLayer == 0) playerLayer = LayerMask.GetMask("Player");
    }

    void OnEnable()
    {
        StartTrap();
    }

    void OnDisable()
    {
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }
    }

    void StartTrap()
    {
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }

        if (!isRetractable)
        {
            ApplyPhase(SpikePhase.Active, frameActive, true);
            return;
        }

        cycleCo = StartCoroutine(CycleRoutine());
    }

    IEnumerator CycleRoutine()
    {
        if (startOffset > 0f)
        {
            ApplyPhase(SpikePhase.Idle, frameIdle, false);
            yield return new WaitForSeconds(startOffset);
        }

        while (true)
        {
            ApplyPhase(SpikePhase.Idle, frameIdle, false);
            yield return new WaitForSeconds(Mathf.Max(0.1f, idleTime));

            ApplyPhase(SpikePhase.Telegraph, frameTelegraph, false);
            FxLibrary.Play("dust", transform.position + Vector3.up * 0.25f, 0.65f);
            float t = 0f;
            float dur = Mathf.Max(0.1f, telegraphTime);
            while (t < dur)
            {
                t += Time.deltaTime;
                if (visualRenderer != null)
                    visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(Mathf.Sin(t * 68f) * 0.045f, 0f, 0f);
                yield return null;
            }
            if (visualRenderer != null)
                visualRenderer.transform.localPosition = visualBaseLocalPos;

            ApplyPhase(SpikePhase.Active, frameActive, true);
            AudioManager.Play("hit");
            FxLibrary.Play("dust", transform.position + Vector3.up * 0.45f, 0.9f);
            yield return new WaitForSeconds(Mathf.Max(0.1f, activeTime));

            ApplyPhase(SpikePhase.Retract, frameTelegraph, false);
            yield return new WaitForSeconds(Mathf.Max(0.05f, retractTime));
        }
    }

    void ApplyPhase(SpikePhase phase, Sprite sprite, bool triggerOn)
    {
        CurrentPhase = phase;
        if (damageTrigger != null)
            damageTrigger.enabled = triggerOn;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            if (sprite != null)
                visualRenderer.sprite = sprite;
        }
    }

    void OnTriggerEnter2D(Collider2D other) => TryDamage(other);
    void OnTriggerStay2D(Collider2D other) => TryDamage(other);

    void TryDamage(Collider2D other)
    {
        if (CurrentPhase != SpikePhase.Active) return;
        if (Time.time < nextTickTime) return;
        if (((1 << other.gameObject.layer) & playerLayer) == 0) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        float awayX = other.transform.position.x >= transform.position.x ? 1f : -1f;
        int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
        if (h.TakeDamage(dmg, new Vector2(awayX * knockbackX, knockbackY), DamageKind.Hazard))
            nextTickTime = Time.time + tickCooldown;
    }

    public void ResetForRespawn()
    {
        nextTickTime = -10f;
        if (gameObject.activeInHierarchy)
            StartTrap();
    }
}

