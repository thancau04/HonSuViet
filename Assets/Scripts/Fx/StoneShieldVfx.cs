using UnityEngine;

/// <summary>
/// Hào quang Lá Chắn Thạch Khí quanh Sơn Tinh trong thời gian khiên còn hiệu lực.
/// </summary>
public class StoneShieldVfx : MonoBehaviour
{
    public Health targetHealth;
    public Sprite dotSprite;
    public SpriteRenderer[] nodes;
    public float radiusX = 0.75f;
    public float radiusY = 0.95f;
    public float spinSpeed = 3.2f;
    public float nodeScale = 0.34f;

    float angle;
    bool wasActive;

    void Awake()
    {
        if (targetHealth == null)
            targetHealth = GetComponentInParent<Health>();
        EnsureNodes();
        SetNodesVisible(false);
    }

    void Update()
    {
        bool active = targetHealth != null && targetHealth.HasStoneShield;
        if (active != wasActive)
        {
            wasActive = active;
            SetNodesVisible(active);
        }

        if (!active || nodes == null) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        angle += spinSpeed * Time.deltaTime;
        float pulse = 0.92f + 0.08f * Mathf.Sin(Time.time * 7f);
        int n = nodes.Length;
        for (int i = 0; i < n; i++)
        {
            if (nodes[i] == null) continue;
            float a = angle + (i * Mathf.PI * 2f / n);
            nodes[i].transform.localPosition = new Vector3(Mathf.Cos(a) * radiusX * pulse, Mathf.Sin(a) * radiusY * pulse, 0f);
            float s = nodeScale * (0.85f + 0.20f * Mathf.Sin(Time.time * 9f + i));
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
            var go = new GameObject($"ShieldNode_{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dotSprite;
            sr.color = i % 2 == 0
                ? new Color(0.39f, 1.00f, 0.85f, 0.75f)
                : new Color(0.95f, 0.80f, 0.35f, 0.70f);
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 2;
            sr.enabled = false;
            nodes[i] = sr;
        }
    }
}

