using System.Collections;
using UnityEngine;

/// <summary>
/// Bệ Sập Bẫy Nhanh: trông gần giống bệ rạn nhưng chỉ cho đứng tối đa 0.40s.
/// Chạm chân sẽ rung gắt 85Hz rồi lật sập, bắt buộc gắn PlatformEffector2D 1 chiều để không cản Linh Thú.
/// </summary>
[RequireComponent(typeof(BoxCollider2D), typeof(PlatformEffector2D))]
public class SnapTrapPlatform : MonoBehaviour, IRespawnResettable
{
    [Header("Hiển thị & Va chạm")]
    public SpriteRenderer visualRenderer;
    public BoxCollider2D solidCollider;
    public Color baseTint = new Color(1.0f, 0.74f, 0.56f, 1f);

    [Header("Nhịp sập & Hồi phục")]
    public float snapDelay = 0.40f;
    public float collapseFallDuration = 0.20f;
    public float hiddenDuration = 1.20f;
    public float respawnDelay = 2.50f;
    public float shakeAmplitude = 0.08f;

    public bool IsCollapsed { get; private set; }

    Vector3 visualBaseLocalPos;
    bool triggered;
    Coroutine snapCo;

    void Reset()
    {
        int gLayer = LayerMask.NameToLayer("Ground");
        if (gLayer >= 0) gameObject.layer = gLayer;
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.usedByEffector = true;
        PlatformEffector2D eff = GetComponent<PlatformEffector2D>();
        if (eff != null)
        {
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }
    }

    void Awake()
    {
        int gLayer = LayerMask.NameToLayer("Ground");
        if (gLayer >= 0) gameObject.layer = gLayer;
        if (solidCollider == null) solidCollider = GetComponent<BoxCollider2D>();
        if (solidCollider != null) solidCollider.usedByEffector = true;

        PlatformEffector2D eff = GetComponent<PlatformEffector2D>();
        if (eff != null)
        {
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }

        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null)
        {
            visualBaseLocalPos = visualRenderer.transform.localPosition;
            visualRenderer.color = baseTint;
        }
    }

    void OnCollisionEnter2D(Collision2D collision) => TryTrigger(collision);
    void OnCollisionStay2D(Collision2D collision) => TryTrigger(collision);

    void TryTrigger(Collision2D collision)
    {
        if (triggered) return;
        if (collision.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        if (collision.transform.position.y < transform.position.y - 0.15f) return;

        triggered = true;
        snapCo = StartCoroutine(SnapRoutine());
    }

    IEnumerator SnapRoutine()
    {
        FxLibrary.Play("dust", transform.position, 0.7f);
        float t = 0f;
        float dur = Mathf.Max(0.08f, snapDelay);
        while (t < dur)
        {
            t += Time.deltaTime;
            if (visualRenderer != null)
            {
                float ox = Mathf.Sin(t * 85f) * shakeAmplitude;
                float oy = Mathf.Cos(t * 65f) * (shakeAmplitude * 0.45f);
                visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(ox, oy, 0f);
            }
            yield return null;
        }

        IsCollapsed = true;
        if (solidCollider != null) solidCollider.enabled = false;
        AudioManager.Play("hit");

        t = 0f;
        float fallDur = Mathf.Max(0.05f, collapseFallDuration);
        while (t < fallDur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / fallDur);
            if (visualRenderer != null)
            {
                visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(0f, -0.45f * p, 0f);
                visualRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, -18f * p);
                Color c = baseTint;
                c.a = 1f - p;
                visualRenderer.color = c;
            }
            yield return null;
        }

        if (visualRenderer != null) visualRenderer.enabled = false;

        yield return new WaitForSeconds(Mathf.Max(0.1f, hiddenDuration + respawnDelay));
        RestoreImmediate();
        snapCo = null;
    }

    void RestoreImmediate()
    {
        triggered = false;
        IsCollapsed = false;
        if (solidCollider != null) solidCollider.enabled = true;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.transform.localRotation = Quaternion.identity;
            visualRenderer.color = baseTint;
            visualRenderer.enabled = true;
        }
    }

    public void ResetForRespawn()
    {
        if (snapCo != null)
        {
            StopCoroutine(snapCo);
            snapCo = null;
        }
        RestoreImmediate();
    }
}

