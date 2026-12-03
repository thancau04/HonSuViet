using System.Collections;
using UnityEngine;

/// <summary>
/// Bia Đá Tản Viên tương tác: Sơn Tinh đánh vỡ để nhận hồi Máu và/hoặc Linh Khí.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BreakableShrine : MonoBehaviour
{
    [Header("Hiển thị & Va chạm")]
    public SpriteRenderer visualRenderer;
    public Collider2D hitCollider;
    public Sprite intactSprite;
    public Sprite crackedSprite;
    public Sprite brokenSprite;

    [Header("Độ bền & Phần thưởng")]
    [Min(1)] public int maxHits = 2;
    [Min(0)] public int healAmount = 0;
    [Min(0)] public int energyGain = 35;

    int currentHits;
    bool broken;
    Vector3 baseVisualPos;
    Color baseColor = Color.white;
    Coroutine flashCo;

    public bool IsBroken => broken;

    void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    void Awake()
    {
        if (hitCollider == null) hitCollider = GetComponent<Collider2D>();
        if (hitCollider != null) hitCollider.isTrigger = true;
        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null)
        {
            baseVisualPos = visualRenderer.transform.localPosition;
            baseColor = visualRenderer.color;
            if (intactSprite != null) visualRenderer.sprite = intactSprite;
        }
        currentHits = Mathf.Max(1, maxHits);
    }

    public bool TakeHit(Transform attacker, PlayerEnergy energy, Health playerHealth)
    {
        if (broken || currentHits <= 0) return false;

        currentHits--;
        if (currentHits > 0)
        {
            if (visualRenderer != null && crackedSprite != null)
                visualRenderer.sprite = crackedSprite;
            TriggerFlash(new Color(0.75f, 1f, 0.85f, 1f), 0.05f);
            if (FeedbackManager.Instance != null) FeedbackManager.Instance.HitStop(0.04f);
            AudioManager.Play("enemy_hit");
            FxLibrary.Play("hit", transform.position + Vector3.up * 0.6f);
            return true;
        }

        broken = true;
        if (hitCollider != null) hitCollider.enabled = false;
        if (visualRenderer != null && brokenSprite != null)
            visualRenderer.sprite = brokenSprite;

        if (playerHealth != null && healAmount > 0)
            playerHealth.Heal(healAmount);
        if (energy != null && energyGain > 0)
            energy.Add(energyGain);

        TriggerFlash(new Color(0.55f, 1f, 0.72f, 1f), 0.08f);
        AudioManager.Play("shrine_break");
        FxLibrary.Play("shrine_break", transform.position + Vector3.up * 0.6f, 1.2f);
        if (FeedbackManager.Instance != null)
        {
            FeedbackManager.Instance.HitStop(0.06f);
            FeedbackManager.Instance.Shake(0.12f, 0.12f);
        }
        return true;
    }

    void TriggerFlash(Color tint, float shakeAmt)
    {
        if (visualRenderer == null) return;
        if (flashCo != null) StopCoroutine(flashCo);
        flashCo = StartCoroutine(FlashRoutine(tint, shakeAmt));
    }

    IEnumerator FlashRoutine(Color tint, float shakeAmt)
    {
        visualRenderer.color = tint;
        float t = 0f;
        const float dur = 0.12f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float decay = 1f - Mathf.Clamp01(t / dur);
            visualRenderer.transform.localPosition = baseVisualPos + new Vector3(Mathf.Sin(t * 90f) * shakeAmt * decay, 0f, 0f);
            yield return null;
        }
        visualRenderer.transform.localPosition = baseVisualPos;
        visualRenderer.color = baseColor;
        flashCo = null;
    }
}

