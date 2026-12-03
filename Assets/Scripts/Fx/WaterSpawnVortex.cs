using UnityEngine;

/// <summary>
/// Vòng xoáy bọt nước báo trước vị trí quái xuất hiện trong EncounterZone.
/// </summary>
public class WaterSpawnVortex : MonoBehaviour
{
    public float duration = 0.60f;
    public Transform ringTransform;
    public SpriteRenderer ringRenderer;
    public ParticleSystem swirlParticles;

    float elapsed;

    void Awake()
    {
        if (ringRenderer == null)
            ringRenderer = GetComponentInChildren<SpriteRenderer>();
        if (ringTransform == null && ringRenderer != null)
            ringTransform = ringRenderer.transform;
        if (swirlParticles == null)
            swirlParticles = GetComponentInChildren<ParticleSystem>();
    }

    public void Play(float customDuration)
    {
        if (customDuration > 0.05f)
            duration = customDuration;
        elapsed = 0f;
        if (swirlParticles != null)
            swirlParticles.Play();
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));

        if (ringTransform != null)
        {
            ringTransform.Rotate(0f, 0f, -420f * Time.deltaTime);
            float sx = Mathf.Lerp(0.25f, 1.45f, Mathf.Sin(t * Mathf.PI * 0.5f));
            float sy = sx * 0.42f;
            ringTransform.localScale = new Vector3(sx, sy, 1f);
        }

        if (ringRenderer != null)
        {
            Color c = ringRenderer.color;
            c.a = t < 0.8f ? Mathf.Lerp(0.35f, 0.90f, t / 0.8f) : Mathf.Lerp(0.90f, 0f, (t - 0.8f) / 0.2f);
            ringRenderer.color = c;
        }

        if (elapsed >= duration)
            Destroy(gameObject);
    }
}

