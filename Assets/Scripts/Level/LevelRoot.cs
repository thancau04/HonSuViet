using UnityEngine;

/// <summary>
/// Gốc của mỗi prefab màn chơi: giữ điểm xuất phát, giới hạn camera và các vùng chạm trán.
/// </summary>
public class LevelRoot : MonoBehaviour
{
    public Transform playerStart;
    public float left = -5f;
    public float right = 65f;
    public float cameraMinY = 0f;
    public float cameraMaxY = 3f;
    public EncounterZone[] zones;

    public bool AllZonesCleared
    {
        get
        {
            if (zones == null) return true;
            foreach (EncounterZone z in zones)
            {
                if (z != null && !z.IsCleared) return false;
            }
            return true;
        }
    }
}

