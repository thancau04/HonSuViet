using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Điều phối chuyển Scene an toàn: luôn khôi phục trạng thái Pause và Time.timeScale = 1 trước khi nạp scene,
/// hỗ trợ chọn màn bắt đầu, chơi lại đúng màn hiện tại, chơi lại từ Màn 1 và đi qua StoryFlowController.
/// </summary>
public class SceneFlow : MonoBehaviour
{
    public string menuScene = "MainMenu";
    public string gameScene = "Game";
    public StoryFlowController storyFlow;

    public void LoadMenu() => Go(menuScene);

    public void LoadGame() => LoadGameAtLevel(0, false);

    public void LoadGameAllRelics() => LoadGameAtLevel(0, true);

    public void StartGameMode(bool ngPlus) => LoadGameAtLevel(0, ngPlus);

    public void LoadGameAtLevel(int levelIndex, bool ngPlus)
    {
        int clamped = Mathf.Clamp(levelIndex, 0, 2);
        GameLaunchConfig.StartLevelIndex = clamped;
        GameLaunchConfig.UseLaunchLevel = true;
        GameLaunchConfig.StartWithAllRelics = ngPlus;
        GameLaunchConfig.IsRetryLaunch = false;

        StoryFlowController ctrl = storyFlow != null ? storyFlow : StoryFlowController.Instance;
        if (ctrl != null)
            ctrl.StartGameWithHook(ngPlus, clamped, false, () => Go(gameScene));
        else
            Go(gameScene);
    }

    public void RestartCurrentLevel()
    {
        int cur = LevelManager.Instance != null
            ? LevelManager.Instance.CurrentLevelIndex
            : GameLaunchConfig.StartLevelIndex;
        GameLaunchConfig.StartLevelIndex = Mathf.Clamp(cur, 0, 2);
        GameLaunchConfig.UseLaunchLevel = true;
        GameLaunchConfig.IsRetryLaunch = true;
        Go(SceneManager.GetActiveScene().name);
    }

    public void RestartFromLevel1()
    {
        GameLaunchConfig.StartLevelIndex = 0;
        GameLaunchConfig.UseLaunchLevel = true;
        GameLaunchConfig.IsRetryLaunch = true;
        Go(SceneManager.GetActiveScene().name);
    }

    public void RestartScene() => RestartCurrentLevel();

    public void ReplayIntroStory()
    {
        StoryFlowController ctrl = storyFlow != null ? storyFlow : StoryFlowController.Instance;
        if (ctrl != null)
        {
            ctrl.ReplayIntro();
        }
        else
        {
            GameLaunchConfig.CurrentStoryMode = StoryReplayMode.ReplayFromMenu;
            ResetTimeState();
            ScreenFader.TransitionToScene("IntroStory");
        }
    }

    public void ReplayEndingStory()
    {
        StoryFlowController ctrl = storyFlow != null ? storyFlow : StoryFlowController.Instance;
        if (ctrl != null)
        {
            ctrl.ReplayEnding();
        }
        else
        {
            GameLaunchConfig.CurrentStoryMode = StoryReplayMode.ReplayFromMenu;
            ResetTimeState();
            ScreenFader.TransitionToScene("EndingPhongChau");
        }
    }

    public void Quit()
    {
        ResetTimeState();
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    void Go(string sceneName)
    {
        ResetTimeState();
        SceneManager.LoadScene(sceneName);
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
