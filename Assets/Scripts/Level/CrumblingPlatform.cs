using System.Collections;
using UnityEngine;

/// <summary>
/// Đảo đá nứt giữa hố sông: rung cảnh báo khi Player đáp lên, sụp xuống sau crumbleDelay và tự hồi lại sau respawnDelay.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class CrumblingPlatform : MonoBehaviour, IRespawnResettable
{
    [Header("Hiển thị & Va chạm")]
    public SpriteRenderer visualRenderer;
    public BoxCollider2D solidCollider;
    public Sprite warnSprite;
    public Sprite breakingSprite;
    public Sprite shatteredSprite;

    [Header("Nhịp sụp & Hồi phục")]
    public float crumbleDelay = 0.9f;
    public float shatterDuration = 0.3f;
    public float respawnDelay = 3.0f;
    public float shakeAmplitude = 0.06f;

    Vector3 visualBaseLocalPos;
    Color visualBaseColor = Color.white;
    bool crumbling;

    void Awake()
    {
        if (solidCollider == null) solidCollider = GetComponent<BoxCollider2D>();
        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null)
        {
            visualBaseLocalPos = visualRenderer.transform.localPosition;
            visualBaseColor = visualRenderer.color;
            if (warnSprite != null) visualRenderer.sprite = warnSprite;
        }
    }

    void OnCollisionEnter2D(Collision2D collision) => TryTrigger(collision);
    void OnCollisionStay2D(Collision2D collision) => TryTrigger(collision);

    void TryTrigger(Collision2D collision)
    {
        if (crumbling) return;
        if (collision.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        if (collision.transform.position.y < transform.position.y - 0.1f) return;

        crumbling = true;
        StartCoroutine(CrumbleRoutine());
    }

    IEnumerator CrumbleRoutine()
    {
        if (visualRenderer != null && breakingSprite != null)
            visualRenderer.sprite = breakingSprite;

        float t = 0f;
        while (t < crumbleDelay)
        {
            t += Time.deltaTime;
            if (visualRenderer != null)
            {
                float ox = Mathf.Sin(t * 58f) * shakeAmplitude;
                float oy = Mathf.Cos(t * 43f) * (shakeAmplitude * 0.4f);
                visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(ox, oy, 0f);
            }
            yield return null;
        }

        if (solidCollider != null) solidCollider.enabled = false;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            if (shatteredSprite != null) visualRenderer.sprite = shatteredSprite;
        }

        t = 0f;
        while (t < shatterDuration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / shatterDuration);
            if (visualRenderer != null)
            {
                visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(0f, -0.25f * p, 0f);
                Color c = visualBaseColor;
                c.a = 1f - p;
                visualRenderer.color = c;
            }
            yield return null;
        }

        if (visualRenderer != null) visualRenderer.enabled = false;

        yield return new WaitForSeconds(respawnDelay);

        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.color = visualBaseColor;
            if (warnSprite != null) visualRenderer.sprite = warnSprite;
            visualRenderer.enabled = true;
        }
        if (solidCollider != null) solidCollider.enabled = true;
        crumbling = false;
    }

    public void ResetForRespawn()
    {
        StopAllCoroutines();
        crumbling = false;
        if (solidCollider != null)
            solidCollider.enabled = true;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.color = visualBaseColor;
            if (warnSprite != null) visualRenderer.sprite = warnSprite;
            visualRenderer.enabled = true;
        }
    }
}

