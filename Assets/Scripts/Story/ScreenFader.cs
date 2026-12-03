using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Lớp phủ màn hình đen chuyển cảnh mượt (unscaledDeltaTime), tự hủy bản trùng
/// và luôn trả blocksRaycasts = false sau khi hoàn tất fade-in.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance { get; private set; }

    Canvas faderCanvas;
    CanvasGroup canvasGroup;

    public bool IsTransitioning { get; private set; }
    public bool BlocksRaycasts => canvasGroup != null && canvasGroup.blocksRaycasts;

    public static ScreenFader EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject go = new GameObject("ScreenFader");
        ScreenFader fader = go.AddComponent<ScreenFader>();
        return fader;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void BuildOverlay()
    {
        faderCanvas = GetComponent<Canvas>();
        if (faderCanvas == null) faderCanvas = gameObject.AddComponent<Canvas>();
        faderCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        faderCanvas.sortingOrder = 100;

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        Transform existing = transform.Find("BlackVeil");
        if (existing == null)
        {
            GameObject veil = new GameObject("BlackVeil", typeof(RectTransform), typeof(Image));
            veil.transform.SetParent(transform, false);
            RectTransform rt = veil.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = veil.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = true;
        }
    }

    public static void TransitionToScene(string sceneName, float fadeDuration = 0.45f)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        ScreenFader fader = EnsureInstance();
        fader.BeginTransition(sceneName, fadeDuration);
    }

    public void BeginTransition(string sceneName, float fadeDuration = 0.45f)
    {
        if (IsTransitioning) return;
        StartCoroutine(TransitionRoutine(sceneName, Mathf.Max(0.05f, fadeDuration)));
    }

    IEnumerator TransitionRoutine(string sceneName, float fadeDuration)
    {
        IsTransitioning = true;
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.alpha = 0f;
        }

        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Clamp01(t / fadeDuration);
            yield return null;
        }

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        if (PauseMenu.Instance != null)
            PauseMenu.Instance.ForceClose();
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(false);
        Time.timeScale = 1f;

        SceneManager.LoadScene(sceneName);
        yield return null;

        Time.timeScale = 1f;

        t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            if (canvasGroup != null)
                canvasGroup.alpha = 1f - Mathf.Clamp01(t / fadeDuration);
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
        IsTransitioning = false;
    }
}

