using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Điều khiển triệu hồi 3 Linh Thú (1/E/L, 2/Q/U, 3/R/I) mở khóa theo tiến trình Sính Lễ:
/// mỗi con có cooldown độc lập và hỗ trợ Hợp Kích Tam Thú khi gọi 2 Linh Thú khác nhau trong 3.0s.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Health), typeof(PlayerEnergy))]
public class PlayerSummon : MonoBehaviour
{
    public const int SlotCount = 3;
    const float ResonanceWindow = 3.0f;
    const float ResonanceInternalCooldown = 4.0f;
    const int ResonanceEnergyReward = 15;
    const float ResonanceCooldownReduction = 1.5f;

    public PlayerStats stats;
    public LayerMask enemyLayer;
    public LayerMask groundLayer;
    public GameObject summonPrefab;

    [Header("Thông số Mặc Định (Fallback)")]
    public float baseCooldown = 9.0f;
    public float damageMultiplier = 1.8f;
    public int baseEnergyPerHit = 4;
    public float castLockTime = 0.08f;
    public float spawnBackOffset = 0.75f;

    public float EffectiveCooldown => GetEffectiveCooldown(0);
    public float CooldownRemaining => GetCooldownRemaining(0);
    public float CooldownNormalized => GetCooldownNormalized(0);
    public bool IsReady => IsSlotUnlocked(0) && GetCooldownRemaining(0) <= 0.001f;
    public Vector3 LastSpawnPos { get; private set; }

    public event Action OnSummonCast;
    public event Action<int> OnSlotSummonCast;
    public event Action OnResonanceTriggered;

    readonly float[] cooldowns = new float[SlotCount];
    readonly float[] lastMaxCooldowns = new float[SlotCount];

    PlayerController player;
    PlayerEnergy energy;
    PlayerModifiers modifiers;
    Health health;
    GameControls controls;

    float suppressInputUntilUnscaled = -10f;
    bool wasModalOpen;

