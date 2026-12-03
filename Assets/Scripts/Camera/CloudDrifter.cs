using UnityEngine;

/// <summary>
/// Điều khiển đám mây trôi ngang bầu trời kèm nhịp bồng bềnh nhẹ và tự vòng lặp quanh Camera.
/// </summary>
public class CloudDrifter : MonoBehaviour
{
    [Header("Tốc độ trôi & Parallax")]
    [Tooltip("Vận tốc trôi ngang (âm = trôi sang trái, dương = trôi sang phải).")]
    public float driftSpeed = 0.45f;
    [Range(0f, 1f)]
    [Tooltip("Mây bám theo camera một phần để luôn giữ độ sâu xa.")]
    public float followCameraFactor = 0.85f;
    [Tooltip("Nửa bề rộng vùng lặp tính từ tâm camera.")]
    public float wrapHalfWidth = 18f;

    [Header("Nhịp bồng bềnh")]
    [Min(0f)] public float bobAmplitude = 0.12f;
    [Min(0f)] public float bobFrequency = 0.4f;
    public float phaseOffset = 0f;

    Transform cam;
    float localOffsetX;
    float baseY;

    void Start()
    {
        if (Camera.main != null) cam = Camera.main.transform;
        float camX = cam != null ? cam.position.x : 0f;
        localOffsetX = transform.position.x - camX * followCameraFactor;
        baseY = transform.position.y;
        if (Mathf.Approximately(phaseOffset, 0f))
            phaseOffset = transform.position.x * 0.37f;
    }

    void LateUpdate()
    {
        if (cam == null && Camera.main != null) cam = Camera.main.transform;

        localOffsetX += driftSpeed * Time.deltaTime;
        float camX = cam != null ? cam.position.x : 0f;
        float baseCamOffset = camX * followCameraFactor;
        float worldX = baseCamOffset + localOffsetX;

        // Vòng lặp mượt hai chiều khi đám mây đi quá mép khung nhìn camera
        if (wrapHalfWidth > 1f)
        {
            float relToCam = worldX - camX;
            if (relToCam > wrapHalfWidth)
                localOffsetX -= wrapHalfWidth * 2f;
            else if (relToCam < -wrapHalfWidth)
                localOffsetX += wrapHalfWidth * 2f;
            worldX = baseCamOffset + localOffsetX;
        }

        float y = baseY + Mathf.Sin(Time.time * bobFrequency + phaseOffset) * bobAmplitude;
        transform.position = new Vector3(worldX, y, transform.position.z);
    }
}

