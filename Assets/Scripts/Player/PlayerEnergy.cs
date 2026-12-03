using System;
using UnityEngine;

[RequireComponent(typeof(Health))]
public class PlayerEnergy : MonoBehaviour
{
    public int maxEnergy = 100;
    public int gainOnHit = 8;
    public int gainWhenHurt = 3;

    public int Current { get; private set; }
    public bool IsFull => Current >= maxEnergy;
    public event Action<int, int> OnEnergyChanged;     // (hiện tại, tối đa)

    Health health;
    PlayerModifiers modifiers;

    void Awake()
    {
        health = GetComponent<Health>();
        modifiers = GetComponent<PlayerModifiers>();
    }
    void OnEnable()  { health.OnDamaged += HandleDamaged; }
    void OnDisable() { health.OnDamaged -= HandleDamaged; }
    void Start()     { OnEnergyChanged?.Invoke(Current, maxEnergy); }

    void HandleDamaged(int damage, Vector2 knockback) { Add(gainWhenHurt); }

    public void Add(int amount)
    {
        if (amount > 0 && modifiers != null && modifiers.relicEnergyGainBonus > 0f)
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f + modifiers.relicEnergyGainBonus)));

        Current = Mathf.Clamp(Current + amount, 0, maxEnergy);
        OnEnergyChanged?.Invoke(Current, maxEnergy);
    }

    public void AddWithCombo(int baseAmount)
    {
        if (baseAmount <= 0) return;
        float mul = ComboTracker.Instance != null ? ComboTracker.Instance.EnergyBonusMultiplier : 1f;
        Add(Mathf.RoundToInt(baseAmount * mul));
    }

    public bool TrySpend(int amount)
    {
        if (Current < amount) return false;
        Current -= amount;
        OnEnergyChanged?.Invoke(Current, maxEnergy);
        return true;
    }

    [ContextMenu("Test: đầy Linh Khí")]
    void TestFill() { Add(maxEnergy); }
}
