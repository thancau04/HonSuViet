using System;
using System.Collections.Generic;
using UnityEngine;

public enum StatusCategory
{
    Buff,
    Debuff,
    Environment
}

[Serializable]
public class ActiveStatus
{
    public string id;
    public string displayName;
    public string floatingText;
    public StatusCategory category;
    public float remainingTime;
    public float maxDuration;
    public Color accentColor;
    public float speedMultiplier;
    public bool showFloating;

    public bool IsTimed => maxDuration > 0f && remainingTime >= 0f;
    public float RemainingNormalized => IsTimed ? Mathf.Clamp01(remainingTime / maxDuration) : 1f;
}

/// <summary>
/// Quản lý danh sách trạng thái hoạt động trên Sơn Tinh (môi trường, buff, bất lợi),
/// tổng hợp hệ số tốc độ di chuyển và phát sự kiện cho HUD + chữ nổi trên đầu.
/// </summary>
public class PlayerStatusTracker : MonoBehaviour
{
    public const string IdRiverCurrent = "river_current";
    public const string IdStormWind = "storm_wind";
    public const string IdUpdraft = "updraft";
    public const string IdWaterRise = "water_rise";
    public const string IdStoneShield = "stone_shield";
    public const string IdHorseBuff = "horse_buff";
    public const string IdResonance = "resonance";
    public const string IdEnergyFull = "energy_full";
    public const string IdSlow = "slow";
    public const string IdStormShock = "storm_shock";
    public const string IdStoneDaze = "stone_daze";

    public static readonly Color ColorRiverCurrent = new Color(0.310f, 0.765f, 0.969f, 1f); // #4FC3F7
    public static readonly Color ColorStormWind = new Color(0.624f, 0.659f, 0.855f, 1f);    // #9FA8DA
    public static readonly Color ColorUpdraft = new Color(0.302f, 0.816f, 0.722f, 1f);      // #4DD0B8
    public static readonly Color ColorWaterRise = new Color(1.000f, 0.439f, 0.263f, 1f);    // #FF7043
    public static readonly Color ColorStoneShield = new Color(1.000f, 0.824f, 0.247f, 1f);  // #FFD23F
    public static readonly Color ColorHorseBuff = new Color(1.000f, 0.596f, 0.000f, 1f);    // #FF9800
    public static readonly Color ColorResonance = new Color(1.000f, 0.878f, 0.510f, 1f);    // #FFE082
    public static readonly Color ColorEnergyFull = new Color(0.149f, 0.816f, 0.486f, 1f);   // #26D07C
    public static readonly Color ColorSlow = new Color(0.392f, 0.710f, 0.965f, 1f);         // #64B5F6
    public static readonly Color ColorStormShock = new Color(0.808f, 0.576f, 0.847f, 1f);   // #CE93D8
    public static readonly Color ColorStoneDaze = new Color(0.737f, 0.667f, 0.643f, 1f);    // #BCAAA4

    [Tooltip("Thời gian hồi giữa 2 lần hiện chữ nổi của cùng một trạng thái (tránh spam ở mép vùng).")]
    public float floatPopupCooldown = 1.2f;

    public IReadOnlyList<ActiveStatus> ActiveStatuses => activeStatuses;
    public float CombinedMoveSpeedMultiplier { get; private set; } = 1f;

    public event Action<ActiveStatus> OnStatusStarted;
    public event Action OnStatusesChanged;

    readonly List<ActiveStatus> activeStatuses = new List<ActiveStatus>(8);
    readonly Dictionary<string, float> lastPopupTime = new Dictionary<string, float>(12);

    Health health;
    PlayerEnergy playerEnergy;
    PlayerController playerController;
    PlayerModifiers playerModifiers;
    LevelManager subscribedLevelManager;
    bool subscribedPlayer;

    void Awake()
    {
        health = GetComponent<Health>();
        playerEnergy = GetComponent<PlayerEnergy>();
        playerController = GetComponent<PlayerController>();
        playerModifiers = GetComponent<PlayerModifiers>();
    }

    void OnEnable()
    {
        SubscribeEvents();
    }

