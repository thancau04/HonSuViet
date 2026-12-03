using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lưu trữ chỉ số nâng cấp runtime trên Sơn Tinh, Phước Lành Sính Lễ và buff tạm thời (Hồng Mao Phi Phong).
/// </summary>
public class PlayerModifiers : MonoBehaviour
{
    public event Action<float> OnHorseBuffApplied;
    public event Action OnTemporaryBuffsCleared;
    const float HorseMoveSpeedBonus = 0.28f;
    const float HorseCritBonus = 0.25f;
    const float HorseDashCooldownReduction = 0.35f;

    public int bonusDamage;
    public float bonusCritChance;
    public float moveSpeedMultiplier = 1f;
    public float dashCooldownMultiplier = 1f;
    public int bonusEnergyGain;
    public float bonusSpecialRadius;
    public int healOnClear;
    public float summonCooldownMultiplier = 1f;
    public float summonDamageMultiplier = 1f;
    public int bonusSummonEnergyPerHit = 0;

    [Header("Phước Lành Sính Lễ")]
    public float relicEnergyGainBonus = 0f;
    public float relicMoveSpeedBonus = 0f;

    readonly Dictionary<UpgradeData, int> stacks = new Dictionary<UpgradeData, int>();
    Health cachedHealth;
    float horseBuffUntil = -10f;

    public bool IsHorseBuffActive => Time.time < horseBuffUntil && (cachedHealth == null || !cachedHealth.IsDead);
    public float HorseBuffRemaining => IsHorseBuffActive ? Mathf.Max(0f, horseBuffUntil - Time.time) : 0f;

    public float EffectiveMoveSpeedMultiplier =>
        moveSpeedMultiplier + relicMoveSpeedBonus + (IsHorseBuffActive ? HorseMoveSpeedBonus : 0f);

    public float EffectiveBonusCritChance =>
        bonusCritChance + (IsHorseBuffActive ? HorseCritBonus : 0f);

    public float EffectiveDashCooldownMultiplier =>
        Mathf.Max(0.3f, dashCooldownMultiplier - (IsHorseBuffActive ? HorseDashCooldownReduction : 0f));

    void Awake()
    {
        cachedHealth = GetComponent<Health>();
    }

    void OnEnable()
    {
        if (cachedHealth == null) cachedHealth = GetComponent<Health>();
        if (cachedHealth != null)
            cachedHealth.OnDeath += ClearTemporaryBuffs;
    }

    void OnDisable()
    {
        if (cachedHealth != null)
            cachedHealth.OnDeath -= ClearTemporaryBuffs;
    }

    public void ApplyHorseBuff(float duration = 4.0f)
    {
        if (cachedHealth != null && cachedHealth.IsDead) return;
        float clamped = Mathf.Max(0.01f, duration);
        horseBuffUntil = Time.time + clamped;
        OnHorseBuffApplied?.Invoke(clamped);
    }

    public void ClearTemporaryBuffs()
    {
        horseBuffUntil = -10f;
        OnTemporaryBuffsCleared?.Invoke();
    }

    public int GetStacks(UpgradeData data)
    {
        if (data == null) return 0;
        return stacks.TryGetValue(data, out int count) ? count : 0;
    }

    public bool CanTake(UpgradeData data)
    {
        if (data == null) return false;
        return GetStacks(data) < Mathf.Max(1, data.maxStacks);
    }

    /// <summary>Áp dụng một lần chọn nâng cấp và cập nhật ngay chỉ số liên quan.</summary>
    public void Apply(UpgradeData data, Health playerHealth)
    {
        if (data == null || !CanTake(data)) return;

        stacks[data] = GetStacks(data) + 1;

        switch (data.type)
        {
            case UpgradeType.Damage:
                bonusDamage += Mathf.RoundToInt(data.value);
                break;
            case UpgradeType.CritChance:
                bonusCritChance += data.value;
                break;
            case UpgradeType.MaxHealth:
                if (playerHealth != null)
                    playerHealth.IncreaseMaxHealth(Mathf.RoundToInt(data.value), healDelta: true);
                break;
            case UpgradeType.MoveSpeed:
                moveSpeedMultiplier += data.value;
                break;
            case UpgradeType.DashCooldown:
                dashCooldownMultiplier = Mathf.Max(0.3f, dashCooldownMultiplier + data.value);
                break;
            case UpgradeType.EnergyGain:
                bonusEnergyGain += Mathf.RoundToInt(data.value);
                break;
            case UpgradeType.SpecialRadius:
                bonusSpecialRadius += data.value;
                break;
            case UpgradeType.HealOnClear:
                healOnClear += Mathf.RoundToInt(data.value);
                break;
            case UpgradeType.SummonMastery:
                summonCooldownMultiplier = Mathf.Max(0.45f, summonCooldownMultiplier - 0.25f);
                summonDamageMultiplier += 0.35f;
                bonusSummonEnergyPerHit += 8;
                break;
        }
    }

    public void ResetAll()
    {
        bonusDamage = 0;
        bonusCritChance = 0f;
        moveSpeedMultiplier = 1f;
        dashCooldownMultiplier = 1f;
        bonusEnergyGain = 0;
        bonusSpecialRadius = 0f;
        healOnClear = 0;
        summonCooldownMultiplier = 1f;
        summonDamageMultiplier = 1f;
        bonusSummonEnergyPerHit = 0;
        relicEnergyGainBonus = 0f;
        relicMoveSpeedBonus = 0f;
        ClearTemporaryBuffs();
        stacks.Clear();
    }
}
