using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Cổng Đá Phong Ấn: chặn lối cho tới khi toàn bộ RuneSwitch liên kết đều kích hoạt.
/// Hiển thị Ngọc Ấn trên thân cổng và thông báo nhắc khi chạm vào lúc còn khóa.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SealGate : MonoBehaviour
{
    public RuneSwitch[] requiredSwitches;
    public SpriteRenderer[] gemRenderers;
    public GameObject visualRoot;
    public BoxCollider2D solidCollider;
    public Light2D gateLight;

    public bool IsOpen { get; private set; }

    static readonly Color GemLockedColor = new Color(1f, 0.30f, 0.22f, 0.95f);
    static readonly Color GemActiveColor = new Color(0.26f, 1f, 0.76f, 1f);

    float nextHintTime = -10f;

    void Awake()
    {
        if (solidCollider == null)
            solidCollider = GetComponent<BoxCollider2D>();
        if (solidCollider != null)
            solidCollider.isTrigger = false;
        if (requiredSwitches != null)
        {
            for (int i = 0; i < requiredSwitches.Length; i++)
            {
                if (requiredSwitches[i] != null)
                    requiredSwitches[i].Activated += OnSwitchActivated;
            }
        }
        RefreshGems();
    }

    void Start()
    {
        CheckOpen();
    }

    void OnDestroy()
    {
        if (requiredSwitches != null)
        {
            for (int i = 0; i < requiredSwitches.Length; i++)
            {
                if (requiredSwitches[i] != null)
                    requiredSwitches[i].Activated -= OnSwitchActivated;
            }
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (IsOpen || requiredSwitches == null || requiredSwitches.Length == 0) return;
        if (collision.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        if (Time.time < nextHintTime) return;

        nextHintTime = Time.time + 2.0f;
        DamagePopupManager.SpawnStatus(
            transform.position + Vector3.up * 2.6f,
            $"KÍCH HOẠT ĐỦ {requiredSwitches.Length} TRỤ ẤN ĐỂ MỞ CỔNG",
            new Color(1f, 0.78f, 0.30f, 1f),
            1.05f);
    }

    void OnSwitchActivated(RuneSwitch sw)
    {
        RefreshGems();
        if (IsOpen || requiredSwitches == null || requiredSwitches.Length == 0) return;

        int activeCount = 0;
        for (int i = 0; i < requiredSwitches.Length; i++)
        {
            if (requiredSwitches[i] != null && requiredSwitches[i].IsActivated)
                activeCount++;
        }

        if (activeCount < requiredSwitches.Length)
        {
            DamagePopupManager.SpawnStatus(
                transform.position + Vector3.up * 2.5f,
                $"ẤN MỞ {activeCount}/{requiredSwitches.Length}",
                new Color(0.302f, 1f, 0.792f, 1f),
                1.1f);
        }

        CheckOpen();
    }

    void RefreshGems()
    {
        if (gemRenderers == null || requiredSwitches == null) return;
        int n = Mathf.Min(gemRenderers.Length, requiredSwitches.Length);
        for (int i = 0; i < n; i++)
        {
            if (gemRenderers[i] == null) continue;
            bool on = requiredSwitches[i] != null && requiredSwitches[i].IsActivated;
            gemRenderers[i].color = on ? GemActiveColor : GemLockedColor;
        }
    }

    public void CheckOpen()
    {
        if (IsOpen || requiredSwitches == null || requiredSwitches.Length == 0) return;
        for (int i = 0; i < requiredSwitches.Length; i++)
        {
            if (requiredSwitches[i] == null || !requiredSwitches[i].IsActivated)
                return;
        }
        OpenGate();
    }

    public void OpenGate()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (solidCollider != null) solidCollider.enabled = false;
        if (visualRoot != null) visualRoot.SetActive(false);
        if (gateLight != null) gateLight.enabled = false;

        if (gemRenderers != null)
        {
            for (int i = 0; i < gemRenderers.Length; i++)
            {
                if (gemRenderers[i] != null)
                    gemRenderers[i].enabled = false;
            }
        }
        if (requiredSwitches != null)
        {
            for (int i = 0; i < requiredSwitches.Length; i++)
            {
                if (requiredSwitches[i] != null)
                    requiredSwitches[i].HideConduit();
            }
        }

        AudioManager.Play("barrier");
        FxLibrary.Play("upgrade", transform.position + Vector3.up * 1.5f, 1.4f);
        DamagePopupManager.SpawnStatus(transform.position + Vector3.up * 2.4f, "PHONG ẤN MỞ!", new Color(0.302f, 1f, 0.792f, 1f), 1.2f);
    }
}
