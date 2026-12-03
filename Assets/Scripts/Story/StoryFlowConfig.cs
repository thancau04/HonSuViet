using UnityEngine;

/// <summary>
/// Cấu hình bật/tắt và dữ liệu cho Màn Mở Đầu (Vua Hùng kén rể) và Màn Kết Thúc (Trao 3 Sính Lễ).
/// </summary>
[CreateAssetMenu(menuName = "HonSuViet/Story Flow Config")]
public class StoryFlowConfig : ScriptableObject
{
    public bool enableIntroStory = false;
    public bool enableEndingStory = false;
    public string introSceneName;
    public string endingSceneName;
    public StorySlideData[] introSlides;
    public StorySlideData[] endingSlides;
}

