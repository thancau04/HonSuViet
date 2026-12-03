using UnityEngine;

/// <summary>
/// Dữ liệu cấu hình cho một Sính Lễ và kỹ năng Triệu Hồi Linh Thú tương ứng.
/// </summary>
[CreateAssetMenu(menuName = "HonSuViet/Summon Skill Data")]
public class SummonSkillData : ScriptableObject
{
    [Header("Hiển thị & Cốt truyện")]
    public RelicId id = RelicId.VoiChinNga;
    public string relicName;
    [TextArea(2, 4)] public string loreText;
    public string skillName;
    [TextArea(2, 4)] public string skillDescription;
    [TextArea(2, 3)] public string passiveDescription;
    public Sprite icon;
    public Color accentColor = new Color(0.28f, 0.9f, 0.65f, 1f);

    [Header("Chiến đấu")]
    public GameObject summonPrefab;
    public float baseCooldown = 9.0f;
    public float damageMultiplier = 1.8f;
    public int baseEnergyPerHit = 4;
    public float castLockTime = 0.08f;
    public string castSfxId = "summon_roar";
    public string fallbackSfxId = "special";
}

