using UnityEngine;

public enum UpgradeType
{
    Damage,
    CritChance,
    MaxHealth,
    MoveSpeed,
    DashCooldown,
    EnergyGain,
    SpecialRadius,
    HealOnClear,
    SummonMastery
}

/// <summary>
/// Dữ liệu một thẻ nâng cấp cho Sơn Tinh sau khi dọn sạch khu vực chiến đấu.
/// </summary>
[CreateAssetMenu(menuName = "HonSuViet/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    public Sprite icon;
    public UpgradeType type;
    public float value;
    [Min(1)] public int maxStacks = 3;
    public bool requiresAnyRelicUnlocked = false;
    public Color accentColor = new Color(0.95f, 0.78f, 0.32f, 1f);
}

