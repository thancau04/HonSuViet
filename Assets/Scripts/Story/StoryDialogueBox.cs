using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Hộp thoại Đông Sơn dùng chung cho IntroStory và EndingPhongChau:
/// Typewriter bằng unscaledDeltaTime, hỗ trợ Space/Enter/Click (1: hiện hết câu, 2: qua câu) kèm đệm 0.25s.
/// </summary>
public class StoryDialogueBox : MonoBehaviour
{
    public GameObject root;
    public TMP_Text speakerText;
    public TMP_Text bodyText;
    public TMP_Text hintText;
    public Button advanceClickArea;
    public float charsPerSecond = 48f;
    public float advanceDebounceSeconds = 0.25f;

    public bool IsShowing { get; private set; }
    public bool IsTyping { get; private set; }

    string fullText = "";
    float charProgress;
    float inputBlockedUntil = -10f;
    Action onLineCompleted;

    void Awake()
    {
        if (advanceClickArea != null)
        {
            advanceClickArea.onClick.RemoveListener(HandleClick);
            advanceClickArea.onClick.AddListener(HandleClick);
        }
        Hide();
    }

    void OnDestroy()
    {
        if (advanceClickArea != null)
            advanceClickArea.onClick.RemoveListener(HandleClick);
    }

    void Update()
    {
        if (!IsShowing) return;

        if (IsTyping)
        {
            charProgress += Mathf.Max(1f, charsPerSecond) * Time.unscaledDeltaTime;
            int visible = Mathf.Clamp(Mathf.FloorToInt(charProgress), 0, fullText.Length);
            if (bodyText != null)
                bodyText.text = fullText.Substring(0, visible);

            if (visible >= fullText.Length)
                IsTyping = false;
        }

        if (Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame ||
             Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            TryAdvance();
        }
    }

    public void ShowLine(string speaker, string text, Action onComplete)
    {
        fullText = text ?? "";
        onLineCompleted = onComplete;
        charProgress = 0f;
        IsShowing = true;
        IsTyping = fullText.Length > 0;
        inputBlockedUntil = Time.unscaledTime + advanceDebounceSeconds;

        if (speakerText != null)
            speakerText.text = speaker ?? "";
        if (bodyText != null)
            bodyText.text = "";
        if (hintText != null)
            hintText.text = "Space / Click: Tiếp tục";
        if (root != null)
            root.SetActive(true);
    }

    void HandleClick() => TryAdvance();

    public bool TryAdvance()
    {
        if (ScreenFader.Instance != null && ScreenFader.Instance.IsTransitioning)
            return false;
        if (!IsShowing || Time.unscaledTime < inputBlockedUntil)
            return false;

        inputBlockedUntil = Time.unscaledTime + advanceDebounceSeconds;

        if (IsTyping)
        {
            IsTyping = false;
            if (bodyText != null)
                bodyText.text = fullText;
            return true;
        }

        Action cb = onLineCompleted;
        Hide();
        cb?.Invoke();
        return true;
    }

    public void Hide()
    {
        IsShowing = false;
        IsTyping = false;
        onLineCompleted = null;
        if (root != null)
            root.SetActive(false);
    }
}
