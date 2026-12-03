using UnityEngine;

/// <summary>
/// Ngữ cảnh truyền vào mọi prefab Linh Thú khi được triệu hồi.
/// </summary>
public struct SummonContext
{
    public int facingDir;
    public int damage;
    public int energyPerHit;
    public PlayerEnergy playerEnergy;
    public Health playerHealth;
    public LayerMask enemyLayer;
    public LayerMask groundLayer;
    public SummonSkillData skillData;
}

/// <summary>
/// Lớp cơ sở modular cho toàn bộ Linh Thú Triệu Hồi (Voi Chín Ngà, Gà Chín Cựa, Ngựa Chín Hồng Mao).
/// </summary>
public abstract class SummonBehaviorBase : MonoBehaviour
{
    public abstract void InitSummon(SummonContext ctx);
}

