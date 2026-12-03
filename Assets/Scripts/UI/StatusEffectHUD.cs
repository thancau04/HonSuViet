using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

[Serializable]
public class StatusBadgeView
{
    public GameObject root;
    public RectTransform rect;
    public UnityEngine.UI.Image background;
    public UnityEngine.UI.Outline borderOutline;
    public UnityEngine.UI.Image accentStripe;
    public TMPro.TMP_Text label;
    public UnityEngine.UI.Image timerFill;
}

/// <summary>
/// Hiển thị thanh thẻ trạng thái Đông Sơn tối giản trên góc trên-trái HUD (phía dưới cụm Màn / Linh Thú / Sính Lễ).
/// Tự ẩn hoàn toàn khi không có trạng thái nào và hỗ trợ tối đa 5 thẻ đồng thời.
/// </summary>
public class StatusEffectHUD : MonoBehaviour
{
    static readonly Color BgBronze = new Color(0.12f, 0.10f, 0.08f, 0.84f);
    static readonly Color BorderBronze = new Color(0.74f, 0.56f, 0.28f, 0.90f);
    static readonly Color TextIvory = new Color(0.980f, 0.949f, 0.878f, 1f);

    [SerializeField] PlayerStatusTracker tracker;
    [SerializeField] CanvasGroup barCanvasGroup;
    [SerializeField] RectTransform barRect;
    [SerializeField] StatusBadgeView[] badgePool = Array.Empty<StatusBadgeView>();
    [SerializeField] int maxVisibleBadges = 5;

    readonly List<ActiveStatus> sortedScratch = new List<ActiveStatus>(8);
    string[] prevBadgeIds = Array.Empty<string>();
    int[] prevTextLengths = Array.Empty<int>();
    float[] popTimers = Array.Empty<float>();
    int prevVisibleCount = -1;
    bool subscribed;

    void Awake()
    {
        if (barRect == null)
            barRect = transform as RectTransform;
        if (barCanvasGroup == null)
            barCanvasGroup = GetComponent<CanvasGroup>();
        EnsureStateArrays();
    }

    void OnEnable()
    {
        TrySubscribe();
        RefreshImmediate();
    }

    void Start()
    {
        TrySubscribe();
        RefreshImmediate();
    }

    void OnDisable()
    {
        if (subscribed && tracker != null)
            tracker.OnStatusesChanged -= HandleStatusesChanged;
        subscribed = false;
    }

    void Update()
    {
        if (tracker == null)
        {
            TrySubscribe();
            if (tracker == null) return;
        }

        if (prevVisibleCount > 0)
            RefreshVisuals(updatePopTimers: true);
    }

    public void RefreshImmediate()
    {
        RefreshVisuals(updatePopTimers: false);
        if (barRect != null)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(barRect);
    }

    void TrySubscribe()
    {
        if (tracker == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("SonTinh");
            if (p != null) tracker = p.GetComponent<PlayerStatusTracker>();
        }

        if (!subscribed && tracker != null)
        {
            tracker.OnStatusesChanged += HandleStatusesChanged;
            subscribed = true;
        }
    }

    void HandleStatusesChanged()
    {
        RefreshVisuals(updatePopTimers: false);
    }

    void RefreshVisuals(bool updatePopTimers)
    {
        EnsureStateArrays();

        IReadOnlyList<ActiveStatus> statuses = tracker != null ? tracker.ActiveStatuses : null;
        if (statuses == null || statuses.Count == 0 || badgePool == null || badgePool.Length == 0)
        {
            HideAllBadges();
            return;
        }

        sortedScratch.Clear();
        for (int i = 0; i < statuses.Count; i++)
        {
            if (statuses[i] != null)
                sortedScratch.Add(statuses[i]);
        }
        sortedScratch.Sort(CompareStatusPriority);

        int cap = Mathf.Min(Mathf.Max(1, maxVisibleBadges), badgePool.Length);
        int visibleCount = Mathf.Min(sortedScratch.Count, cap);

        if (barCanvasGroup != null)
            barCanvasGroup.alpha = visibleCount > 0 ? 1f : 0f;

        bool layoutDirty = visibleCount != prevVisibleCount;
        prevVisibleCount = visibleCount;

        float dt = Time.unscaledDeltaTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);