    void Start()
    {
        SubscribeEvents();
        SyncEnergyFull();
    }

    void OnDisable()
    {
        UnsubscribeEvents();
    }

    void OnDestroy()
    {
        UnsubscribeEvents();
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;
        if (activeStatuses.Count == 0) return;

        float dt = Time.deltaTime;
        bool changed = false;
        for (int i = activeStatuses.Count - 1; i >= 0; i--)
        {
            ActiveStatus st = activeStatuses[i];
            if (!st.IsTimed) continue;

            st.remainingTime -= dt;
            if (st.remainingTime <= 0f)
            {
                activeStatuses.RemoveAt(i);
                changed = true;
            }
        }

        if (changed)
        {
            RecalculateSpeedMultiplier();
            OnStatusesChanged?.Invoke();
        }
    }

    public void SetContinuousStatus(
        string id,
        string name,
        StatusCategory cat,
        Color color,
        bool active,
        float speedMult = 1f,
        string floatingText = null,
        bool showFloating = true)
    {
        if (string.IsNullOrEmpty(id)) return;

        int idx = IndexOf(id);
        if (!active)
        {
            if (idx >= 0)
            {
                activeStatuses.RemoveAt(idx);
                RecalculateSpeedMultiplier();
                OnStatusesChanged?.Invoke();
            }
            return;
        }

        float clampedMult = Mathf.Max(0.1f, speedMult);
        if (idx >= 0)
        {
            ActiveStatus existing = activeStatuses[idx];
            bool dirty = existing.displayName != name ||
                         existing.category != cat ||
                         existing.accentColor != color ||
                         !Mathf.Approximately(existing.speedMultiplier, clampedMult) ||
                         existing.remainingTime >= 0f ||
                         existing.maxDuration > 0f;

            existing.displayName = name;
            existing.floatingText = string.IsNullOrEmpty(floatingText) ? existing.floatingText : floatingText;
            existing.category = cat;
            existing.accentColor = color;
            existing.remainingTime = -1f;
            existing.maxDuration = 0f;
            existing.speedMultiplier = clampedMult;
            existing.showFloating = showFloating;

            if (dirty)
            {
                RecalculateSpeedMultiplier();
                OnStatusesChanged?.Invoke();
            }
            return;
        }

        var created = new ActiveStatus
        {
            id = id,
            displayName = name,
            floatingText = string.IsNullOrEmpty(floatingText) ? FormatDefaultFloating(cat, name) : floatingText,
            category = cat,
            remainingTime = -1f,
            maxDuration = 0f,
            accentColor = color,
            speedMultiplier = clampedMult,
            showFloating = showFloating
        };

        activeStatuses.Add(created);
        RecalculateSpeedMultiplier();
        OnStatusesChanged?.Invoke();
        TryEmitStatusStarted(created);
    }

    public void ApplyTimedStatus(
        string id,
        string name,
        StatusCategory cat,
        Color color,
        float duration,
        float speedMult = 1f,
        string floatingText = null,
        bool showFloating = true)
    {
        if (string.IsNullOrEmpty(id) || duration <= 0f) return;

        float clampedMult = Mathf.Max(0.1f, speedMult);
        int idx = IndexOf(id);
        if (idx >= 0)
        {
            ActiveStatus existing = activeStatuses[idx];
            existing.displayName = name;
            if (!string.IsNullOrEmpty(floatingText))
                existing.floatingText = floatingText;
            existing.category = cat;
            existing.accentColor = color;
            existing.remainingTime = Mathf.Max(existing.remainingTime, duration);
            existing.maxDuration = Mathf.Max(existing.maxDuration, duration);
            existing.speedMultiplier = clampedMult;
            existing.showFloating = showFloating;
            RecalculateSpeedMultiplier();
            OnStatusesChanged?.Invoke();
            return;
        }

        var created = new ActiveStatus
        {
            id = id,
            displayName = name,
            floatingText = string.IsNullOrEmpty(floatingText) ? FormatDefaultFloating(cat, name) : floatingText,
            category = cat,
            remainingTime = duration,
            maxDuration = duration,
            accentColor = color,
            speedMultiplier = clampedMult,
            showFloating = showFloating
        };

        activeStatuses.Add(created);
        RecalculateSpeedMultiplier();
        OnStatusesChanged?.Invoke();
        TryEmitStatusStarted(created);
    }

