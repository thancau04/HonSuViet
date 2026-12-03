using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Bia Lưu Điểm Tản Viên: kích hoạt khi Sơn Tinh đi ngang qua, thắp sáng ngọc bích,
/// lưu vị trí hồi sinh trên LevelManager và hồi +30 HP một lần duy nhất.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class TanVienCheckpoint : MonoBehaviour
{
    public int checkpointIndex = 1;
    public int healAmount = 30;
    public SpriteRenderer pillarRenderer;
    public SpriteRenderer gemRenderer;
    public Light2D beaconLight;
    public Color idleGemColor = new Color(0.70f, 0.62f, 0.45f, 0.85f);
    public Color activeGemColor = new Color(0.302f, 1f, 0.792f, 1f);
    public float idleLightIntensity = 0.4f;
    public float activeLightIntensity = 2.0f;

    public bool IsActivated { get; private set; }

    bool hasHealed;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(2.2f, 3.2f);
            col.offset = new Vector2(0f, 1.6f);
        }
    }

    void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
        ApplyVisualState(false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (IsActivated) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;

        Health h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead) return;

        Activate(h);
    }

    public void Activate(Health playerHealth)
    {
        if (IsActivated) return;
        IsActivated = true;
        ApplyVisualState(true);

        if (LevelManager.Instance != null)
            LevelManager.Instance.SetCheckpoint(transform.position, checkpointIndex);

        if (!hasHealed && playerHealth != null && !playerHealth.IsDead && healAmount > 0)
        {
            hasHealed = true;
            playerHealth.Heal(healAmount);
        }

        AudioManager.Play("upgrade_pick");
        FxLibrary.Play("upgrade", transform.position + Vector3.up * 1.4f, 1.25f);
        DamagePopupManager.SpawnStatus(
            transform.position + Vector3.up * 2.5f,
            "ĐÃ LƯU ĐIỂM!",
            activeGemColor,
            1.2f);
    }

    void ApplyVisualState(bool active)
    {
        if (gemRenderer != null)
            gemRenderer.color = active ? activeGemColor : idleGemColor;
        if (beaconLight != null)
        {
            beaconLight.color = active ? activeGemColor : new Color(0.95f, 0.85f, 0.55f, 1f);
            beaconLight.intensity = active ? activeLightIntensity : idleLightIntensity;
        }
    }
}

