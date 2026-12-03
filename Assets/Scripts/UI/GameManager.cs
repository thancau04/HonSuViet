using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Quản lý kết thúc lượt chơi (Thắng khi hạ Boss Thủy Tinh / Thua khi Sơn Tinh tử trận),
/// nối StoryFlowController khi hoàn thành và hiển thị huy hiệu 3 Sính Lễ + nút Toàn Sính Lễ (NG+).
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public GameObject winPanel;
    public TMP_Text winTimeText;
    public TMP_Text winSubtitleText;
    public GameObject winRelicShowcase;
    public Image[] winRelicIcons;
    public GameObject winBtnAllRelics;
    public GameObject losePanel;
    public GameObject loseBtnRespawnCheckpoint;
    public TMP_Text loseRestartButtonLabel;
    public StoryFlowController storyFlow;
    public float loseDelay = 1.2f;
    public float winDelay = 2.0f;

    public bool HasEnded { get; private set; }

    Health playerHealth;
    float runStartTime;
    bool subscribedPlayer;
    bool subscribedLevel;
    Coroutine loseCo;

    void Awake()
    {
        Instance = this;
        HasEnded = false;
        ResetPauseState();

        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
    }

    void Start()
    {
        runStartTime = Time.unscaledTime;
        TrySubscribe();
    }

    void OnEnable()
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
        if (Instance == this)
            Instance = null;
    }

    void TrySubscribe()
    {
        if (!subscribedPlayer)
        {
            if (playerHealth == null)
            {
                Transform p = LevelManager.Instance != null ? LevelManager.Instance.player : null;
                if (p == null)
                {
                    GameObject go = GameObject.FindGameObjectWithTag("Player");
                    if (go != null) p = go.transform;
                }
                if (p != null) playerHealth = p.GetComponent<Health>();
            }

            if (playerHealth != null)
            {
                playerHealth.OnDeath += HandlePlayerDeath;
                subscribedPlayer = true;
            }
        }

        if (!subscribedLevel && LevelManager.Instance != null)
        {
            LevelManager.Instance.BossDefeated += HandleBossDefeated;
            subscribedLevel = true;
        }
    }

    void Unsubscribe()
    {
        if (subscribedPlayer && playerHealth != null)
            playerHealth.OnDeath -= HandlePlayerDeath;
        if (subscribedLevel && LevelManager.Instance != null)
            LevelManager.Instance.BossDefeated -= HandleBossDefeated;
        subscribedPlayer = false;
        subscribedLevel = false;
    }

    void HandlePlayerDeath()
    {
        if (HasEnded) return;
        HasEnded = true;
        if (PauseMenu.Instance != null) PauseMenu.Instance.ForceClose();
        if (RelicUnlockModal.Instance != null) RelicUnlockModal.Instance.Close();
        AudioManager.PlayMusic("");
        AudioManager.Play("lose");
        loseCo = StartCoroutine(ShowLoseRoutine());
    }

    public void TriggerWinForTest() => HandleBossDefeated();

    void HandleBossDefeated()
    {
        if (HasEnded) return;
        HasEnded = true;
        GameLaunchConfig.MarkCompletedOnce();
        if (PauseMenu.Instance != null) PauseMenu.Instance.ForceClose();
        AudioManager.PlayMusic("");
        AudioManager.Play("win");
        float elapsed = Mathf.Max(0f, Time.unscaledTime - runStartTime);
        StartCoroutine(FinishWinRoutine(elapsed));
    }

    IEnumerator ShowLoseRoutine()
    {
        yield return new WaitForSecondsRealtime(loseDelay);
        if (PauseMenu.Instance != null) PauseMenu.Instance.ForceClose();
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.panel != null)
            UpgradeManager.Instance.panel.Hide();
        if (RelicUnlockModal.Instance != null) RelicUnlockModal.Instance.Close();
        SetPaused(true);
        bool hasCheckpoint = LevelManager.Instance != null && LevelManager.Instance.HasCheckpoint;
        if (loseBtnRespawnCheckpoint != null)
            loseBtnRespawnCheckpoint.SetActive(hasCheckpoint);
        if (loseRestartButtonLabel != null)
        {
            int lvNum = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelIndex + 1 : 1;
            loseRestartButtonLabel.text = hasCheckpoint ? "CHƠI LẠI TỪ ĐẦU" : $"Chơi lại Màn {lvNum}";
        }
        if (losePanel != null) losePanel.SetActive(true);
        loseCo = null;
    }

    public void RespawnAtCheckpoint()
    {
        if (LevelManager.Instance == null || !LevelManager.Instance.HasCheckpoint)
        {
            Restart();
            return;
        }

        if (loseCo != null)
        {
            StopCoroutine(loseCo);
            loseCo = null;
        }

        HasEnded = false;
        if (losePanel != null) losePanel.SetActive(false);
        ResetPauseState();

        if (CameraController.Instance != null)
            CameraController.Instance.Unlock();

        MovingPlatform[] platforms = FindObjectsByType<MovingPlatform>();
        for (int i = 0; i < platforms.Length; i++)
        {
            if (platforms[i] != null)
                platforms[i].ClearRider();
        }

        Transform pTf = LevelManager.Instance.player;
        if (pTf == null)
        {
            GameObject pGo = GameObject.FindGameObjectWithTag("Player");
            if (pGo == null) pGo = GameObject.Find("SonTinh");
            if (pGo != null) pTf = pGo.transform;
        }

        if (pTf != null)
        {
            pTf.position = LevelManager.Instance.ActiveCheckpointPos + new Vector3(0f, 0.4f, 0f);
            Physics2D.SyncTransforms();

            PlayerController pc = pTf.GetComponent<PlayerController>();
            if (pc != null) pc.ResetAfterRespawn();

            Health h = pTf.GetComponent<Health>();
            if (h != null) h.ResetHealth();

            PlayerModifiers mods = pTf.GetComponent<PlayerModifiers>();
            if (mods != null) mods.ClearTemporaryBuffs();

            PlayerStatusTracker tracker = pTf.GetComponent<PlayerStatusTracker>();
            if (tracker != null)
            {
                tracker.ClearAll(true);
                tracker.SyncEnergyFull();
            }
        }

        if (CameraController.Instance != null)
            CameraController.Instance.SnapToTarget();

        DestroyActiveProjectiles();

        if (LevelManager.Instance.CurrentLevel != null)
        {
            EncounterZone[] zones = LevelManager.Instance.CurrentLevel.GetComponentsInChildren<EncounterZone>(true);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null)
                    zones[i].ResetForRespawn();
            }

            MonoBehaviour[] behaviours = LevelManager.Instance.CurrentLevel.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IRespawnResettable resettable)
                    resettable.ResetForRespawn();
            }
        }

        AudioManager.PlayMusic("music_level");
    }

    static void DestroyActiveProjectiles()
    {
        WaterShot[] waterShots = FindObjectsByType<WaterShot>();
        for (int i = 0; i < waterShots.Length; i++)
        {
            if (waterShots[i] != null) Destroy(waterShots[i].gameObject);
        }

        WaveShot[] waveShots = FindObjectsByType<WaveShot>();
        for (int i = 0; i < waveShots.Length; i++)
        {
            if (waveShots[i] != null) Destroy(waveShots[i].gameObject);
        }

        CrabWave[] crabWaves = FindObjectsByType<CrabWave>();
        for (int i = 0; i < crabWaves.Length; i++)
        {
            if (crabWaves[i] != null) Destroy(crabWaves[i].gameObject);
        }

        WaterSpawnVortex[] vortices = FindObjectsByType<WaterSpawnVortex>();
        for (int i = 0; i < vortices.Length; i++)
        {
            if (vortices[i] != null) Destroy(vortices[i].gameObject);
        }
    }

    IEnumerator FinishWinRoutine(float clearSeconds)
    {
        yield return new WaitForSecondsRealtime(winDelay);
        if (PauseMenu.Instance != null) PauseMenu.Instance.ForceClose();
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.panel != null)
            UpgradeManager.Instance.panel.Hide();
        if (RelicUnlockModal.Instance != null) RelicUnlockModal.Instance.Close();

        bool hasAll = RelicProgressManager.Instance != null && RelicProgressManager.Instance.HasAllRelics;
        GameLaunchConfig.LastRunClearSeconds = clearSeconds;
        GameLaunchConfig.LastRunHasAllRelics = hasAll;
        ResetPauseState();

        StoryFlowController ctrl = storyFlow != null ? storyFlow : StoryFlowController.Instance;
        if (ctrl != null)
            ctrl.TryPlayEnding(hasAll, () => ShowWinPanelNow(clearSeconds, hasAll));
        else
            ShowWinPanelNow(clearSeconds, hasAll);
    }

    void ShowWinPanelNow(float clearSeconds, bool hasAllRelics)
    {
        SetPaused(true);
        if (winTimeText != null)
        {
            int totalSec = Mathf.FloorToInt(clearSeconds);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            winTimeText.text = $"Thời gian hoàn thành: {mins:00}:{secs:00}";
        }

        if (winSubtitleText != null)
        {
            winSubtitleText.text = hasAllRelics
                ? "Đủ Tam Sính Lễ — Sẵn sàng tiến cung Vua Hùng!"
                : "Thủy Tinh đã bị đánh bại!";
        }

        if (winRelicShowcase != null)
            winRelicShowcase.SetActive(true);

        if (winRelicIcons != null)
        {
            RelicProgressManager mgr = RelicProgressManager.Instance;
            for (int i = 0; i < winRelicIcons.Length; i++)
            {
                if (winRelicIcons[i] == null) continue;
                bool unlocked = mgr != null && mgr.IsUnlocked((RelicId)i);
                SummonSkillData data = mgr != null ? mgr.GetData((RelicId)i) : null;
                if (data != null && data.icon != null)
                    winRelicIcons[i].sprite = data.icon;
                winRelicIcons[i].color = unlocked ? Color.white : new Color(0.2f, 0.2f, 0.2f, 0.45f);
            }
        }

        if (winBtnAllRelics != null)
            winBtnAllRelics.SetActive(true);

        if (winPanel != null)
            winPanel.SetActive(true);
    }

    public void PlayAllRelics()
    {
        GameLaunchConfig.StartWithAllRelics = true;
        GameLaunchConfig.StartLevelIndex = 0;
        GameLaunchConfig.UseLaunchLevel = true;
        GameLaunchConfig.IsRetryLaunch = false;
        Restart();
    }

    public void Restart()
    {
        ResetPauseState();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
        ResetPauseState();
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    static void SetPaused(bool paused)
    {
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(paused);
        else
            Time.timeScale = paused ? 0f : 1f;
    }

    static void ResetPauseState()
    {
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(false);
        Time.timeScale = 1f;
    }
}