    public bool ClearStatus(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        int idx = IndexOf(id);
        if (idx < 0) return false;

        activeStatuses.RemoveAt(idx);
        RecalculateSpeedMultiplier();
        OnStatusesChanged?.Invoke();
        return true;
    }

    public void ClearAll(bool resetCooldowns = false)
    {
        if (resetCooldowns)
            lastPopupTime.Clear();

        if (activeStatuses.Count == 0)
        {
            CombinedMoveSpeedMultiplier = 1f;
            return;
        }

        activeStatuses.Clear();
        CombinedMoveSpeedMultiplier = 1f;
        OnStatusesChanged?.Invoke();
    }

    public bool HasStatus(string id) => IndexOf(id) >= 0;

    public ActiveStatus GetStatus(string id)
    {
        int idx = IndexOf(id);
        return idx >= 0 ? activeStatuses[idx] : null;
    }

    // --- API tiện ích cho từng cơ chế trong gameplay ---

    public void SetRiverCurrent(bool active)
        => SetContinuousStatus(IdRiverCurrent, "NGƯỢC DÒNG", StatusCategory.Environment, ColorRiverCurrent, active, 1f, "- Ngược Dòng", true);

    public void SetStormWind(bool active)
        => SetContinuousStatus(IdStormWind, "GIÓ BÃO", StatusCategory.Environment, ColorStormWind, active, 1f, "- Gió Bão", true);

    public void ApplyUpdraft(float duration = 0.75f)
        => ApplyTimedStatus(IdUpdraft, "GIÓ NÂNG", StatusCategory.Environment, ColorUpdraft, duration, 1f, "+ Gió Nâng", true);

    public void SetWaterRise(bool active)
        => SetContinuousStatus(IdWaterRise, "NGẬP NƯỚC", StatusCategory.Environment, ColorWaterRise, active, 1f, "- Ngập Nước", true);

    public void ApplyStoneShield(float duration = 2.0f)
        => ApplyTimedStatus(IdStoneShield, "KHIÊN ĐÁ", StatusCategory.Buff, ColorStoneShield, duration, 1f, "+ Khiên Đá", true);

    public void ApplyHorseBuff(float duration = 4.0f)
        // PlayerModifiers.EffectiveMoveSpeedMultiplier đã cộng +0.28f tốc chạy, giữ speedMult = 1f để không cộng dồn 2 lần.
        => ApplyTimedStatus(IdHorseBuff, "PHI PHONG", StatusCategory.Buff, ColorHorseBuff, duration, 1f, "+ Phi Phong", true);

    public void ApplyResonance(float duration = 1.5f)
        => ApplyTimedStatus(IdResonance, "HỢP KÍCH", StatusCategory.Buff, ColorResonance, duration, 1f, "+ Hợp Kích", true);

    public void ApplySlow(float duration = 1.2f, float speedMult = 0.80f)
        => ApplyTimedStatus(IdSlow, "LÀM CHẬM", StatusCategory.Debuff, ColorSlow, duration, speedMult, "- Làm Chậm", true);

    public void ApplyStormShock(float duration = 1.3f, float speedMult = 0.75f)
        => ApplyTimedStatus(IdStormShock, "TÊ SÉT", StatusCategory.Debuff, ColorStormShock, duration, speedMult, "- Tê Sét", true);

    public void ApplyStoneDaze(float duration = 0.90f, float speedMult = 0.72f)
        => ApplyTimedStatus(IdStoneDaze, "CHOÁNG ĐÁ", StatusCategory.Debuff, ColorStoneDaze, duration, speedMult, "- Choáng Đá", true);

