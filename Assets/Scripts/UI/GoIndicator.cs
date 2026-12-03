using TMPro;
using UnityEngine;

/// <summary>
/// Biển chỉ hướng "TIẾN LÊN →" bật ở mép giữa-phải HUD khi vừa dọn xong zone thường.
/// Tự ẩn sau showDuration hoặc khi Sơn Tinh tiến sang phải > advanceDismissDistance.
/// </summary>
public class GoIndicator : MonoBehaviour
{
    public GameObject root;
    public CanvasGroup canvasGroup;
    public RectTransform arrowRect;
    public TMP_Text label;
    public float showDuration = 4.0f;
    public float advanceDismissDistance = 10f;

    Transform player;
    Vector2 baseAnchoredPos;
    float timer;
    float startPlayerX;
    bool showing;
    bool subscribed;

    public bool IsShowing => showing;

    void Awake()
    {
        if (root == null) root = gameObject;
        if (canvasGroup == null && root != null) canvasGroup = root.GetComponent<CanvasGroup>();
        if (arrowRect == null && root != null) arrowRect = root.GetComponent<RectTransform>();
        if (arrowRect != null) baseAnchoredPos = arrowRect.anchoredPosition;
        Hide();
    }

    void Start()
    {
        TrySubscribe();
    }

    void OnEnable()
    {
        TrySubscribe();
    }

    void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.ZoneCleared -= HandleZoneCleared;
            LevelManager.Instance.LevelLoaded -= HandleLevelLoaded;
        }
        subscribed = false;
    }

    void TrySubscribe()
    {
        if (subscribed || LevelManager.Instance == null) return;
        LevelManager.Instance.ZoneCleared += HandleZoneCleared;
        LevelManager.Instance.LevelLoaded += HandleLevelLoaded;
        subscribed = true;
    }

    void HandleLevelLoaded(int idx, int total) => Hide();

    void HandleZoneCleared(EncounterZone zone)
    {
        if (zone == null || zone.isBossArena) return;
        if (GameManager.Instance != null && GameManager.Instance.HasEnded) return;

        ResolvePlayer();
        startPlayerX = player != null ? player.position.x : 0f;
        timer = 0f;
        showing = true;
        if (root != null) root.SetActive(true);
        if (canvasGroup != null) canvasGroup.alpha = 1f;
    }

    void ResolvePlayer()
    {
        if (player != null) return;
        if (LevelManager.Instance != null && LevelManager.Instance.player != null)
        {
            player = LevelManager.Instance.player;
            return;
        }
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go != null) player = go.transform;
    }

    void Update()
    {
        if (!showing) return;

        if ((FeedbackManager.Instance != null && FeedbackManager.Instance.IsPaused) ||
            (UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) ||
            RelicUnlockModal.IsAnyOpen ||
            (GameManager.Instance != null && GameManager.Instance.HasEnded))
        {
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            return;
        }

        timer += Time.unscaledDeltaTime;
        if (timer >= showDuration || (player != null && player.position.x > startPlayerX + advanceDismissDistance))
        {
            Hide();
            return;
        }

        if (canvasGroup != null)
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 7f);
            float fade = timer > showDuration - 0.6f ? Mathf.Clamp01((showDuration - timer) / 0.6f) : 1f;
            canvasGroup.alpha = blink * fade;
        }

        if (arrowRect != null)
        {
            float bobX = Mathf.Sin(Time.unscaledTime * 8f) * 10f;
            arrowRect.anchoredPosition = baseAnchoredPos + new Vector2(bobX, 0f);
        }
    }

    public void Hide()
    {
        showing = false;
        if (arrowRect != null) arrowRect.anchoredPosition = baseAnchoredPos;
        if (root != null && root != gameObject) root.SetActive(false);
        else if (canvasGroup != null) canvasGroup.alpha = 0f;
    }
}
