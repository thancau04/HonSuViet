using UnityEngine;

public enum WorldHitSource
{
    BasicAttack = 0,
    SpecialDoiNui = 1,
    DeflectedWaterShot = 2,
    SummonVoi = 3,
    SummonGa = 4,
    SummonNgua = 5
}

/// <summary>
/// Giao diện chung cho mọi vật thể tương tác trong màn chơi (Trụ Ấn, Tường Nứt, Chuông Đồng)
/// nhận tác động từ đòn đánh, Dời Núi, đạn phản và 3 Linh Thú.
/// </summary>
public interface IWorldInteractableHit
{
    bool OnWorldHit(WorldHitSource source, Vector3 hitPos, PlayerEnergy energy, Health playerHealth);
}