    void SubscribeEvents()
    {
        if (!subscribedPlayer)
        {
            if (health != null)
            {
                health.OnStoneShieldApplied += HandleStoneShieldApplied;
                health.OnStoneShieldBlocked += HandleStoneShieldBlocked;
                health.OnDeath += HandlePlayerDeath;
            }
            if (playerEnergy != null)
                playerEnergy.OnEnergyChanged += HandleEnergyChanged;
            if (playerController != null)
                playerController.OnDash += HandlePlayerDash;
            if (playerModifiers != null)
            {
                playerModifiers.OnHorseBuffApplied += HandleHorseBuffApplied;
                playerModifiers.OnTemporaryBuffsCleared += HandleTemporaryBuffsCleared;
            }
            subscribedPlayer = true;
        }

        if (subscribedLevelManager == null && LevelManager.Instance != null)
        {
            subscribedLevelManager = LevelManager.Instance;
            subscribedLevelManager.LevelLoaded += HandleLevelLoaded;
        }
    }

    void UnsubscribeEvents()
    {
        if (subscribedPlayer)
        {
            if (health != null)
            {
                health.OnStoneShieldApplied -= HandleStoneShieldApplied;
                health.OnStoneShieldBlocked -= HandleStoneShieldBlocked;
                health.OnDeath -= HandlePlayerDeath;
            }
            if (playerEnergy != null)
                playerEnergy.OnEnergyChanged -= HandleEnergyChanged;
            if (playerController != null)
                playerController.OnDash -= HandlePlayerDash;
            if (playerModifiers != null)
            {
                playerModifiers.OnHorseBuffApplied -= HandleHorseBuffApplied;
                playerModifiers.OnTemporaryBuffsCleared -= HandleTemporaryBuffsCleared;
            }
            subscribedPlayer = false;
        }

        if (subscribedLevelManager != null)
        {
            subscribedLevelManager.LevelLoaded -= HandleLevelLoaded;
            subscribedLevelManager = null;
        }
    }

    void HandleStoneShieldApplied(float duration) => ApplyStoneShield(duration);
    void HandleStoneShieldBlocked() => ClearStatus(IdStoneShield);
    void HandlePlayerDeath() => ClearAll(true);
    void HandleEnergyChanged(int current, int max) => SyncEnergyFull();
    void HandlePlayerDash()
    {
        ClearStatus(IdSlow);
        ClearStatus(IdStoneDaze);
    }
    void HandleHorseBuffApplied(float duration) => ApplyHorseBuff(duration);
    void HandleTemporaryBuffsCleared() => ClearStatus(IdHorseBuff);

    void HandleLevelLoaded(int levelIndex, int totalLevels)
    {
        if (playerController != null)
            playerController.ExternalSpeedX = 0f;
        ClearAll(true);
        SyncEnergyFull();
    }

    public void SyncEnergyFull()
    {
        bool full = playerEnergy != null && playerEnergy.IsFull && (health == null || !health.IsDead);
        SetContinuousStatus(
            IdEnergyFull,
            "LINH KHÍ ĐẦY [K]",
            StatusCategory.Buff,
            ColorEnergyFull,
            full,
            1f,
            "",
            showFloating: false);
    }

    void TryEmitStatusStarted(ActiveStatus status)
    {
        if (status == null || !status.showFloating) return;

        float now = Time.time;
        if (lastPopupTime.TryGetValue(status.id, out float lastT) && (now - lastT) < floatPopupCooldown)
            return;

        lastPopupTime[status.id] = now;
        OnStatusStarted?.Invoke(status);
    }

    void RecalculateSpeedMultiplier()
    {
        float mul = 1f;
        for (int i = 0; i < activeStatuses.Count; i++)
            mul *= activeStatuses[i].speedMultiplier;
        CombinedMoveSpeedMultiplier = Mathf.Clamp(mul, 0.65f, 1.50f);
    }

    int IndexOf(string id)
    {
        for (int i = 0; i < activeStatuses.Count; i++)
        {
            if (activeStatuses[i].id == id)
                return i;
        }
        return -1;
    }

    static string FormatDefaultFloating(StatusCategory cat, string name)
    {
        string prefix = cat == StatusCategory.Buff ? "+" : "-";
        return $"{prefix} {name}";
    }
}

