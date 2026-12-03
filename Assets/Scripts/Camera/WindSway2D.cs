using UnityEngine;

/// <summary>
/// Tạo hiệu ứng đung đưa theo gió tự nhiên cho tre trúc, cây cổ thụ và thảm cỏ.
/// Kết hợp biến dạng đỉnh UV mượt (gốc cố định) cùng chuyển động phụ nhẹ ở Transform.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class WindSway2D : MonoBehaviour
{
    [Header("Cấu hình gió (Shader)")]
    [Tooltip("Biên độ đung đưa theo trục ngang.")]
    [Min(0f)] public float windStrength = 0.08f;
    [Tooltip("Tốc độ gió chính.")]
    [Min(0f)] public float windSpeed = 1.6f;
    [Tooltip("Độ rung lá phụ (tần số cao hơn, biên độ nhỏ).")]
    [Min(0f)] public float gustStrength = 0.025f;
    [Tooltip("Độ lệch pha theo từng cây để không đung đưa giống hệt nhau.")]
    public float phaseOffset = 0f;
    public bool randomizePhaseFromPosition = true;

    [Header("Nghiêng phụ nhẹ (Transform)")]
    [Tooltip("Góc nghiêng nhẹ quanh gốc (độ). Đặt nhỏ để gốc không bị trượt.")]
    [Range(0f, 5f)] public float pivotTiltDegrees = 0.8f;

    static readonly int WindStrengthId = Shader.PropertyToID("_WindStrength");
    static readonly int WindSpeedId = Shader.PropertyToID("_WindSpeed");
    static readonly int GustStrengthId = Shader.PropertyToID("_GustStrength");
    static readonly int PhaseOffsetId = Shader.PropertyToID("_PhaseOffset");

    SpriteRenderer sr;
    MaterialPropertyBlock propBlock;
    float baseZRot;
    bool initialized;

    void Awake()
    {
        Init();
    }

    void OnEnable()
    {
        Init();
        ApplyShaderProps();
    }

    void OnValidate()
    {
        Init();
        ApplyShaderProps();
    }

    void Init()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (propBlock == null) propBlock = new MaterialPropertyBlock();
        if (!initialized)
        {
            baseZRot = transform.localEulerAngles.z;
            if (randomizePhaseFromPosition)
                phaseOffset = transform.position.x * 0.73f + transform.position.y * 0.31f;
            initialized = true;
        }
    }

    void ApplyShaderProps()
    {
        if (sr == null) return;
        float dirSign = transform.lossyScale.x < 0f ? -1f : 1f;
        sr.GetPropertyBlock(propBlock);
        propBlock.SetFloat(WindStrengthId, windStrength * dirSign);
        propBlock.SetFloat(WindSpeedId, windSpeed);
        propBlock.SetFloat(GustStrengthId, gustStrength * dirSign);
        propBlock.SetFloat(PhaseOffsetId, phaseOffset);
        sr.SetPropertyBlock(propBlock);
    }

    void Update()
    {
        ApplyShaderProps();

        if (!Application.isPlaying || pivotTiltDegrees <= 0.001f) return;

        float t = Time.time * windSpeed + phaseOffset;
        float sway = Mathf.Sin(t) * 0.7f + Mathf.Sin(t * 2.13f + 1.1f) * 0.3f;
        Vector3 euler = transform.localEulerAngles;
        euler.z = baseZRot + sway * pivotTiltDegrees;
        transform.localEulerAngles = euler;
    }
}