        for (int i = 0; i < badgePool.Length; i++)
        {
            StatusBadgeView view = badgePool[i];
            if (view == null || view.root == null) continue;

            if (i >= visibleCount)
            {
                if (view.root.activeSelf)
                    view.root.SetActive(false);
                prevBadgeIds[i] = null;
                prevTextLengths[i] = 0;
                popTimers[i] = 0f;
                continue;
            }

            ActiveStatus st = sortedScratch[i];
            if (!view.root.activeSelf)
                view.root.SetActive(true);

            bool idChanged = prevBadgeIds[i] != st.id;
            if (idChanged)
            {
                prevBadgeIds[i] = st.id;
                popTimers[i] = 0.12f;
                layoutDirty = true;
            }
            else if (updatePopTimers && popTimers[i] > 0f)
            {
                popTimers[i] = Mathf.Max(0f, popTimers[i] - dt);
            }

            if (view.rect != null)
            {
                float s = popTimers[i] > 0f
                    ? Mathf.Lerp(1.0f, 0.90f, popTimers[i] / 0.12f)
                    : 1.0f;
                view.rect.localScale = new Vector3(s, s, 1f);
            }

            if (view.background != null)
                view.background.color = BgBronze;

            Color borderCol = Color.Lerp(BorderBronze, st.accentColor, 0.45f);
            Color stripeCol = st.accentColor;
            if (st.id == PlayerStatusTracker.IdEnergyFull)
            {
                borderCol = Color.Lerp(borderCol, Color.white, pulse * 0.25f);
                stripeCol = Color.Lerp(st.accentColor, Color.white, pulse * 0.30f);
            }

            if (view.borderOutline != null)
                view.borderOutline.effectColor = borderCol;
            if (view.accentStripe != null)
                view.accentStripe.color = stripeCol;

            if (view.label != null)
            {
                view.label.color = TextIvory;
                string formatted = st.IsTimed
                    ? $"{st.displayName} <color=#{ColorUtility.ToHtmlStringRGB(st.accentColor)}>{Mathf.Max(0f, st.remainingTime).ToString("0.0", CultureInfo.InvariantCulture)}s</color>"
                    : st.displayName;

                if (view.label.text != formatted)
                {
                    view.label.text = formatted;
                    if (formatted.Length != prevTextLengths[i])
                    {
                        prevTextLengths[i] = formatted.Length;
                        layoutDirty = true;
                    }
                }
            }

            if (view.timerFill != null)
            {
                bool showTimer = st.IsTimed;
                if (view.timerFill.gameObject.activeSelf != showTimer)
                    view.timerFill.gameObject.SetActive(showTimer);
                if (showTimer)
                {
                    view.timerFill.color = st.accentColor;
                    view.timerFill.fillAmount = st.RemainingNormalized;
                }
            }

            if (layoutDirty && view.rect != null)
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(view.rect);
        }

        if (layoutDirty && barRect != null)
            UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(barRect);
    }

    void HideAllBadges()
    {
        if (barCanvasGroup != null)
            barCanvasGroup.alpha = 0f;

        bool wasVisible = prevVisibleCount > 0;
        prevVisibleCount = 0;

        if (badgePool != null)
        {
            for (int i = 0; i < badgePool.Length; i++)
            {
                if (badgePool[i] != null && badgePool[i].root != null && badgePool[i].root.activeSelf)
                    badgePool[i].root.SetActive(false);
                if (i < prevBadgeIds.Length)
                {
                    prevBadgeIds[i] = null;
                    prevTextLengths[i] = 0;
                    popTimers[i] = 0f;
                }
            }
        }

        if (wasVisible && barRect != null)
            UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(barRect);
    }

    void EnsureStateArrays()
    {
        int len = badgePool != null ? badgePool.Length : 0;
        if (prevBadgeIds.Length != len)
        {
            prevBadgeIds = new string[len];
            prevTextLengths = new int[len];
            popTimers = new float[len];
        }
    }

    static int GetPriorityRank(ActiveStatus st)
    {
        if (st == null) return 99;
        if (st.category == StatusCategory.Debuff) return 0;
        if (st.category == StatusCategory.Environment) return 1;
        if (st.id == PlayerStatusTracker.IdEnergyFull) return 3;
        return 2;
    }

    static int CompareStatusPriority(ActiveStatus a, ActiveStatus b)
    {
        int ra = GetPriorityRank(a);
        int rb = GetPriorityRank(b);
        if (ra != rb) return ra.CompareTo(rb);
        return string.CompareOrdinal(a != null ? a.id : "", b != null ? b.id : "");
    }
}

