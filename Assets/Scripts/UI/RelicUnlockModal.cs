using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Bảng vinh danh khi thu thập một Sính Lễ: hiển thị icon, truyền thuyết ngắn, kỹ năng + phím bấm và phước lành thụ động.
/// Tạm dừng an toàn qua FeedbackManager và khóa đóng tối thiểu 0.35s để tránh bấm nhầm.
/// </summary>
public class RelicUnlockModal : MonoBehaviour
{
    public static RelicUnlockModal Instance { get; private set; }
    public static bool IsAnyOpen => Instance != null && Instance.IsOpen;

    public GameObject root;
    public TMP_Text headerText;
    public Image iconImage;
    public TMP_Text relicNameText;
    public TMP_Text loreText;
    public TMP_Text skillDescText;
    public TMP_Text passiveDescText;
    public Button continueButton;
    public TMP_Text buttonLabel;
    public float minOpenDuration = 0.35f;

    public bool IsOpen { get; private set; }

    float openTimer;

    void Awake()
    {
        Instance = this;
        IsOpen = false;
        if (root != null)
            root.SetActive(false);
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(HandleContinueClick);
            continueButton.onClick.AddListener(HandleContinueClick);
        }
    }

    void OnDestroy()
    {
        if (continueButton != null)
            continueButton.onClick.RemoveListener(HandleContinueClick);
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (!IsOpen) return;

        openTimer += Time.unscaledDeltaTime;
        if (openTimer < minOpenDuration) return;

        if (Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame ||
             Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            Close();
        }
    }

    public void Show(SummonSkillData data, int unlockedCount, int totalCount)
    {
        if (PauseMenu.Instance != null)
            PauseMenu.Instance.ForceClose();

        IsOpen = true;
        openTimer = 0f;

        if (headerText != null)
            headerText.text = $"THU THẬP SÍNH LỄ ({unlockedCount}/{totalCount})";

        if (data != null)
        {
            if (iconImage != null)
            {
                iconImage.sprite = data.icon;
                iconImage.enabled = data.icon != null;
            }
            if (relicNameText != null)
                relicNameText.text = data.relicName;
            if (loreText != null)
                loreText.text = data.loreText;
            if (skillDescText != null)
            {
                string keyHint = GetKeyHint(data.id);
                skillDescText.text = $"Kỹ năng ({keyHint}): {data.skillName}\n{data.skillDescription}";
            }
            if (passiveDescText != null)
                passiveDescText.text = $"Phước lành: {data.passiveDescription}";
        }

        if (buttonLabel != null)
            buttonLabel.text = "Tiếp tục [Space / Enter]";

        if (root != null)
            root.SetActive(true);

        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(true);
        else
            Time.timeScale = 0f;
    }

    void HandleContinueClick()
    {
        if (!IsOpen || openTimer < minOpenDuration) return;
        Close();
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        if (root != null)
            root.SetActive(false);

        AudioManager.Play("ui_click");

        Transform p = LevelManager.Instance != null ? LevelManager.Instance.player : null;
        if (p == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go == null) go = GameObject.Find("SonTinh");
            if (go != null) p = go.transform;
        }
        if (p != null)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null) pc.SuppressJump(0.15f);
            PlayerSummon ps = p.GetComponent<PlayerSummon>();
            if (ps != null) ps.SuppressInput(0.15f);
        }

        bool keepPaused =
            (UpgradeManager.Instance != null && UpgradeManager.Instance.IsOpen) ||
            (GameManager.Instance != null && GameManager.Instance.HasEnded);

        if (!keepPaused)
        {
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.SetPaused(false);
            else
                Time.timeScale = 1f;
        }
    }

    static string GetKeyHint(RelicId id)
    {
        switch (id)
        {
            case RelicId.VoiChinNga: return "Phím 1 (E/L)";
            case RelicId.GaChinCua: return "Phím 2 (Q/U)";
            case RelicId.NguaChinHongMao: return "Phím 3 (R/I)";
            default: return "Phím 1";
        }
    }
}

