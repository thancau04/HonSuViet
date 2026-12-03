using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Điều khiển cảnh Mở Đầu tranh cuộn (3 StorySlideData): hiệu ứng Ken Burns, crossfade 0.45s,
/// chấm tiến độ 1/3..3/3, BGM/SFX an toàn và nút Bỏ qua [Esc].
/// </summary>
public class IntroStoryController : MonoBehaviour
{
    public StoryFlowConfig config;
    public Image currentSlideImage;
    public Image fadeSlideImage;
    public StoryDialogueBox dialogueBox;
    public Image[] progressDots;
    public Button skipButton;
    public TMP_Text titleText;
    public float crossfadeDuration = 0.45f;
    public float kenBurnsScaleEnd = 1.06f;
    public float kenBurnsDuration = 9.0f;

    public int CurrentSlideIndex { get; private set; }
    public bool IsFinished { get; private set; }

    float slideTimer;
    Vector2 panDirection = new Vector2(18f, -8f);
    Coroutine crossfadeCo;

    void Awake()
    {
        Time.timeScale = 1f;
        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(Skip);
            skipButton.onClick.AddListener(Skip);
        }
    }

    void Start()
    {
        Time.timeScale = 1f;
        AudioManager.PlayMusic("music_menu");
        if (fadeSlideImage != null)
        {
            Color c = fadeSlideImage.color;
            c.a = 0f;
            fadeSlideImage.color = c;
            fadeSlideImage.enabled = false;
        }

        if (config == null || config.introSlides == null || config.introSlides.Length == 0)
        {
            FinishIntro();
            return;
        }

        ShowSlide(0, instant: true);
    }

    void OnDestroy()
    {
        if (skipButton != null)
            skipButton.onClick.RemoveListener(Skip);
    }

    void Update()
    {
        if (IsFinished) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Skip();
            return;
        }

        if (currentSlideImage != null)
        {
            slideTimer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(slideTimer / Mathf.Max(1f, kenBurnsDuration));
            float s = Mathf.Lerp(1.0f, kenBurnsScaleEnd, p);
            currentSlideImage.rectTransform.localScale = new Vector3(s, s, 1f);
            currentSlideImage.rectTransform.anchoredPosition = Vector2.Lerp(Vector2.zero, panDirection, p);
        }
    }

    void ShowSlide(int index, bool instant)
    {
        if (config == null || config.introSlides == null || index < 0 || index >= config.introSlides.Length)
        {
            FinishIntro();
            return;
        }

        CurrentSlideIndex = index;
        StorySlideData slide = config.introSlides[index];
        slideTimer = 0f;
        panDirection = new Vector2((index % 2 == 0 ? 1f : -1f) * 18f, -8f);

        if (titleText != null)
            titleText.text = $"HỒI KÝ LẠC HỒNG  ({index + 1}/{config.introSlides.Length})";

        UpdateDots(index);

        if (slide != null)
        {
            if (!string.IsNullOrEmpty(slide.bgmId))
                AudioManager.PlayMusic(slide.bgmId);
            if (!string.IsNullOrEmpty(slide.sfxId))
                AudioManager.Play(slide.sfxId);

            if (currentSlideImage != null)
            {
                if (!instant && fadeSlideImage != null && currentSlideImage.sprite != null)
                {
                    fadeSlideImage.sprite = currentSlideImage.sprite;
                    fadeSlideImage.rectTransform.localScale = currentSlideImage.rectTransform.localScale;
                    fadeSlideImage.rectTransform.anchoredPosition = currentSlideImage.rectTransform.anchoredPosition;
                    fadeSlideImage.color = Color.white;
                    fadeSlideImage.enabled = true;
                    if (crossfadeCo != null) StopCoroutine(crossfadeCo);
                    crossfadeCo = StartCoroutine(CrossfadeRoutine());
                }

                currentSlideImage.sprite = slide.illustration;
                currentSlideImage.rectTransform.localScale = Vector3.one;
                currentSlideImage.rectTransform.anchoredPosition = Vector2.zero;
            }

            if (dialogueBox != null)
                dialogueBox.ShowLine(slide.speakerName, slide.dialogueText, OnCurrentSlideDialogueFinished);
        }
        else
        {
            OnCurrentSlideDialogueFinished();
        }
    }

    void OnCurrentSlideDialogueFinished()
    {
        if (IsFinished) return;
        int next = CurrentSlideIndex + 1;
        if (config != null && config.introSlides != null && next < config.introSlides.Length)
            ShowSlide(next, instant: false);
        else
            FinishIntro();
    }

    IEnumerator CrossfadeRoutine()
    {
        float dur = Mathf.Max(0.05f, crossfadeDuration);
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            if (fadeSlideImage != null)
            {
                Color c = fadeSlideImage.color;
                c.a = 1f - Mathf.Clamp01(t / dur);
                fadeSlideImage.color = c;
            }
            yield return null;
        }
        if (fadeSlideImage != null)
            fadeSlideImage.enabled = false;
        crossfadeCo = null;
    }

    void UpdateDots(int activeIndex)
    {
        if (progressDots == null) return;
        for (int i = 0; i < progressDots.Length; i++)
        {
            if (progressDots[i] == null) continue;
            bool isActive = i == activeIndex;
            progressDots[i].color = isActive
                ? new Color(1f, 0.84f, 0.28f, 1f)
                : new Color(0.55f, 0.50f, 0.42f, 0.45f);
            progressDots[i].rectTransform.localScale = isActive ? Vector3.one * 1.25f : Vector3.one;
        }
    }

    public void Skip()
    {
        if (IsFinished) return;
        AudioManager.Play("ui_click");
        if (dialogueBox != null) dialogueBox.Hide();
        FinishIntro();
    }

    void FinishIntro()
    {
        if (IsFinished) return;
        IsFinished = true;
        if (dialogueBox != null) dialogueBox.Hide();

        string nextScene = GameLaunchConfig.CurrentStoryMode == StoryReplayMode.ReplayFromMenu
            ? "MainMenu"
            : "Game";
        ScreenFader.TransitionToScene(nextScene);
    }
}

