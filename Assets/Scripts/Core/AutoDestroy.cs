using UnityEngine;

/// <summary>
/// Tự hủy GameObject VFX sau một khoảng thời gian nhất định.
/// </summary>
public class AutoDestroy : MonoBehaviour
{
    public float lifetime = 0.5f;

    void Start()
    {
        Destroy(gameObject, lifetime);
    }
}

