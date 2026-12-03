using UnityEngine;

/// <summary>
/// Cổng qua màn: chỉ mở khi toàn bộ EncounterZone trong màn đã sạch quái
/// và (nếu có) Sính Lễ bắt buộc trong màn đã được thu thập.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class LevelEndGate : MonoBehaviour
{
    public LevelRoot level;
    public Animator animator;
    public RelicPickup requiredRelic;

    static readonly int HashIsOpen = Animator.StringToHash("IsOpen");
    static readonly Color HintColor = new Color(1f, 0.824f, 0.247f, 1f);

    SpriteRenderer visualSr;
    bool triggered;
    float lastHintTime = -10f;

    public bool IsGateOpen =>
        (level == null || level.AllZonesCleared) &&
        (requiredRelic == null || requiredRelic.IsCollected);

    void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void Awake()
    {
        if (level == null)
            level = GetComponentInParent<LevelRoot>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        visualSr = GetComponentInChildren<SpriteRenderer>();
    }

    void Update()
    {
        bool open = IsGateOpen;
        if (animator != null)
        {
            animator.SetBool(HashIsOpen, open);
            if (visualSr != null) visualSr.color = Color.white;
        }
        else if (visualSr != null)
        {
            visualSr.color = open
                ? new Color(0.25f, 0.95f, 0.55f, 0.85f)
                : new Color(0.95f, 0.55f, 0.15f, 0.65f);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        if (level != null && !level.AllZonesCleared) return;

        if (requiredRelic != null && !requiredRelic.IsCollected)
        {
            if (Time.unscaledTime - lastHintTime >= 1.5f)
            {
                lastHintTime = Time.unscaledTime;
                DamagePopupManager.SpawnStatus(transform.position + Vector3.up * 2.2f, "HÃY THU SÍNH LỄ!", HintColor, 1.15f);
            }
            return;
        }

        triggered = true;
        if (LevelManager.Instance != null)
            LevelManager.Instance.CompleteLevel();
    }
}
