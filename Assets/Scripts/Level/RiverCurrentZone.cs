using System.Collections;
using UnityEngine;

/// <summary>
/// Vùng dòng chảy / gió bão: tạo lực đẩy ngang dịu khi Sơn Tinh chạm đất,
/// hỗ trợ chế độ từng cơn (StormWindGust Màn 3) kèm hiệu ứng hạt gió và tự triệt tiêu khi hết cơn/rời vùng.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class RiverCurrentZone : MonoBehaviour
{
    [Tooltip("1 = chảy xuôi sang phải, -1 = chảy ngược sang trái")]
    public int currentDirection = -1;
    public float pushSpeed = 1.6f;

    [Header("Gió bão từng cơn (Màn 3)")]
    public bool isIntermittent = false;
    public float activeDuration = 2.5f;
    public float restDuration = 2.0f;
    public ParticleSystem windParticles;
    public SpriteRenderer tintRenderer;

    public bool IsWindActive { get; private set; } = true;

    PlayerController currentPlayer;
    PlayerStatusTracker currentTracker;
    Coroutine gustCo;
    Color baseTintColor = Color.white;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
    }

    void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
        if (tintRenderer != null)
            baseTintColor = tintRenderer.color;
    }

    void OnEnable()
    {
        if (isIntermittent)
        {
            gustCo = StartCoroutine(GustCycleRoutine());
        }
        else
        {
            SetWindState(true);
        }
    }

    void OnDisable()
    {
        if (gustCo != null)
        {
            StopCoroutine(gustCo);
            gustCo = null;
        }
        if (currentPlayer != null)
        {
            currentPlayer.ExternalSpeedX = 0f;
            currentPlayer = null;
        }
        if (currentTracker != null)
        {
            UpdateTrackerStatus(currentTracker, false);
            currentTracker = null;
        }
    }

    IEnumerator GustCycleRoutine()
    {
        while (true)
        {
            SetWindState(true);
            yield return new WaitForSeconds(Mathf.Max(0.2f, activeDuration));

            SetWindState(false);
            yield return new WaitForSeconds(Mathf.Max(0.2f, restDuration));
        }
    }

    void SetWindState(bool active)
    {
        IsWindActive = active;
        if (!active && currentPlayer != null)
            currentPlayer.ExternalSpeedX = 0f;
        if (currentTracker != null)
            UpdateTrackerStatus(currentTracker, active);

        if (windParticles != null)
        {
            if (active && !windParticles.isPlaying) windParticles.Play();
            else if (!active && windParticles.isPlaying) windParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (tintRenderer != null)
        {
            Color c = baseTintColor;
            c.a = active ? baseTintColor.a : baseTintColor.a * 0.25f;
            tintRenderer.color = c;
        }
    }

    void OnTriggerEnter2D(Collider2D other) => Apply(other);
    void OnTriggerStay2D(Collider2D other) => Apply(other);

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        PlayerController pc = other.GetComponentInParent<PlayerController>();
        if (pc != null)
            pc.ExternalSpeedX = 0f;
        if (currentPlayer == pc)
            currentPlayer = null;

        PlayerStatusTracker tracker = pc != null ? pc.GetComponent<PlayerStatusTracker>() : other.GetComponentInParent<PlayerStatusTracker>();
        if (tracker != null)
            UpdateTrackerStatus(tracker, false);
        if (currentTracker == tracker)
            currentTracker = null;
    }

    void Apply(Collider2D other)
    {
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        PlayerController pc = other.GetComponentInParent<PlayerController>();
        if (pc == null) return;
        currentPlayer = pc;
        currentTracker = pc.GetComponent<PlayerStatusTracker>();
        UpdateTrackerStatus(currentTracker, IsWindActive);
        if (!IsWindActive)
        {
            pc.ExternalSpeedX = 0f;
            return;
        }
        int sign = currentDirection >= 0 ? 1 : -1;
        pc.ExternalSpeedX = sign * Mathf.Abs(pushSpeed);
    }

    void UpdateTrackerStatus(PlayerStatusTracker tracker, bool active)
    {
        if (tracker == null) return;
        if (isIntermittent)
            tracker.SetStormWind(active);
        else
            tracker.SetRiverCurrent(active);
    }
}
