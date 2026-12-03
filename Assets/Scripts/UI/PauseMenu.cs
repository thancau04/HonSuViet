using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menu tạm dừng trong scene Game (Esc hoặc nút góc trên phải),
/// quản lý pause tập trung qua FeedbackManager và tự khóa khi Upgrade/Win/Lose đang mở.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    public GameObject pausePanel;
    public GameObject hudPauseButton;
    public TMPro.TMP_Text pauseRestartButtonLabel;

    GameControls controls;

    bool IsBlockedByOtherUI =>
        (UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) ||
        RelicUnlockModal.IsAnyOpen ||
        (GameManager.Instance != null && GameManager.Instance.HasEnded);

    void Awake()
    {
        Instance = this;
        IsPaused = false;
        controls = new GameControls();
        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    void OnEnable()
    {
        if (controls == null) controls = new GameControls();
        controls.Player.Enable();
        controls.Player.Pause.performed += OnPausePressed;
    }

    void OnDisable()
    {
        if (controls != null)
        {
            controls.Player.Pause.performed -= OnPausePressed;
            controls.Player.Disable();
        }
    }

    void OnDestroy()
    {
        IsPaused = false;
        controls?.Dispose();
        controls = null;
        if (Instance == this)
            Instance = null;
    }

    void LateUpdate()
    {
        if (hudPauseButton == null) return;
        bool showBtn = !IsPaused && !IsBlockedByOtherUI;
        if (hudPauseButton.activeSelf != showBtn)
            hudPauseButton.SetActive(showBtn);
    }

    void OnPausePressed(InputAction.CallbackContext ctx)
    {
        if (IsPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (IsPaused || IsBlockedByOtherUI) return;
        if (FeedbackManager.Instance == null && Time.timeScale <= 0f) return;

        IsPaused = true;
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(true);
        else
            Time.timeScale = 0f;

        if (pauseRestartButtonLabel != null)
        {
            int lvNum = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelIndex + 1 : 1;
            pauseRestartButtonLabel.text = $"Chơi lại Màn {lvNum}";
        }
        if (pausePanel != null)
            pausePanel.SetActive(true);
        AudioManager.Play("ui_click");
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (!IsBlockedByOtherUI)
        {
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.SetPaused(false);
            else
                Time.timeScale = 1f;
        }
    }

    public void ForceClose()
    {
        IsPaused = false;
        if (pausePanel != null)
            pausePanel.SetActive(false);
    }
}

