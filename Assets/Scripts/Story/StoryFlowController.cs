using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Điều phối hook cốt truyện Mở Đầu / Kết Thúc giữa MainMenu, Game và các cảnh Story (IntroStory, EndingPhongChau).
/// </summary>
public class StoryFlowController : MonoBehaviour
{
    public static StoryFlowController Instance { get; private set; }
    public static string PendingNextScene { get; private set; }

    public StoryFlowConfig config;

    public bool IntroTriggered { get; private set; }
    public bool EndingTriggered { get; private set; }

    void Awake()
    {
        Instance = this;
        IntroTriggered = false;
        EndingTriggered = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void StartGameWithHook(bool ngPlus, Action loadGameSceneAction)
    {
        StartGameWithHook(ngPlus, 0, false, loadGameSceneAction);
    }

    public void StartGameWithHook(bool ngPlus, int startLevelIndex, bool isRetry, Action loadGameSceneAction)
    {
        int clampedLevel = Mathf.Clamp(startLevelIndex, 0, 2);
        GameLaunchConfig.StartWithAllRelics = ngPlus;
        GameLaunchConfig.StartLevelIndex = clampedLevel;
        GameLaunchConfig.UseLaunchLevel = true;
        GameLaunchConfig.IsRetryLaunch = isRetry;
        GameLaunchConfig.CurrentStoryMode = StoryReplayMode.NormalPlay;
        IntroTriggered = false;

        if (config != null && config.enableIntroStory && clampedLevel == 0 && !isRetry)
        {
            IntroTriggered = true;
            if (!string.IsNullOrEmpty(config.introSceneName))
            {
                PendingNextScene = "Game";
                ResetTimeState();
                ScreenFader.TransitionToScene(config.introSceneName);
                return;
            }
        }

        loadGameSceneAction?.Invoke();
    }

    public void TryPlayEnding(bool hasAllRelics, Action onFinished)
    {
        EndingTriggered = true;

        if (config != null && config.enableEndingStory && hasAllRelics && !string.IsNullOrEmpty(config.endingSceneName))
        {
            GameLaunchConfig.CurrentStoryMode = StoryReplayMode.NormalPlay;
            PendingNextScene = "";
            ResetTimeState();
            ScreenFader.TransitionToScene(config.endingSceneName);
            return;
        }

        onFinished?.Invoke();
    }

    public void ReplayIntro()
    {
        string target = (config != null && !string.IsNullOrEmpty(config.introSceneName)) ? config.introSceneName : "IntroStory";
        GameLaunchConfig.CurrentStoryMode = StoryReplayMode.ReplayFromMenu;
        ResetTimeState();
        ScreenFader.TransitionToScene(target);
    }

    public void ReplayEnding()
    {
        string target = (config != null && !string.IsNullOrEmpty(config.endingSceneName)) ? config.endingSceneName : "EndingPhongChau";
        GameLaunchConfig.CurrentStoryMode = StoryReplayMode.ReplayFromMenu;
        ResetTimeState();
        ScreenFader.TransitionToScene(target);
    }

    static void ResetTimeState()
    {
        if (PauseMenu.Instance != null)
            PauseMenu.Instance.ForceClose();
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(false);
        Time.timeScale = 1f;
    }
}
