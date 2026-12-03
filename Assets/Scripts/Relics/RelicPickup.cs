using UnityEngine;

/// <summary>
/// Bệ Sính Lễ trong màn chơi: ẩn cho đến khi điều kiện mở đạt, phát sáng bồng bềnh và trao Sính Lễ khi Sơn Tinh chạm vào.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class RelicPickup : MonoBehaviour
{
    public RelicId relicId = RelicId.VoiChinNga;
    public bool unlockWhenAllZonesCleared = true;
    public EncounterZone unlockAfterZone;

    [Header("Hiển thị")]
    public GameObject visualRoot;
    public SpriteRenderer iconRenderer;
    public SpriteRenderer glowRenderer;
    public float bobAmplitude = 0.16f;
    public float bobSpeed = 2.6f;

    public bool IsCollected { get; private set; }
    public bool IsRevealed { get; private set; }

    BoxCollider2D triggerCol;
    LevelRoot levelRoot;
    Vector3 baseVisualLocalPos;
    bool hasBaseVisualPos;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(1.6f, 2.0f);
            col.offset = new Vector2(0f, 1.0f);
        }
    }

    void Awake()
    {
        triggerCol = GetComponent<BoxCollider2D>();
        if (triggerCol != null)
            triggerCol.isTrigger = true;
        levelRoot = GetComponentInParent<LevelRoot>();
        if (visualRoot != null)
        {
            baseVisualLocalPos = visualRoot.transform.localPosition;
            hasBaseVisualPos = true;
        }
    }

    void Start()
    {
        ApplyVisualData();

        if (RelicProgressManager.Instance != null && RelicProgressManager.Instance.IsUnlocked(relicId))
        {
            IsCollected = true;
            IsRevealed = false;
            SetActiveVisualAndCollider(false);
            return;
        }

        if (CanRevealNow())
            Reveal(playFx: false);
        else
            SetActiveVisualAndCollider(false);
    }

    void Update()
    {
        if (IsCollected) return;

        if (!IsRevealed)
        {
            if (CanRevealNow())
                Reveal(playFx: true);
            return;
        }

        if (visualRoot != null && hasBaseVisualPos)
        {
            float yOff = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
            visualRoot.transform.localPosition = baseVisualLocalPos + new Vector3(0f, yOff, 0f);
        }

        if (glowRenderer != null)
        {
            Color c = glowRenderer.color;
            c.a = 0.42f + 0.18f * Mathf.Sin(Time.time * 4.2f);
            glowRenderer.color = c;
        }
    }

    bool CanRevealNow()
    {
        if (unlockAfterZone != null)
            return unlockAfterZone.IsCleared;
        if (unlockWhenAllZonesCleared)
            return levelRoot == null || levelRoot.AllZonesCleared;
        return true;
    }

    void Reveal(bool playFx)
    {
        IsRevealed = true;
        SetActiveVisualAndCollider(true);
        if (playFx)
        {
            FxLibrary.Play("upgrade", transform.position + Vector3.up * 0.8f, 1.3f);
            AudioManager.Play("upgrade_pick");
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsRevealed || IsCollected) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        Collect();
    }

    public void Collect()
    {
        if (IsCollected) return;
        IsCollected = true;
        IsRevealed = false;
        SetActiveVisualAndCollider(false);

        FxLibrary.Play("upgrade", transform.position + Vector3.up * 0.9f, 1.4f);
        AudioManager.Play("upgrade_pick");

        SummonSkillData data = null;
        int unlockedCount = 1;
        int totalCount = 3;

        if (RelicProgressManager.Instance != null)
        {
            RelicProgressManager.Instance.Unlock(relicId);
            data = RelicProgressManager.Instance.GetData(relicId);
            unlockedCount = RelicProgressManager.Instance.UnlockedCount;
            totalCount = RelicProgressManager.Instance.TotalRelics;
        }

        Transform pTf = LevelManager.Instance != null ? LevelManager.Instance.player : null;
        if (pTf == null)
        {
            GameObject pGo = GameObject.FindGameObjectWithTag("Player");
            if (pGo != null) pTf = pGo.transform;
        }
        if (pTf != null)
        {
            PlayerSummon ps = pTf.GetComponent<PlayerSummon>();
            if (ps != null) ps.ResetSlotCooldown((int)relicId);
        }

        if (RelicUnlockModal.Instance != null)
            RelicUnlockModal.Instance.Show(data, unlockedCount, totalCount);
    }

    void ApplyVisualData()
    {
        if (RelicProgressManager.Instance == null) return;
        SummonSkillData data = RelicProgressManager.Instance.GetData(relicId);
        if (data == null) return;

        if (iconRenderer != null && data.icon != null)
            iconRenderer.sprite = data.icon;
        if (glowRenderer != null)
        {
            Color tint = data.accentColor;
            tint.a = 0.5f;
            glowRenderer.color = tint;
        }
    }

    void SetActiveVisualAndCollider(bool active)
    {
        if (visualRoot != null)
            visualRoot.SetActive(active);
        if (triggerCol != null)
            triggerCol.enabled = active;
    }
}

