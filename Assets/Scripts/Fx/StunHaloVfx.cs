using UnityEngine;

/// <summary>
/// Vòng 3 hạt sao/đá ngọc xoay trên đầu quái khi bị Choáng Địa Chấn.
/// Gắn trực tiếp dưới Root (không lật theo Visual).
/// </summary>
public class StunHaloVfx : MonoBehaviour
{
    public Sprite orbSprite;
    public SpriteRenderer[] orbs;
    public float radiusX = 0.42f;
    public float radiusY = 0.14f;
    public float spinSpeed = 5.5f;
    public float orbScale = 0.36f;

    bool active;
    float angle;

    void Awake()
    {
        EnsureOrbs();
        SetActive(false);
    }

    public void SetActive(bool on)
    {
        active = on;
        EnsureOrbs();
        if (orbs == null) return;
        foreach (var sr in orbs)
        {
            if (sr != null)
                sr.enabled = on;
        }
    }

    void Update()
    {
        if (!active || orbs == null || orbs.Length == 0) return;
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        angle += spinSpeed * Time.deltaTime;
        int n = orbs.Length;
        for (int i = 0; i < n; i++)
        {
            if (orbs[i] == null) continue;
            float a = angle + (i * Mathf.PI * 2f / n);
            float x = Mathf.Cos(a) * radiusX;
            float y = Mathf.Sin(a) * radiusY;
            orbs[i].transform.localPosition = new Vector3(x, y, 0f);
            float depthScale = orbScale * (0.85f + 0.25f * (-Mathf.Sin(a) * 0.5f + 0.5f));
            orbs[i].transform.localScale = new Vector3(depthScale, depthScale, 1f);
        }
    }

    void EnsureOrbs()
    {
        if (orbs != null && orbs.Length > 0 && orbs[0] != null) return;

        var existing = GetComponentsInChildren<SpriteRenderer>(true);
        if (existing != null && existing.Length >= 3)
        {
            orbs = existing;
            return;
        }

        orbs = new SpriteRenderer[3];
        Color[] colors =
        {
            new Color(1.00f, 0.85f, 0.35f, 0.95f),
            new Color(0.39f, 1.00f, 0.85f, 0.95f),
            new Color(1.00f, 0.72f, 0.22f, 0.95f),
        };
        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject($"Orb_{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = orbSprite;
            sr.color = colors[i];
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 8;
            sr.enabled = active;
            orbs[i] = sr;
        }
    }
}