    int lastSummonSlot = -1;
    float lastSummonTime = -100f;
    float resonanceCooldownUntil = -100f;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        energy = GetComponent<PlayerEnergy>();
        modifiers = GetComponent<PlayerModifiers>();
        health = GetComponent<Health>();
        controls = new GameControls();
    }

    void OnEnable()
    {
        if (controls == null) controls = new GameControls();
        controls.Player.Enable();
        controls.Player.Summon1.performed += HandleSummon1;
        controls.Player.Summon2.performed += HandleSummon2;
        controls.Player.Summon3.performed += HandleSummon3;
    }

    void OnDisable()
    {
        if (controls != null)
        {
            controls.Player.Summon1.performed -= HandleSummon1;
            controls.Player.Summon2.performed -= HandleSummon2;
            controls.Player.Summon3.performed -= HandleSummon3;
            controls.Player.Disable();
        }
    }

    void OnDestroy()
    {
        controls?.Dispose();
    }

    void Update()
    {
        bool modalNow =
            (UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) ||
            RelicUnlockModal.IsAnyOpen;
        if (wasModalOpen && !modalNow)
            SuppressInput(0.15f);
        wasModalOpen = modalNow;

        if (Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        for (int i = 0; i < SlotCount; i++)
        {
            if (cooldowns[i] > 0f)
                cooldowns[i] = Mathf.Max(0f, cooldowns[i] - dt);
        }
    }

    public void SuppressInput(float unscaledSeconds = 0.15f)
    {
        suppressInputUntilUnscaled = Mathf.Max(suppressInputUntilUnscaled, Time.unscaledTime + unscaledSeconds);
    }

    public SummonSkillData GetSlotData(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return null;
        if (RelicProgressManager.Instance != null)
            return RelicProgressManager.Instance.GetData((RelicId)slotIndex);
        return null;
    }

    public bool IsSlotUnlocked(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return false;
        if (RelicProgressManager.Instance != null)
            return RelicProgressManager.Instance.IsUnlocked((RelicId)slotIndex);
        return slotIndex == 0 && summonPrefab != null;
    }

    public float GetEffectiveCooldown(int slotIndex)
    {
        SummonSkillData data = GetSlotData(slotIndex);
        float cdBase = data != null ? data.baseCooldown : baseCooldown;
        float mul = modifiers != null ? modifiers.summonCooldownMultiplier : 1f;
        return cdBase * mul;
    }

    public float GetCooldownRemaining(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return 0f;
        return cooldowns[slotIndex];
    }

    public float GetCooldownNormalized(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return 0f;
        float denom = lastMaxCooldowns[slotIndex] > 0.01f
            ? lastMaxCooldowns[slotIndex]
            : GetEffectiveCooldown(slotIndex);
        return denom > 0.01f ? Mathf.Clamp01(cooldowns[slotIndex] / denom) : 0f;
    }

    public void ResetCooldownsForTest()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            cooldowns[i] = 0f;
            lastMaxCooldowns[i] = GetEffectiveCooldown(i);
        }
        lastSummonSlot = -1;
        lastSummonTime = -100f;
        resonanceCooldownUntil = -100f;
    }

    public void ResetSlotCooldown(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return;
        cooldowns[slotIndex] = 0f;
        lastMaxCooldowns[slotIndex] = GetEffectiveCooldown(slotIndex);
    }

    void HandleSummon1(InputAction.CallbackContext ctx) => TrySummon(0);
    void HandleSummon2(InputAction.CallbackContext ctx) => TrySummon(1);
    void HandleSummon3(InputAction.CallbackContext ctx) => TrySummon(2);

    public bool TrySummon() => TrySummon(0);

    public bool TrySummon(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount) return false;
        if (Time.timeScale <= 0f) return false;
        if (Time.unscaledTime < suppressInputUntilUnscaled) return false;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return false;
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) return false;
        if (RelicUnlockModal.IsAnyOpen) return false;
        if (GameManager.Instance != null && GameManager.Instance.HasEnded) return false;
        if (health == null || health.IsDead) return false;
        if (!IsSlotUnlocked(slotIndex)) return false;
        if (cooldowns[slotIndex] > 0.001f) return false;

        SummonSkillData data = GetSlotData(slotIndex);
        GameObject prefabToSpawn = data != null && data.summonPrefab != null ? data.summonPrefab : summonPrefab;
        if (prefabToSpawn == null) return false;

        int dir = player != null ? player.FacingDir : 1;
        Vector3 spawnPos = ResolveSpawnPos(dir);
        LastSpawnPos = spawnPos;

        int totalBase = stats != null
            ? stats.baseDamage + stats.bonusDamage + (modifiers != null ? modifiers.bonusDamage : 0)
            : 10;
        float skillDmgMul = data != null ? data.damageMultiplier : damageMultiplier;
        float modDmgMul = modifiers != null ? modifiers.summonDamageMultiplier : 1f;
        int dmg = Mathf.RoundToInt(totalBase * skillDmgMul * modDmgMul);
        int baseE = data != null ? data.baseEnergyPerHit : baseEnergyPerHit;
        int energyPerHit = baseE + (modifiers != null ? modifiers.bonusSummonEnergyPerHit : 0);

        float effCd = GetEffectiveCooldown(slotIndex);
        lastMaxCooldowns[slotIndex] = effCd;
        cooldowns[slotIndex] = effCd;

        GameObject go = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
        LayerMask gMask = ResolveGroundMask();
        SummonBehaviorBase behavior = go.GetComponent<SummonBehaviorBase>();
        if (behavior != null)
        {
            behavior.InitSummon(new SummonContext
            {
                facingDir = dir,
                damage = dmg,
                energyPerHit = energyPerHit,
                playerEnergy = energy,
                playerHealth = health,
                enemyLayer = enemyLayer,
                groundLayer = gMask,
                skillData = data
            });
        }
        else
        {
            SummonAlly ally = go.GetComponent<SummonAlly>();
            if (ally != null)
                ally.Init(dir, dmg, energyPerHit, energy, enemyLayer, gMask);
        }

        string sfx = data != null && !string.IsNullOrEmpty(data.castSfxId) ? data.castSfxId : "summon_roar";
        string fallbackSfx = data != null && !string.IsNullOrEmpty(data.fallbackSfxId) ? data.fallbackSfxId : "special";
        AudioManager.Play(AudioManager.HasSound(sfx) ? sfx : fallbackSfx);
        FxLibrary.Play("dust", spawnPos, 1.3f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.16f, 0.16f);

        CheckResonance(slotIndex);

        OnSummonCast?.Invoke();
        OnSlotSummonCast?.Invoke(slotIndex);

        float lockTime = data != null ? data.castLockTime : castLockTime;
        if (lockTime > 0f && player != null && !player.ActionLocked)
            StartCoroutine(BriefCastLock(lockTime));
        return true;
    }

    void CheckResonance(int slotIndex)
    {
        if (lastSummonSlot >= 0 &&
            lastSummonSlot != slotIndex &&
            (Time.time - lastSummonTime) <= ResonanceWindow &&
            Time.time >= resonanceCooldownUntil)
        {
            lastSummonSlot = -1;
            lastSummonTime = -100f;
            resonanceCooldownUntil = Time.time + ResonanceInternalCooldown;

            if (energy != null)
                energy.Add(ResonanceEnergyReward);

            for (int k = 0; k < SlotCount; k++)
            {
                if (k != slotIndex && cooldowns[k] > 0f)
                    cooldowns[k] = Mathf.Max(0f, cooldowns[k] - ResonanceCooldownReduction);
            }

            FxLibrary.Play("upgrade", transform.position + Vector3.up * 0.6f, 1.2f);
            AudioManager.Play("upgrade_pick");
            PlayerStatusTracker tracker = GetComponent<PlayerStatusTracker>();
            if (tracker != null)
            {
                tracker.ApplyResonance(1.5f);
            }
            else
            {
                DamagePopupManager.SpawnStatus(
                    transform.position + Vector3.up * 2.1f,
                    "HỢP KÍCH!",
                    new Color(1f, 0.824f, 0.247f, 1f),
                    1.25f);
            }
            OnResonanceTriggered?.Invoke();
        }
        else
        {
            lastSummonSlot = slotIndex;
            lastSummonTime = Time.time;
        }
    }

    Vector3 ResolveSpawnPos(int dir)
    {
        float spawnX = transform.position.x - dir * spawnBackOffset;
        float footY = player != null && player.groundCheck != null
            ? player.groundCheck.position.y
            : transform.position.y - 0.95f;
        float spawnY = footY;

        LayerMask gMask = ResolveGroundMask();
        if (gMask != 0)
        {
            Vector2 vOrigin = new Vector2(spawnX, footY + 1.2f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(vOrigin, Vector2.down, 12f, gMask);
            float closest = float.MaxValue;
            foreach (RaycastHit2D h in hits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.distance < closest)
                {
                    closest = h.distance;
                    spawnY = h.point.y;
                }
            }
        }
        return new Vector3(spawnX, spawnY, 0f);
    }

    LayerMask ResolveGroundMask()
    {
        if (groundLayer != 0) return groundLayer;
        if (player != null && player.groundLayer != 0) return player.groundLayer;
        return LayerMask.GetMask("Ground");
    }

    IEnumerator BriefCastLock(float lockTime)
    {
        player.ActionLocked = true;
        yield return new WaitForSeconds(lockTime);
        player.ActionLocked = false;
    }
}
