using System.Collections;
using UnityEngine;

/// <summary>
/// Cổng thử sức Ngựa Chín Hồng Mao: đánh công tắc mở cổng nhánh thưởng trong openDuration (2.8s)
/// kèm đồng hồ đếm lùi & nháy cảnh báo, tự mở vĩnh viễn khi phá Bia bên trong hoặc cần thoát ra (0% soft-lock).
/// </summary>
public class TimedSprintGate : MonoBehaviour, IRespawnResettable
{
    public RuneSwitch triggerSwitch;
    public GameObject gateBarrier;
    public BreakableShrine linkedShrine;
    public Collider2D exitTrigger;
    public float openDuration = 2.8f;
    public float warnBlinkDuration = 0.7f;
    public float innerSafetyXOffset = 0.55f;
    public float innerSafetyMaxXOffset = 6.5f;
    public float innerSafetyMaxYOffset = 3.2f;

    public bool IsGateOpen { get; private set; }
    public bool IsPermanentlyOpen { get; private set; }

    Coroutine timerCo;
    SpriteRenderer barrierSr;
    Color barrierBaseColor = Color.white;
    Transform playerTf;
    TextMesh countdownText;

    void Awake()
    {
        if (gateBarrier != null)
        {
            gateBarrier.SetActive(true);
            barrierSr = gateBarrier.GetComponentInChildren<SpriteRenderer>();
            if (barrierSr != null)
                barrierBaseColor = barrierSr.color;
        }
        if (triggerSwitch != null)
        {
            triggerSwitch.allowReset = true;
            triggerSwitch.Activated += OnSwitchTriggered;
        }
        BuildCountdownLabel();
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerTf = p.transform;
    }

    void OnDestroy()
    {
        if (triggerSwitch != null)
            triggerSwitch.Activated -= OnSwitchTriggered;
    }

    void Update()
    {
        if (IsPermanentlyOpen) return;

        if (linkedShrine != null && linkedShrine.IsBroken)
        {
            UnlockPermanently();
            return;
        }

        if (!IsGateOpen && playerTf != null)
        {
            bool inExitTrigger = exitTrigger != null && exitTrigger.OverlapPoint(playerTf.position);
            bool insideVault =
                playerTf.position.x > transform.position.x + innerSafetyXOffset &&
                playerTf.position.x < transform.position.x + innerSafetyMaxXOffset &&
                playerTf.position.y >= transform.position.y - 0.5f &&
                playerTf.position.y <= transform.position.y + innerSafetyMaxYOffset;
            if (inExitTrigger || insideVault)
                UnlockPermanently();
        }
    }

    void BuildCountdownLabel()
    {
        GameObject go = new GameObject("CountdownLabel");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 3.55f, 0f);
        countdownText = go.AddComponent<TextMesh>();
        countdownText.alignment = TextAlignment.Center;
        countdownText.anchor = TextAnchor.MiddleCenter;
        countdownText.characterSize = 0.14f;
        countdownText.fontSize = 36;
        countdownText.fontStyle = FontStyle.Bold;
        countdownText.color = new Color(1f, 0.85f, 0.35f, 1f);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingLayerName = "Default";
            mr.sortingOrder = 12;
        }
        go.SetActive(false);
    }

    void SetCountdownVisible(bool visible, float remain = 0f)
    {
        if (countdownText == null) return;
        countdownText.gameObject.SetActive(visible);
        if (visible)
        {
            countdownText.text = $"{Mathf.Max(0f, remain):F1}s";
            countdownText.color = remain <= warnBlinkDuration
                ? new Color(1f, 0.38f, 0.32f, 1f)
                : new Color(1f, 0.85f, 0.35f, 1f);
        }
    }

    public void UnlockPermanently()
    {
        if (IsPermanentlyOpen) return;
        IsPermanentlyOpen = true;
        IsGateOpen = true;

        if (timerCo != null)
        {
            StopCoroutine(timerCo);
            timerCo = null;
        }

        if (gateBarrier != null)
            gateBarrier.SetActive(false);
        SetCountdownVisible(false);

        if (triggerSwitch != null)
            triggerSwitch.HideConduit();

        AudioManager.Play("barrier");
        FxLibrary.Play("upgrade", transform.position + Vector3.up * 1.4f, 1.1f);
        DamagePopupManager.SpawnStatus(
            transform.position + Vector3.up * 2.4f,
            "HẦM MỞ!",
            new Color(0.302f, 1f, 0.792f, 1f),
            1.1f);
    }

    void OnSwitchTriggered(RuneSwitch sw)
    {
        if (IsPermanentlyOpen) return;
        if (timerCo != null) StopCoroutine(timerCo);
        timerCo = StartCoroutine(OpenWindowRoutine());
    }

    IEnumerator OpenWindowRoutine()
    {
        IsGateOpen = true;
        if (gateBarrier != null)
            gateBarrier.SetActive(false);

        AudioManager.Play("barrier");
        DamagePopupManager.SpawnStatus(
            transform.position + Vector3.up * 2.2f,
            $"MỞ {openDuration:F1}s!",
            new Color(1f, 0.45f, 0.35f, 1f),
            1.15f);

        float remain = openDuration;
        float solidWait = Mathf.Max(0.2f, openDuration - warnBlinkDuration);
        float elapsedSolid = 0f;
        SetCountdownVisible(true, remain);
        while (elapsedSolid < solidWait)
        {
            elapsedSolid += Time.deltaTime;
            remain = Mathf.Max(0f, openDuration - elapsedSolid);
            SetCountdownVisible(true, remain);
            yield return null;
        }

        float warnT = 0f;
        bool playedDust = false;
        if (gateBarrier != null) gateBarrier.SetActive(true);
        if (barrierSr != null)
        {
            Color warnCol = barrierBaseColor;
            warnCol.a = 0.45f;
            barrierSr.color = warnCol;
        }
        while (warnT < warnBlinkDuration)
        {
            warnT += Time.deltaTime;
            remain = Mathf.Max(0f, warnBlinkDuration - warnT);
            SetCountdownVisible(true, remain);
            if (!playedDust)
            {
                playedDust = true;
                FxLibrary.Play("dust", transform.position + Vector3.up * 1.2f, 0.7f);
            }
            if (barrierSr != null)
                barrierSr.enabled = Mathf.FloorToInt(warnT / 0.12f) % 2 == 0;
            yield return null;
        }

        IsGateOpen = false;
        SetCountdownVisible(false);
        if (gateBarrier != null)
        {
            gateBarrier.SetActive(true);
            if (barrierSr != null)
            {
                barrierSr.enabled = true;
                barrierSr.color = barrierBaseColor;
            }
        }
        if (triggerSwitch != null)
            triggerSwitch.ResetSwitch();

        timerCo = null;
    }

    public void ResetForRespawn()
    {
        if (IsPermanentlyOpen) return;
        if (timerCo != null)
        {
            StopCoroutine(timerCo);
            timerCo = null;
        }
        IsGateOpen = false;
        SetCountdownVisible(false);
        if (gateBarrier != null)
        {
            gateBarrier.SetActive(true);
            if (barrierSr != null)
            {
                barrierSr.enabled = true;
                barrierSr.color = barrierBaseColor;
            }
        }
        if (triggerSwitch != null)
            triggerSwitch.ResetSwitch();
    }
}
