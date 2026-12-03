using UnityEngine;

/// <summary>
/// Tạo chuyển động đung đưa tự nhiên theo gió quanh trục Z kèm co giãn nhẹ phần tán lá.
/// </summary>
public class WindSway : MonoBehaviour
{
    [Header("Đung đưa theo gió")]
    [Tooltip("Biên độ góc xoay quanh trục Z (độ).")]
    public float swayAngle = 2.5f;
    [Tooltip("Tốc độ đung đưa.")]
    public float swaySpeed = 1.6f;
    public bool randomizePhaseOnStart = true;
    public float phaseOffset = 0f;

    [Header("Co giãn lá nhẹ (tùy chọn)")]
    public bool enableSubtleScale = true;
    [Range(0f, 0.05f)] public float scalePulseAmount = 0.012f;
    public float scalePulseSpeed = 2.4f;

    float baseZ;
    Vector3 baseScale;

    void Start()
    {
        baseZ = transform.localEulerAngles.z;
        baseScale = transform.localScale;
        if (randomizePhaseOnStart)
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        float angle = Mathf.Sin(Time.time * swaySpeed + phaseOffset) * swayAngle;
        Vector3 euler = transform.localEulerAngles;
        euler.z = baseZ + angle;
        transform.localEulerAngles = euler;

        if (enableSubtleScale && scalePulseAmount > 0f)
        {
            float pulse = Mathf.Sin(Time.time * scalePulseSpeed + phaseOffset * 1.37f) * scalePulseAmount;
            transform.localScale = new Vector3(
                baseScale.x * (1f + pulse),
                baseScale.y * (1f - pulse * 0.5f),
                baseScale.z);
        }
    }
}

