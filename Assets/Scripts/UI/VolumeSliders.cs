using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Đồng bộ 2 thanh trượt Nhạc nền / Hiệu ứng với AudioManager & PlayerPrefs kèm nhãn %,
/// phát âm nghe thử chỉ khi thả chuột trên thanh Hiệu ứng.
/// </summary>
public class VolumeSliders : MonoBehaviour
{
    public Slider musicSlider;
    public Slider sfxSlider;
    public TMP_Text musicPercentText;
    public TMP_Text sfxPercentText;

    void Awake()
    {
        if (sfxSlider != null)
            AttachSfxReleasePreview(sfxSlider.gameObject);
    }

    void OnEnable()
    {
        float musicVal = PlayerPrefs.GetFloat("vol_music", 0.7f);
        float sfxVal = PlayerPrefs.GetFloat("vol_sfx", 0.8f);

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(musicVal);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(sfxVal);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        }

        UpdateLabels(musicVal, sfxVal);
    }

    void OnDisable()
    {
        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    void OnMusicChanged(float v)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.SetMusicVolume(v);
        else
            PlayerPrefs.SetFloat("vol_music", Mathf.Clamp01(v));

        if (musicPercentText != null)
            musicPercentText.text = $"Nhạc nền: {Mathf.RoundToInt(Mathf.Clamp01(v) * 100f)}%";
    }

    void OnSfxChanged(float v)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.SetSfxVolume(v);
        else
            PlayerPrefs.SetFloat("vol_sfx", Mathf.Clamp01(v));

        if (sfxPercentText != null)
            sfxPercentText.text = $"Hiệu ứng: {Mathf.RoundToInt(Mathf.Clamp01(v) * 100f)}%";
    }

    void UpdateLabels(float musicVal, float sfxVal)
    {
        if (musicPercentText != null)
            musicPercentText.text = $"Nhạc nền: {Mathf.RoundToInt(Mathf.Clamp01(musicVal) * 100f)}%";
        if (sfxPercentText != null)
            sfxPercentText.text = $"Hiệu ứng: {Mathf.RoundToInt(Mathf.Clamp01(sfxVal) * 100f)}%";
    }

    static void AttachSfxReleasePreview(GameObject target)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = target.AddComponent<EventTrigger>();

        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        entry.callback.AddListener(_ => AudioManager.Play("ui_click"));
        trigger.triggers.Add(entry);
    }
}

