using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị tiến trình 3 Sính Lễ (0/3 -> 3/3) dưới chân dung Sơn Tinh trên HUD.
/// </summary>
public class RelicTrackerHUD : MonoBehaviour
{
    public Image[] relicIcons = new Image[3];
    public Image[] relicFrames = new Image[3];
    public TMP_Text countText;

    static readonly Color LockedColor = new Color(0.15f, 0.15f, 0.15f, 0.45f);
    static readonly Color UnlockedFrameColor = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color LockedFrameColor = new Color(0.45f, 0.42f, 0.36f, 0.65f);

    bool subscribed;

    void Start()
    {
        TrySubscribe();
        Refresh();
    }

    void OnEnable()
    {
        TrySubscribe();
        Refresh();
    }

    void OnDisable()
    {
        if (subscribed && RelicProgressManager.Instance != null)
        {
            RelicProgressManager.Instance.OnProgressChanged -= HandleProgressChanged;
            RelicProgressManager.Instance.OnRelicUnlocked -= HandleRelicUnlocked;
        }
        subscribed = false;
    }

    void TrySubscribe()
    {
        if (subscribed || RelicProgressManager.Instance == null) return;
        RelicProgressManager.Instance.OnProgressChanged += HandleProgressChanged;
        RelicProgressManager.Instance.OnRelicUnlocked += HandleRelicUnlocked;
        subscribed = true;
    }

    void HandleProgressChanged(int unlocked, int total) => Refresh();
    void HandleRelicUnlocked(RelicId id, SummonSkillData data) => Refresh();

    public void Refresh()
    {
        RelicProgressManager mgr = RelicProgressManager.Instance;
        int unlockedCount = mgr != null ? mgr.UnlockedCount : 0;
        int total = mgr != null ? mgr.TotalRelics : 3;

        for (int i = 0; i < 3; i++)
        {
            RelicId id = (RelicId)i;
            bool isUnlocked = mgr != null && mgr.IsUnlocked(id);
            SummonSkillData data = mgr != null ? mgr.GetData(id) : null;

            if (relicIcons != null && i < relicIcons.Length && relicIcons[i] != null)
            {
                if (data != null && data.icon != null)
                    relicIcons[i].sprite = data.icon;
                relicIcons[i].color = isUnlocked ? Color.white : LockedColor;
            }

            if (relicFrames != null && i < relicFrames.Length && relicFrames[i] != null)
            {
                relicFrames[i].color = isUnlocked ? UnlockedFrameColor : LockedFrameColor;
            }
        }

        if (countText != null)
            countText.text = $"{unlockedCount}/{total}";
    }
}

