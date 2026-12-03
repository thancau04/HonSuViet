using System;
using System.Collections;
using UnityEngine;

public enum DamageKind { Normal, Crit, Deflected, Special, SilentKill, Hazard }

public class Health : MonoBehaviour
{
    public int maxHealth = 1000;
    public int armor = 50;
    public float hurtInvincibleTime = 0.6f;   // kẻ thù sẽ đặt về 0
    public bool flickerWhenHurt = true;

    public int CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvincible => Time.time < invincibleUntil;
    public bool IsVulnerable => !IsDead && Time.time < vulnerableUntil;
    public float VulnerableMultiplier => IsVulnerable ? vulnerableMul : 1f;
    public bool HasStoneShield => !IsDead && stoneShieldActive && Time.time < stoneShieldUntil;

    public event Action<int, int> OnHealthChanged;                  // (hiện tại, tối đa)
    public event Action<int, Vector2> OnDamaged;                    // (sát thương, lực đẩy)
    public event Action<int, Vector2, DamageKind> OnDamagedDetailed; // (sát thương, lực đẩy, loại)
    public event Action<int> OnHealed;                              // (lượng máu thực hồi)
    public event Action<float, float> OnVulnerableApplied;          // (thời gian, hệ số)
    public event Action<float> OnStoneShieldApplied;                // (thời gian)
    public event Action OnStoneShieldBlocked;
    public event Action OnDeath;

    float invincibleUntil;
    float vulnerableUntil = -1f;
    float vulnerableMul = 1f;
    bool stoneShieldActive;
    float stoneShieldUntil = -1f;
    SpriteRenderer[] sprites;

    void Awake()
    {
        var allSprites = GetComponentsInChildren<SpriteRenderer>(true);
        var filtered = new System.Collections.Generic.List<SpriteRenderer>(allSprites.Length);
        foreach (var sr in allSprites)
        {
            if (sr == null) continue;
            if (sr.GetComponentInParent<WorldHealthBar>() != null) continue;
            if (sr.GetComponentInParent<StunHaloVfx>() != null) continue;
            if (sr.GetComponentInParent<StoneShieldVfx>() != null) continue;
            if (sr.GetComponentInParent<HorseBuffVfx>() != null) continue;
            filtered.Add(sr);
        }
        sprites = filtered.ToArray();
        CurrentHealth = maxHealth;
    }

    public void ResetHealth()
    {
        IsDead = false;
        vulnerableUntil = -1f;
        vulnerableMul = 1f;
        stoneShieldActive = false;
        stoneShieldUntil = -1f;
        CurrentHealth = maxHealth;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void SetInvincible(float seconds)
    {
        invincibleUntil = Mathf.Max(invincibleUntil, Time.time + seconds);
    }

    public void ApplyVulnerable(float duration = 3.5f, float damageMul = 1.25f)
    {
        if (IsDead || duration <= 0f) return;
        vulnerableUntil = Mathf.Max(vulnerableUntil, Time.time + duration);
        vulnerableMul = Mathf.Max(vulnerableMul, damageMul);
        OnVulnerableApplied?.Invoke(duration, vulnerableMul);
    }

    public void ApplyStoneShield(float duration = 2.0f)
    {
        if (IsDead || duration <= 0f) return;
        stoneShieldActive = true;
        stoneShieldUntil = Mathf.Max(stoneShieldUntil, Time.time + duration);
        OnStoneShieldApplied?.Invoke(duration);
    }

    // Trả về true nếu sát thương thực sự được áp dụng.
    public bool TakeDamage(int damage, Vector2 knockback = default)
        => TakeDamage(damage, knockback, DamageKind.Normal);

    public bool TakeDamage(int damage, Vector2 knockback, DamageKind kind)
    {
        if (IsDead || IsInvincible || damage <= 0) return false;

        if (HasStoneShield && kind != DamageKind.SilentKill && kind != DamageKind.Hazard)
        {
            stoneShieldActive = false;
            stoneShieldUntil = -1f;
            SetInvincible(0.25f);
            OnStoneShieldBlocked?.Invoke();
            AudioManager.Play("deflect");
            FxLibrary.Play("deflect", transform.position + Vector3.up * 0.6f, 1.15f);
            DamagePopupManager.SpawnStatus(transform.position + Vector3.up * 1.9f, "CHẮN!", new Color(0.392f, 1f, 0.855f, 1f));
            return false;
        }

        if (IsVulnerable && kind != DamageKind.SilentKill)
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * vulnerableMul));

        CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        OnDamaged?.Invoke(damage, knockback);
        OnDamagedDetailed?.Invoke(damage, knockback, kind);

        if (CurrentHealth == 0)
        {
            IsDead = true;
            OnDeath?.Invoke();
            return true;
        }

        if (hurtInvincibleTime > 0f)
        {
            SetInvincible(hurtInvincibleTime);
            if (flickerWhenHurt) StartCoroutine(Flicker(hurtInvincibleTime));
        }
        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;
        int before = CurrentHealth;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        int actual = CurrentHealth - before;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (actual > 0) OnHealed?.Invoke(actual);
    }

    /// <summary>Tăng máu tối đa khi nhận nâng cấp, tùy chọn hồi thêm đúng lượng vừa tăng.</summary>
    public void IncreaseMaxHealth(int delta, bool healDelta = true)
    {
        if (delta <= 0) return;
        maxHealth += delta;
        int actualHealed = 0;
        if (healDelta && !IsDead)
        {
            int before = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + delta);
            actualHealed = CurrentHealth - before;
        }
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (actualHealed > 0) OnHealed?.Invoke(actualHealed);
    }

    IEnumerator Flicker(float duration)
    {
        float end = Time.time + duration;
        bool visible = true;
        while (Time.time < end)
        {
            visible = !visible;
            SetAlpha(visible ? 1f : 0.3f);
            yield return new WaitForSeconds(0.06f);
        }
        SetAlpha(1f);
    }

    void SetAlpha(float a)
    {
        foreach (var s in sprites)
        {
            if (s == null) continue;
            Color c = s.color;
            c.a = a;
            s.color = c;
        }
    }

    [ContextMenu("Test: nhận 10 sát thương")]
    void TestDamage() { TakeDamage(10); }
}
