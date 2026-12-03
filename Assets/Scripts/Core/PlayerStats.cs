using UnityEngine;

[CreateAssetMenu(menuName = "HonSuViet/Player Stats")]
public class PlayerStats : ScriptableObject
{
    public int baseDamage = 10;
    public int bonusDamage = 0;               // nâng cấp tuần 3 sẽ cộng vào đây
    [Range(0f, 1f)] public float critChance = 0.1f;
    public float critMultiplier = 1.5f;
}
