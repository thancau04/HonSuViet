using System;
using UnityEngine;

/// <summary>
/// Theo dõi chuỗi đòn đánh trúng liên tiếp của Sơn Tinh (cửa sổ 3.2s, reset khi hết giờ hoặc nhận sát thương).
/// Tăng tốc độ hồi Linh Khí ở các mốc 5 / 10 / 15 HIT.
/// </summary>
public class ComboTracker : MonoBehaviour
{
    public static ComboTracker Instance { get; private set; }

    public float decayDuration = 3.2f;

    public int CurrentCombo { get; private set; }
    public float DecayNormalized => CurrentCombo > 0 && decayDuration > 0.01f
        ? Mathf.Clamp01(decayTimer / decayDuration)
        : 0f;
    public bool IsDecayFrozen => CurrentCombo > 0 && Time.time < decayFrozenUntil;

    public float EnergyBonusMultiplier =>
        CurrentCombo >= 15 ? 1.50f :
        CurrentCombo >= 10 ? 1.30f :
        CurrentCombo >= 5 ? 1.15f : 1.0f;

    public event Action<int, float> OnComboChanged;

    Health playerHealth;
    float decayTimer;
    float decayFrozenUntil = -10f;

    void Awake()
    {
        Instance = this;
        playerHealth = GetComponent<Health>();
        if (playerHealth == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerHealth = p.GetComponent<Health>();
        }
    }

    void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HandlePlayerDamaged;
            playerHealth.OnDeath += ResetCombo;
        }
    }

    void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDamaged -= HandlePlayerDamaged;
            playerHealth.OnDeath -= ResetCombo;
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (CurrentCombo <= 0) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;
        if (Time.time < decayFrozenUntil) return;

        decayTimer -= Time.unscaledDeltaTime;
        if (decayTimer <= 0f)
            ResetCombo();
    }

    public void FreezeDecay(float duration = 2.0f)
    {
        decayFrozenUntil = Mathf.Max(decayFrozenUntil, Time.time + Mathf.Max(0.01f, duration));
    }

    public void RegisterHit()
    {
        CurrentCombo++;
        decayTimer = decayDuration;
        OnComboChanged?.Invoke(CurrentCombo, EnergyBonusMultiplier);
    }

    public void ResetCombo()
    {
        decayFrozenUntil = -10f;
        if (CurrentCombo == 0 && decayTimer <= 0f) return;
        CurrentCombo = 0;
        decayTimer = 0f;
        OnComboChanged?.Invoke(0, 1.0f);
    }

    void HandlePlayerDamaged(int damage, Vector2 knockback)
    {
        ResetCombo();
    }
}

