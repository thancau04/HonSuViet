using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tường Đá Rạn Nứt Bí Mật (Prop_CrackedWall_DongSon_Sheet):
/// vỡ ngay bởi Voi Chín Ngà, Dời Núi (K) hoặc phản đạn WaterShot; hoặc vỡ sau 4 đòn đánh thường.
/// </summary>
public class CrackedWall : MonoBehaviour, IWorldInteractableHit
{
    [Header("Hiển thị & Va chạm")]
    public SpriteRenderer spriteRenderer;
    public Sprite intactSprite;
    public Sprite crackedSprite;
    public BoxCollider2D solidCollider;
    public Collider2D hitTriggerCollider;
    public Light2D glowLight;

    [Header("Độ bền")]
    [Min(1)] public int maxHits = 4;

    public int HitsTaken { get; private set; }
    public bool IsBroken { get; private set; }

    void Awake()
    {
        if (solidCollider == null) solidCollider = GetComponent<BoxCollider2D>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null && intactSprite != null)
            spriteRenderer.sprite = intactSprite;
        if (glowLight != null)
            glowLight.intensity = 0.6f;
    }

    public bool OnWorldHit(WorldHitSource source, Vector3 hitPos, PlayerEnergy energy, Health playerHealth)
    {
        if (IsBroken) return false;

        bool instantBreak =
            source == WorldHitSource.SummonVoi ||
            source == WorldHitSource.SpecialDoiNui ||
            source == WorldHitSource.DeflectedWaterShot;

        if (instantBreak)
            HitsTaken = maxHits;
        else
            HitsTaken++;

        if (HitsTaken >= maxHits)
        {
            BreakWall();
            return true;
        }

        if (HitsTaken >= 2)
        {
            if (spriteRenderer != null && crackedSprite != null)
                spriteRenderer.sprite = crackedSprite;
            if (glowLight != null)
                glowLight.intensity = 1.6f;
        }

        AudioManager.Play("enemy_hit");
        FxLibrary.Play("dust", transform.position + Vector3.up * 1.4f, 1.0f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.HitStop(0.04f);
        return true;
    }

    void BreakWall()
    {
        if (IsBroken) return;
        IsBroken = true;

        if (solidCollider != null) solidCollider.enabled = false;
        if (hitTriggerCollider != null) hitTriggerCollider.enabled = false;
        if (spriteRenderer != null) spriteRenderer.enabled = false;
        if (glowLight != null) glowLight.enabled = false;

        AudioManager.Play("shrine_break");
        FxLibrary.Play("shrine_break", transform.position + Vector3.up * 1.5f, 1.45f);
        if (FeedbackManager.Instance != null)
        {
            FeedbackManager.Instance.HitStop(0.06f);
            FeedbackManager.Instance.Shake(0.16f, 0.16f);
        }
    }
}

