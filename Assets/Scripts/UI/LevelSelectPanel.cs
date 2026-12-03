using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng Chọn Màn Chơi trên MainMenu: hiển thị 3 màn chơi với trạng thái Mở/Khóa,
/// Sính Lễ đặc trưng, highlight màn cao nhất đã mở và công tắc Toàn Sính Lễ (NG+).
/// </summary>
public class LevelSelectPanel : MonoBehaviour
{
    [Serializable]
    public class LevelCardUI
    {
        public CanvasGroup canvasGroup;
        public Image cardBg;
        public Image relicIcon;
        public TMP_Text titleText;
        public TMP_Text subtitleText;
        public TMP_Text descText;
        public Button playButton;
        public Image playButtonImage;
        public TMP_Text playButtonLabel;
    }

    public GameObject root;
    public LevelCardUI[] cards = new LevelCardUI[3];
    public GameObject ngPlusToggleRoot;
    public Toggle ngPlusToggle;
    public TMP_Text ngPlusToggleLabel;
    public Button backButton;
    public Sprite primaryBtnSprite;
    public Sprite secondaryBtnSprite;
    public SceneFlow sceneFlow;
    public MainMenu mainMenu;

    static readonly string[] LevelTitles =
    {
        "MÀN 1",
        "MÀN 2",
        "MÀN 3"
    };

    static readonly string[] LevelNames =
    {
        "Bến Sông Tản Viên",
        "Rừng Sâu Thượng Nguồn",
        "Đỉnh Tản Viên Quyết Chiến"
    };

    static readonly string[] LevelDescs =
    {
        "Sính Lễ: Voi Chín Ngà\nKhởi đầu hành trình",
        "Sẵn có: Voi Chín Ngà\nSính Lễ: Gà Chín Cựa (+1 thẻ)",
        "Sẵn có: Voi + Gà\nSính Lễ: Ngựa & Boss Thủy Tinh (+2 thẻ)"
    };

    public bool IsNgPlusSelected =>
        ngPlusToggle != null &&
        ngPlusToggleRoot != null &&
        ngPlusToggleRoot.activeSelf &&
        ngPlusToggle.isOn;

    void Awake()
    {
        if (ngPlusToggle != null)
        {
            ngPlusToggle.onClickCompatRemove();
        }
    }

    void OnEnable()
    {
        if (ngPlusToggle != null)
        {
            ngPlusToggle.onValueChanged.RemoveListener(HandleToggleChanged);
            ngPlusToggle.onValueChanged.AddListener(HandleToggleChanged);
        }
    }

    void OnDisable()
    {
        if (ngPlusToggle != null)
            ngPlusToggle.onValueChanged.RemoveListener(HandleToggleChanged);
    }

    public void Show(bool defaultNgPlus)
    {
        if (root != null)
            root.SetActive(true);
        Refresh(defaultNgPlus);
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
    }

    public void Refresh(bool defaultNgPlus)
    {
        int highest = GameLaunchConfig.HighestUnlockedLevel;

        if (cards != null)
        {
            for (int i = 0; i < cards.Length && i < 3; i++)
            {
                LevelCardUI card = cards[i];
                if (card == null) continue;

                bool unlocked = GameLaunchConfig.IsLevelUnlocked(i);
                if (card.titleText != null) card.titleText.text = LevelTitles[i];
                if (card.subtitleText != null) card.subtitleText.text = LevelNames[i];
                if (card.descText != null) card.descText.text = LevelDescs[i];

                if (card.canvasGroup != null)
                    card.canvasGroup.alpha = unlocked ? 1f : 0.45f;

                if (card.playButton != null)
                {
                    card.playButton.interactable = unlocked;
                    int capturedIndex = i;
                    card.playButton.onClick.RemoveAllListeners();
                    if (unlocked)
                        card.playButton.onClick.AddListener(() => EnterLevel(capturedIndex));
                }

                if (card.playButtonLabel != null)
                    card.playButtonLabel.text = unlocked ? "VÀO MÀN" : $"KHÓA — Vượt Màn {i}";

                if (card.playButtonImage != null)
                {
                    Sprite targetSprite = (unlocked && i == highest && primaryBtnSprite != null)
                        ? primaryBtnSprite
                        : secondaryBtnSprite;
                    if (targetSprite != null)
                        card.playButtonImage.sprite = targetSprite;
                }
            }
        }

        bool canNgPlus = GameLaunchConfig.IsNewGamePlusUnlocked;
        if (ngPlusToggleRoot != null)
            ngPlusToggleRoot.SetActive(canNgPlus);
        if (ngPlusToggle != null)
            ngPlusToggle.isOn = canNgPlus && defaultNgPlus;
        UpdateToggleLabel(IsNgPlusSelected);
    }

    void HandleToggleChanged(bool isOn)
    {
        UpdateToggleLabel(isOn);
    }

    void UpdateToggleLabel(bool isOn)
    {
        if (ngPlusToggleLabel != null)
            ngPlusToggleLabel.text = isOn ? "Toàn Sính Lễ (NG+): BẬT" : "Toàn Sính Lễ (NG+): TẮT";
    }

    public void EnterLevel(int levelIndex)
    {
        if (!GameLaunchConfig.IsLevelUnlocked(levelIndex)) return;
        AudioManager.Play("ui_click");
        if (sceneFlow != null)
            sceneFlow.LoadGameAtLevel(levelIndex, IsNgPlusSelected);
    }
}

static class ToggleHelperCompat
{
    public static void onClickCompatRemove(this Toggle t) { }
}

