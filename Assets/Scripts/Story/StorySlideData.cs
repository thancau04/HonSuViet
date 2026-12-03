using UnityEngine;

/// <summary>
/// Một khung hình / lời thoại trong cảnh mở đầu hoặc kết thúc cốt truyện.
/// </summary>
[CreateAssetMenu(menuName = "HonSuViet/Story Slide Data")]
public class StorySlideData : ScriptableObject
{
    public Sprite illustration;
    public string speakerName;
    [TextArea(2, 5)] public string dialogueText;
    public string bgmId;
    public string sfxId;
}

