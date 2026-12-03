using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Điều phối màn kết thúc tương tác tại Điện Phong Châu (5 nhịp: Tiến điện -> Dâng 3 Sính Lễ -> Đón Mị Nương -> Về cổng Tản Viên / WinPanel + Skip).
/// </summary>
public class EndingPhongChauController : MonoBehaviour
{
    public enum EndingState
    {
        ApproachCourt = 0,
        OfferRelics = 1,
        EscortMiNuong = 2,
        ArrivalAndWin = 3,
        Completed = 4
    }

    [Header("Nhân vật & Camera")]
    public EndingPlayerWalk playerWalk;
    public MiNuongFollower miNuong;
    public Transform cameraTransform;
    public float cameraSmoothSpeed = 4.5f;
    public float courtFocusX = 0.5f;
    public float cameraMinX = -4.8f;
    public float cameraMaxX = 4.8f;

    [Header("Trưng bày 3 Sính Lễ")]
    public GameObject[] relicDisplays = new GameObject[3];
    public Transform gaBobVisual;

    [Header("Điểm Đích Bình Minh Tản Viên")]
    public GameObject dawnBeacon;

    [Header("UI Cốt truyện & WinPanel")]
    public StoryDialogueBox dialogueBox;
    public GameObject promptBox;
    public TMP_Text promptText;
    public Button skipButton;
    public GameObject winPanel;
    public TMP_Text winTimeText;
    public TMP_Text winSubtitleText;
    public Image[] winRelicIcons;
    public Button winBtnRestart;
    public Button winBtnAllRelics;
    public Button winBtnMenu;
    public Button winBtnQuit;

    public EndingState CurrentState { get; private set; }
    public int RelicsOffered { get; private set; }

    float offerBlockedUntil = -10f;
    float gaBaseY = 1.8f;
    bool hasGaBaseY;

    static readonly string[] OfferPrompts =
    {
        "[E / Space] Dâng Voi Chín Ngà (1/3)",
        "[E / Space] Dâng Gà Chín Cựa (2/3)",
        "[E / Space] Dâng Ngựa Chín Hồng Mao (3/3)"
    };

    static readonly string[] VuaHungLines =
    {
        "Voi Chín Ngà oai dũng phi thường! Quả là báu vật núi Tản Viên.",
        "Gà Chín Cựa cất tiếng vang trời, đẩy lùi tà khí sông nước!",
        "Tam Sính Lễ đã vẹn toàn! Quả nhân chính thức gả Mị Nương cho Sơn Tinh. Chúc hai con trăm năm hòa hợp!"
    };

    static readonly string[] OfferSfxIds =
    {
        "summon_roar",
        "summon_ga_crow",
        "summon_ngua_neigh"
    };

