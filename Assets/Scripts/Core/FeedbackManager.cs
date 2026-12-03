using System.Collections;
using UnityEngine;

public class FeedbackManager : MonoBehaviour
{
    public static FeedbackManager Instance { get; private set; }
    Coroutine hitStopCo;
    Coroutine slowMoCo;
    bool isPaused;
    bool isSlowMo;
    float activeSlowMoScale = 1f;

    public bool IsPaused => isPaused;
    public bool IsSlowMo => isSlowMo;

    void Awake()
    {
        Instance = this;
        isPaused = false;
        isSlowMo = false;
        activeSlowMoScale = 1f;
        Time.timeScale = 1f;
    }

    void OnDisable()
    {
        isPaused = false;
        isSlowMo = false;
        activeSlowMoScale = 1f;
        Time.timeScale = 1f;   // tránh kẹt timeScale = 0
    }

    /// <summary>Đặt trạng thái tạm dừng (Upgrade/Win/Lose) an toàn, không bị HitStop/SlowMo ghi đè.</summary>
    public void SetPaused(bool paused)
    {
        isPaused = paused;
        if (paused)
        {
            if (hitStopCo != null) { StopCoroutine(hitStopCo); hitStopCo = null; }
            if (slowMoCo != null) { StopCoroutine(slowMoCo); slowMoCo = null; }
            isSlowMo = false;
            activeSlowMoScale = 1f;
            Time.timeScale = 0f;
        }
        else
        {
            isSlowMo = false;
            activeSlowMoScale = 1f;
            Time.timeScale = 1f;
        }
    }

    public void HitStop(float duration = 0.05f)
    {
        if (isPaused || isSlowMo || hitStopCo != null) return;
        hitStopCo = StartCoroutine(HitStopRoutine(duration));
    }

    public void StartSlowMotion(float timeScale, float unscaledDuration)
    {
        if (isPaused) return;
        if (hitStopCo != null) { StopCoroutine(hitStopCo); hitStopCo = null; }
        if (slowMoCo != null) StopCoroutine(slowMoCo);
        slowMoCo = StartCoroutine(SlowMotionRoutine(Mathf.Clamp(timeScale, 0.05f, 1f), Mathf.Max(0.05f, unscaledDuration)));
    }

    IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = isPaused ? 0f : (isSlowMo ? activeSlowMoScale : 1f);
        hitStopCo = null;
    }

    IEnumerator SlowMotionRoutine(float scale, float unscaledDuration)
    {
        isSlowMo = true;
        activeSlowMoScale = scale;
        Time.timeScale = scale;

        float t = 0f;
        while (t < unscaledDuration)
        {
            if (!isPaused)
            {
                Time.timeScale = scale;
                t += Time.unscaledDeltaTime;
            }
            yield return null;
        }

        isSlowMo = false;
        activeSlowMoScale = 1f;
        slowMoCo = null;
        Time.timeScale = isPaused ? 0f : 1f;
    }

    public void Shake(float duration, float magnitude)
    {
        if (CameraController.Instance != null)
            CameraController.Instance.Shake(duration, magnitude);
    }
}
