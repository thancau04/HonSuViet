using UnityEngine;

public enum StoryReplayMode
{
    NormalPlay = 0,
    ReplayFromMenu = 1
}

/// <summary>
/// Cấu hình chế độ khởi chạy lượt chơi (Màn bắt đầu, Toàn Sính Lễ / New Game+),
/// đồng thời lưu tiến độ mở khóa màn, thông số kết thúc lượt chơi và cờ phá đảo lần đầu qua PlayerPrefs.
/// </summary>
public static class GameLaunchConfig
{
    public const string CompletedOnceKey = "hsv_completed_once";
    public const string UnlockedLevelKey = "hsv_unlocked_level";

    public static bool StartWithAllRelics { get; set; }
    public static int StartLevelIndex { get; set; } = 0;
    public static bool UseLaunchLevel { get; set; } = false;
    public static bool IsRetryLaunch { get; set; } = false;

    public static float LastRunClearSeconds { get; set; } = 0f;
    public static bool LastRunHasAllRelics { get; set; } = false;
    public static StoryReplayMode CurrentStoryMode { get; set; } = StoryReplayMode.NormalPlay;

    public static bool IsNewGamePlusUnlocked => PlayerPrefs.GetInt(CompletedOnceKey, 0) == 1;

    public static int HighestUnlockedLevel => Mathf.Clamp(PlayerPrefs.GetInt(UnlockedLevelKey, 0), 0, 2);

    public static bool IsLevelUnlocked(int levelIndex) => levelIndex <= HighestUnlockedLevel;

    public static void UnlockLevel(int levelIndex)
    {
        int clamped = Mathf.Clamp(levelIndex, 0, 2);
        if (clamped > HighestUnlockedLevel)
        {
            PlayerPrefs.SetInt(UnlockedLevelKey, clamped);
            PlayerPrefs.Save();
        }
    }

    public static void MarkCompletedOnce()
    {
        PlayerPrefs.SetInt(CompletedOnceKey, 1);
        PlayerPrefs.Save();
    }
}
