using UnityEngine;

/// <summary>
/// Cho đám mây trôi ngang nhẹ nhàng theo localPosition.x và tự vòng lặp qua hai biên.
/// </summary>
public class CloudDrift : MonoBehaviour
{
    [Header("Di chuyển & Biên vòng lặp (Local Space)")]
    [Tooltip("Tốc độ trôi ngang (dương: sang phải, âm: sang trái).")]
    public float speed = 0.25f;
    public float minX = -13.5f;
    public float maxX = 13.5f;

    void Update()
    {
        if (maxX <= minX) return;

        Vector3 pos = transform.localPosition;
        pos.x += speed * Time.deltaTime;

        float span = maxX - minX;
        if (speed >= 0f && pos.x > maxX)
            pos.x = minX + ((pos.x - maxX) % span);
        else if (speed < 0f && pos.x < minX)
            pos.x = maxX - ((minX - pos.x) % span);

        transform.localPosition = pos;
    }
}