    void Awake()
    {
        Time.timeScale = 1f;
        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(Skip);
            skipButton.onClick.AddListener(Skip);
        }
        WireWinPanelButtons();
    }

    void Start()
    {
        Time.timeScale = 1f;
        AudioManager.PlayMusic("music_menu");

        if (winPanel != null) winPanel.SetActive(false);
        if (dawnBeacon != null) dawnBeacon.SetActive(false);
        if (relicDisplays != null)
        {
            for (int i = 0; i < relicDisplays.Length; i++)
            {
                if (relicDisplays[i] != null)
                    relicDisplays[i].SetActive(false);
            }
        }
        if (gaBobVisual != null)
        {
            gaBaseY = gaBobVisual.localPosition.y;
            hasGaBaseY = true;
        }

        if (playerWalk != null)
        {
            playerWalk.CanMove = true;
            playerWalk.SetBounds(-12.2f, 1.4f);
            playerWalk.SetFacing(1);
        }

        CurrentState = EndingState.ApproachCourt;
        RelicsOffered = 0;
        SetPrompt("A / D: Tiến vào Điện Phong Châu →");
    }

    void OnDestroy()
    {
        if (skipButton != null)
            skipButton.onClick.RemoveListener(Skip);
    }

    void Update()
    {
        UpdateCamera();
        UpdateGaBobbing();

        if (CurrentState == EndingState.Completed) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Skip();
            return;
        }

        switch (CurrentState)
        {
            case EndingState.ApproachCourt:
                if (playerWalk != null && playerWalk.transform.position.x >= -0.8f)
                {
                    CurrentState = EndingState.OfferRelics;
                    offerBlockedUntil = Time.unscaledTime + 0.25f;
                    SetPrompt(OfferPrompts[0]);
                }
                break;

            case EndingState.OfferRelics:
                if ((dialogueBox == null || !dialogueBox.IsShowing) &&
                    Keyboard.current != null &&
                    (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
                {
                    TryOfferNextRelic();
                }
                break;

            case EndingState.EscortMiNuong:
                if (playerWalk != null && playerWalk.transform.position.x >= 11.2f)
                    EnterArrivalAndWin();
                break;
        }
    }

    public bool TryOfferNextRelic()
    {
        if (CurrentState != EndingState.OfferRelics) return false;
        if (dialogueBox != null && dialogueBox.IsShowing) return false;
        if (Time.unscaledTime < offerBlockedUntil) return false;
        if (RelicsOffered >= 3) return false;

        int idx = RelicsOffered;
        RelicsOffered++;
        offerBlockedUntil = Time.unscaledTime + 0.25f;

        if (relicDisplays != null && idx < relicDisplays.Length && relicDisplays[idx] != null)
        {
            relicDisplays[idx].SetActive(true);
            FxLibrary.Play("upgrade", relicDisplays[idx].transform.position + Vector3.up * 0.8f, 1.35f);
        }
        AudioManager.Play(OfferSfxIds[idx]);

        if (playerWalk != null)
            playerWalk.CanMove = false;
        SetPrompt("");

        if (dialogueBox != null)
        {
            dialogueBox.ShowLine("Vua Hùng thứ XVIII", VuaHungLines[idx], () => OnOfferLineFinished(idx));
        }
        else
        {
            OnOfferLineFinished(idx);
        }
        return true;
    }

    void OnOfferLineFinished(int offeredIdx)
    {
        if (CurrentState != EndingState.OfferRelics) return;

        offerBlockedUntil = Time.unscaledTime + 0.25f;
        if (offeredIdx < 2)
        {
            if (playerWalk != null) playerWalk.CanMove = true;
            SetPrompt(OfferPrompts[offeredIdx + 1]);
        }
        else
        {
            EnterEscortMiNuong();
        }
    }

    void EnterEscortMiNuong()
    {
        CurrentState = EndingState.EscortMiNuong;
        if (playerWalk != null)
        {
            playerWalk.CanMove = true;
            playerWalk.SetBounds(-12.2f, 12.0f);
        }
        if (miNuong != null && playerWalk != null)
            miNuong.StartFollowing(playerWalk.transform);
        if (dawnBeacon != null) dawnBeacon.SetActive(true);
        SetPrompt("Dắt Mị Nương về núi Tản Viên →");
    }

    void EnterArrivalAndWin()
    {
        CurrentState = EndingState.ArrivalAndWin;
        if (playerWalk != null)
        {
            playerWalk.CanMove = false;
            playerWalk.SetFacing(1);
        }
        SetPrompt("");
        AudioManager.Play("win");

        const string closingLine = "Từ thuở ấy, Sơn Tinh cùng Mị Nương sống bình yên trên núi Tản Viên, lưu truyền mãi bản anh hùng ca Hồn Sử Việt.";
        if (dialogueBox != null)
            dialogueBox.ShowLine("Hồn Sử Việt", closingLine, FinishEnding);
        else
            FinishEnding();
    }

    public void Skip()
    {
        if (CurrentState == EndingState.Completed) return;
        AudioManager.Play("ui_click");
        if (dialogueBox != null) dialogueBox.Hide();
        if (playerWalk != null) playerWalk.CanMove = false;
        SetPrompt("");
        FinishEnding();
    }

    void FinishEnding()
    {
        if (CurrentState == EndingState.Completed) return;
        CurrentState = EndingState.Completed;

        if (dialogueBox != null) dialogueBox.Hide();
        if (playerWalk != null) playerWalk.CanMove = false;
        SetPrompt("");
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        if (GameLaunchConfig.CurrentStoryMode == StoryReplayMode.ReplayFromMenu)
        {
            ScreenFader.TransitionToScene("MainMenu");
            return;
        }

        ShowWinPanel();
    }

    void ShowWinPanel()
    {
        if (winTimeText != null)
        {
            int totalSec = Mathf.FloorToInt(Mathf.Max(0f, GameLaunchConfig.LastRunClearSeconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            winTimeText.text = $"Thời gian hoàn thành: {mins:00}:{secs:00}";
        }

        if (winSubtitleText != null)
        {
            winSubtitleText.text = GameLaunchConfig.LastRunHasAllRelics
                ? "Đủ Tam Sính Lễ — Sẵn sàng tiến cung Vua Hùng!"
                : "Thủy Tinh đã bị đánh bại!";
        }

        if (winRelicIcons != null)
        {
            for (int i = 0; i < winRelicIcons.Length; i++)
            {
                if (winRelicIcons[i] != null)
                    winRelicIcons[i].color = Color.white;
            }
        }

        if (winPanel != null)
            winPanel.SetActive(true);
    }

    void UpdateCamera()
    {
        if (cameraTransform == null) return;
        float targetX = CurrentState == EndingState.OfferRelics
            ? courtFocusX
            : (playerWalk != null ? playerWalk.transform.position.x : 0f);
        targetX = Mathf.Clamp(targetX, cameraMinX, cameraMaxX);
        Vector3 pos = cameraTransform.position;
        pos.x = Mathf.Lerp(pos.x, targetX, Time.unscaledDeltaTime * cameraSmoothSpeed);
        cameraTransform.position = pos;
    }

    void UpdateGaBobbing()
    {
        if (!hasGaBaseY || gaBobVisual == null || !gaBobVisual.gameObject.activeInHierarchy) return;
        Vector3 p = gaBobVisual.localPosition;
        p.y = gaBaseY + Mathf.Sin(Time.time * 3.2f) * 0.14f;
        gaBobVisual.localPosition = p;
    }

    void SetPrompt(string text)
    {
        bool show = !string.IsNullOrEmpty(text);
        if (promptBox != null) promptBox.SetActive(show);
        if (promptText != null) promptText.text = text ?? "";
    }

    void WireWinPanelButtons()
    {
        if (winBtnRestart != null)
        {
            winBtnRestart.onClick.RemoveAllListeners();
            winBtnRestart.onClick.AddListener(() =>
            {
                AudioManager.Play("ui_click");
                GameLaunchConfig.StartLevelIndex = 0;
                GameLaunchConfig.UseLaunchLevel = true;
                GameLaunchConfig.IsRetryLaunch = true;
                GameLaunchConfig.CurrentStoryMode = StoryReplayMode.NormalPlay;
                ScreenFader.TransitionToScene("Game");
            });
        }
        if (winBtnAllRelics != null)
        {
            winBtnAllRelics.onClick.RemoveAllListeners();
            winBtnAllRelics.onClick.AddListener(() =>
            {
                AudioManager.Play("ui_click");
                GameLaunchConfig.StartWithAllRelics = true;
                GameLaunchConfig.StartLevelIndex = 0;
                GameLaunchConfig.UseLaunchLevel = true;
                GameLaunchConfig.IsRetryLaunch = false;
                GameLaunchConfig.CurrentStoryMode = StoryReplayMode.NormalPlay;
                ScreenFader.TransitionToScene("Game");
            });
        }
        if (winBtnMenu != null)
        {
            winBtnMenu.onClick.RemoveAllListeners();
            winBtnMenu.onClick.AddListener(() =>
            {
                AudioManager.Play("ui_click");
                ScreenFader.TransitionToScene("MainMenu");
            });
        }
        if (winBtnQuit != null)
        {
            winBtnQuit.onClick.RemoveAllListeners();
            winBtnQuit.onClick.AddListener(() =>
            {
                AudioManager.Play("ui_click");
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            });
        }
    }
}

