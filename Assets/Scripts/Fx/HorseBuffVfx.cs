using UnityEngine;

/// <summary>
/// Hào quang gió đỏ-ngọc quay quanh Sơn Tinh trong thời gian buff Hồng Mao Phi Phong (Ngựa Chín Hồng Mao).
/// </summary>
public class HorseBuffVfx : MonoBehaviour
{
    public PlayerModifiers targetModifiers;
    public Sprite dotSprite;
    public SpriteRenderer[] nodes;
    public float radiusX = 0.82f;
    public float radiusY = 0.88f;
    public float spinSpeed = 7.2f;
    public float nodeScale = 0.28f;

    float angle;
    bool wasActive;

    void Awake()
    {
        if (targetModifiers == null)
            targetModifiers = GetComponentInParent<PlayerModifiers>();
        EnsureNodes();
        SetNodesVisible(false);
    }

    void Update()
    {
        bool active = targetModifiers != null && targetModifiers.IsHorseBuffActive;
        if (active != wasActive)
        {
            wasActive = active;
            SetNodesVisible(active);
        }

        if (!active || nodes == null) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        angle += spinSpeed * Time.deltaTime;
        int n = nodes.Length;
        for (int i = 0; i < n; i++)
        {
            if (nodes[i] == null) continue;
            float a = angle + (i * Mathf.PI * 2f / n);
            float yWave = Mathf.Sin(a * 1.5f + Time.time * 5f) * 0.14f;
            nodes[i].transform.localPosition = new Vector3(Mathf.Cos(a) * radiusX, Mathf.Sin(a) * radiusY * 0.55f + yWave, 0f);
            float s = nodeScale * (0.80f + 0.25f * Mathf.Sin(Time.time * 12f + i));
            nodes[i].transform.localScale = new Vector3(s, s, 1f);
        }
    }

    void SetNodesVisible(bool on)
    {
        if (nodes == null) return;
        foreach (var sr in nodes)
        {
            if (sr != null)
                sr.enabled = on;
        }
    }

    void EnsureNodes()
    {
        if (nodes != null && nodes.Length > 0 && nodes[0] != null) return;
        var existing = GetComponentsInChildren<SpriteRenderer>(true);
        if (existing != null && existing.Length >= 6)
        {
            nodes = existing;
            return;
        }

        nodes = new SpriteRenderer[6];
        for (int i = 0; i < 6; i++)
        {
            var go = new GameObject($"HorseWindNode_{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dotSprite;
            sr.color = i % 2 == 0
                ? new Color(1.00f, 0.353f, 0.373f, 0.80f)
                : new Color(0.302f, 1.00f, 0.792f, 0.78f);
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 3;
            sr.enabled = false;
            nodes[i] = sr;
        }
    }
}

