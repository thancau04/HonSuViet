using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pool chữ nổi trạng thái trên đầu Sơn Tinh khi một trạng thái mới bắt đầu kích hoạt.
/// Chạy bằng unscaledDeltaTime và tự dọn khi chuyển màn.
/// </summary>
public class StatusFloatingText : MonoBehaviour
{
    class FloatingEntry
    {
        public GameObject go;
        public TMPro.TextMeshPro tmp;
        public Vector3 basePos;
        public Color baseColor;
        public float elapsed;
        public float spawnUnscaledTime;
        public bool active;
    }

    [SerializeField] PlayerStatusTracker tracker;
    [SerializeField] Transform targetTransform;
    [SerializeField] TMPro.TMP_FontAsset fontAsset;
    [SerializeField] Material fontMaterial;
    [SerializeField] int poolSize = 6;
    [SerializeField] float headOffsetY = 2.35f;
    [SerializeField] float riseDistance = 0.65f;
    [SerializeField] float duration = 0.85f;
    [SerializeField] float fontSize = 5.4f;
    [SerializeField] string sortingLayerName = "Default";
    [SerializeField] int sortingOrder = 12;

    readonly List<FloatingEntry> entries = new List<FloatingEntry>(6);
    LevelManager subscribedLevelManager;
    bool subscribedTracker;

    void Awake()
    {
        BuildPool();
    }

    void OnEnable()
    {
        TrySubscribe();
    }

    void Start()
    {
        TrySubscribe();
    }

    void OnDisable()
    {
        Unsubscribe();
    }

    void OnDestroy()
    {
        Unsubscribe();
    }

    void Update()
    {
        if (FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) return;

        float dt = Time.unscaledDeltaTime;
        float dur = Mathf.Max(0.1f, duration);

        for (int i = 0; i < entries.Count; i++)
        {
            FloatingEntry e = entries[i];
            if (!e.active) continue;

            e.elapsed += dt;
            float t = Mathf.Clamp01(e.elapsed / dur);

            float y = riseDistance * EaseOutCubic(t);
            e.go.transform.position = e.basePos + new Vector3(0f, y, 0f);

            float scale;
            if (t < 0.20f)
                scale = Mathf.Lerp(0.85f, 1.08f, t / 0.20f);
            else if (t < 0.40f)
                scale = Mathf.Lerp(1.08f, 1.0f, (t - 0.20f) / 0.20f);
            else
                scale = 1.0f;
            e.go.transform.localScale = Vector3.one * scale;

            if (e.tmp != null)
            {
                float alpha = t < 0.55f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f);
                Color c = e.baseColor;
                c.a = e.baseColor.a * alpha;
                e.tmp.color = c;
            }

            if (e.elapsed >= dur)
            {
                e.active = false;
                e.go.SetActive(false);
            }
        }
    }

    public void ClearAllActive()
    {
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].active = false;
            if (entries[i].go != null)
                entries[i].go.SetActive(false);
        }
    }

    void TrySubscribe()
    {
        if (tracker == null || targetTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("SonTinh");
            if (p != null)
            {
                if (tracker == null) tracker = p.GetComponent<PlayerStatusTracker>();
                if (targetTransform == null) targetTransform = p.transform;
            }
        }

        if (!subscribedTracker && tracker != null)
        {
            tracker.OnStatusStarted += HandleStatusStarted;
            subscribedTracker = true;
        }

        if (subscribedLevelManager == null && LevelManager.Instance != null)
        {
            subscribedLevelManager = LevelManager.Instance;
            subscribedLevelManager.LevelLoaded += HandleLevelLoaded;
        }
    }

    void Unsubscribe()
    {
        if (subscribedTracker && tracker != null)
            tracker.OnStatusStarted -= HandleStatusStarted;
        subscribedTracker = false;

        if (subscribedLevelManager != null)
        {
            subscribedLevelManager.LevelLoaded -= HandleLevelLoaded;
            subscribedLevelManager = null;
        }
    }

    void HandleLevelLoaded(int levelIndex, int totalLevels)
    {
        ClearAllActive();
    }

    void HandleStatusStarted(ActiveStatus status)
    {
        if (status == null || !status.showFloating) return;
        if (status.id == PlayerStatusTracker.IdEnergyFull) return;
        if (string.IsNullOrEmpty(status.floatingText)) return;
        if (targetTransform == null) return;

        FloatingEntry slot = AcquireSlot();
        if (slot == null) return;

        float now = Time.unscaledTime;
        int recentOverlap = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            FloatingEntry other = entries[i];
            if (other != slot && other.active && (now - other.spawnUnscaledTime) < 0.45f)
                recentOverlap++;
        }

        Vector3 spawnPos = targetTransform.position + new Vector3(0f, headOffsetY + recentOverlap * 0.58f, 0f);
        slot.basePos = spawnPos;
        slot.baseColor = status.accentColor;
        slot.elapsed = 0f;
        slot.spawnUnscaledTime = now;
        slot.active = true;

        slot.go.transform.position = spawnPos;
        slot.go.transform.localScale = Vector3.one * 0.85f;

        if (slot.tmp != null)
        {
            slot.tmp.text = status.floatingText;
            slot.tmp.color = status.accentColor;
        }

        slot.go.SetActive(true);
    }

    FloatingEntry AcquireSlot()
    {
        FloatingEntry oldest = null;
        float maxElapsed = -1f;
        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].active)
                return entries[i];
            if (entries[i].elapsed > maxElapsed)
            {
                maxElapsed = entries[i].elapsed;
                oldest = entries[i];
            }
        }
        return oldest;
    }

    void BuildPool()
    {
        int count = Mathf.Clamp(poolSize, 2, 12);
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject($"StatusFloat_{i}");
            go.transform.SetParent(transform, false);

            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            if (fontAsset != null) tmp.font = fontAsset;
            if (fontMaterial != null) tmp.fontSharedMaterial = fontMaterial;
            tmp.fontSize = fontSize;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tmp.richText = false;
            tmp.raycastTarget = false;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = sortingLayerName;
                mr.sortingOrder = sortingOrder;
            }

            go.SetActive(false);
            entries.Add(new FloatingEntry
            {
                go = go,
                tmp = tmp,
                active = false
            });
        }
    }

    static float EaseOutCubic(float x)
    {
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }
}
