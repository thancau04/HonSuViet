using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Nguồn cấu hình chỉ số mặc định cho một loại quái (ScriptableObject).
/// </summary>
[CreateAssetMenu(menuName = "HonSuViet/Enemy Data")]
public class EnemyData : ScriptableObject
{
    [Header("Thông tin & Sinh tồn")]
    public string displayName = "Tôm Binh";
    [Min(1)] public int maxHealth = 30;
    [Min(0)] public int armor = 0;
    [Min(0f)] public float moveSpeed = 3.5f;
    [Min(0)] public int damage = 8;

    [Header("AI")]
    [Min(0f)] public float aggroRange = 12f;
    [Min(0f)] public float attackRange = 1.8f;
    [Min(0f)] public float idleTime = 0.5f;
    [Min(0f)] public float cooldown = 1.2f;
    [Min(0f)] public float hurtStun = 0.3f;
    public bool interruptibleDuringAttack = true;
    public bool hyperArmor = false;

    [Header("Đòn tấn công")]
    [Min(0f)] public float telegraphTime = 0.4f;
    [Min(0f)] public float lungeSpeed = 9f;
    [Min(0f)] public float lungeDuration = 0.25f;
    [Min(0f)] public float hitActiveTime = 0.1f;
    public Vector2 hitboxSize = new Vector2(1.2f, 1f);
    public Vector2 hitboxOffset = new Vector2(0.6f, 0f);
    [Min(0f)] public float knockbackForce = 5f;

    [Header("Tầm xa (Cá Phun Nước)")]
    [Min(0f)] public float preferredRangeMin = 5f;
    [Min(0f)] public float preferredRangeMax = 7f;
    [Min(0f)] public float retreatRange = 4f;
    [Min(0f)] public float projectileSpeed = 10f;

#if UNITY_EDITOR
    void OnValidate()
    {
        // Đồng bộ ngay sang các EnemyBase đang dùng asset này trong Editor để Inspector luôn khớp config.
        EditorApplication.delayCall -= SyncReferencingEnemies;
        EditorApplication.delayCall += SyncReferencingEnemies;
    }

    void SyncReferencingEnemies()
    {
        if (this == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (EnemyBase enemy in Resources.FindObjectsOfTypeAll<EnemyBase>())
        {
            if (enemy != null && enemy.data == this && !enemy.overrideHealthStats)
                enemy.SyncHealthFromConfig();
        }
    }
#endif
}