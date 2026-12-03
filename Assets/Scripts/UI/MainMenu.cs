using UnityEngine;

/// <summary>
/// Điều khiển giao diện MainMenu (Chính / Chọn Màn / Cài đặt / Tín dụng) kèm nhịp bồng bềnh nhẹ cho Logo.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public GameObject mainPanel;
    public GameObject settingsPanel;
    public GameObject creditsPanel;
    public LevelSelectPanel levelSelectPanel;
    public GameObject btnAllRelics;
    public GameObject storyReplayBar;
    public GameObject btnReplayEnding;
    public RectTransform logoRect;
    public float logoBobAmplitude = 6f;
    public float logoBobSpeed = 1.8f;

    Vector2 logoBasePos;
    bool hasLogoBase;

    void Awake()
    {
        if (logoRect != null)
        {
            logoBasePos = logoRect.anchoredPosition;
            hasLogoBase = true;
        }
    }

    void Start()
    {
        Time.timeScale = 1f;
        ShowMain();
        AudioManager.PlayMusic("music_menu");
    }

    void Update()
    {
        if (!hasLogoBase || logoRect == null) return;
        float yOff = Mathf.Sin(Time.unscaledTime * logoBobSpeed) * logoBobAmplitude;
        logoRect.anchoredPosition = logoBasePos + new Vector2(0f, yOff);
    }

    public void ShowMain()
    {
        if (mainPanel != null) mainPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.Hide();
        if (btnAllRelics != null) btnAllRelics.SetActive(GameLaunchConfig.IsNewGamePlusUnlocked);
        if (storyReplayBar != null) storyReplayBar.SetActive(true);
        if (btnReplayEnding != null) btnReplayEnding.SetActive(GameLaunchConfig.IsNewGamePlusUnlocked);
    }

    public void ShowLevelSelect()
    {
        OpenLevelSelect(false);
    }

    public void ShowLevelSelectAllRelics()
    {
        OpenLevelSelect(true);
    }

    void OpenLevelSelect(bool defaultNgPlus)
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (storyReplayBar != null) storyReplayBar.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.Show(defaultNgPlus);
    }

    public void ShowSettings()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (storyReplayBar != null) storyReplayBar.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.Hide();
    }

    public void ShowCredits()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(true);
        if (storyReplayBar != null) storyReplayBar.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.Hide();
    }
}
