using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Theo dõi")]
    public Transform target;
    public float smoothTime = 0.15f;
    public float lookAhead = 2f;        // nhìn trước theo hướng nhân vật
    public float yOffset = 1.5f;

    [Header("Giới hạn màn (toạ độ thế giới)")]
    public float levelLeft = -10f;
    public float levelRight = 60f;
    public float minY = 2f;
    public float maxY = 2f;

    Camera cam;
    PlayerController player;
    Vector3 basePos, velocity;
    Vector2 shakeOffset;
    bool locked;
    float lockX;
    float baseOrthoSize;
    Coroutine shakeCo;
    Coroutine zoomCo;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        baseOrthoSize = cam.orthographicSize;
        basePos = new Vector3(transform.position.x, transform.position.y, -10f);
        transform.position = basePos;
        if (target != null) player = target.GetComponent<PlayerController>();
    }

    void OnDisable()
    {
        ResetZoom();
    }


    // void Start()
    // {
    //     basePos = transform.position;
    //     if (target != null) player = target.GetComponent<PlayerController>();
    // }

    Vector3 ComputeDesired()
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        float x = locked
            ? lockX
            : target.position.x + (player != null ? player.FacingDir * lookAhead : 0f);

        float minX = levelLeft + halfW;
        float maxX = levelRight - halfW;
        x = minX < maxX ? Mathf.Clamp(x, minX, maxX) : (levelLeft + levelRight) * 0.5f;

        float y = Mathf.Clamp(target.position.y + yOffset, minY, maxY);
        return new Vector3(x, y, -10f);
    }

    void LateUpdate()
    {
        if (target == null) return;
        basePos = Vector3.SmoothDamp(basePos, ComputeDesired(), ref velocity, smoothTime);
        transform.position = basePos + (Vector3)shakeOffset;
    }


    // Khóa camera tại x (vùng chạm trán, màn trùm). Tuần 2 LevelManager sẽ gọi.
    public void LockAt(float x) { locked = true; lockX = x; }
    public void Unlock() { locked = false; }

    public void SetBounds(float left, float right, float yMin, float yMax)
    {
        levelLeft = left;
        levelRight = right;
        minY = yMin;
        maxY = yMax;
        locked = false;
        ResetZoom();
    }

    public void SnapToTarget()
    {
        if (target == null) return;
        ResetZoom();
        basePos = ComputeDesired();
        velocity = Vector3.zero;
        transform.position = basePos;
    }

    public void ZoomPulse(float deltaOrtho, float unscaledDuration)
    {
        if (cam == null) return;
        if (zoomCo != null) StopCoroutine(zoomCo);
        zoomCo = StartCoroutine(ZoomPulseRoutine(deltaOrtho, Mathf.Max(0.1f, unscaledDuration)));
    }

    public void ResetZoom()
    {
        if (zoomCo != null)
        {
            StopCoroutine(zoomCo);
            zoomCo = null;
        }
        if (cam != null && baseOrthoSize > 0.1f)
            cam.orthographicSize = baseOrthoSize;
    }

    IEnumerator ZoomPulseRoutine(float deltaOrtho, float duration)
    {
        float targetSize = Mathf.Max(2f, baseOrthoSize + deltaOrtho);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / duration);
            if (p < 0.30f)
                cam.orthographicSize = Mathf.Lerp(baseOrthoSize, targetSize, Mathf.SmoothStep(0f, 1f, p / 0.30f));
            else if (p < 0.70f)
                cam.orthographicSize = targetSize;
            else
                cam.orthographicSize = Mathf.Lerp(targetSize, baseOrthoSize, Mathf.SmoothStep(0f, 1f, (p - 0.70f) / 0.30f));
            yield return null;
        }
        cam.orthographicSize = baseOrthoSize;
        zoomCo = null;
    }


    public void Shake(float duration, float magnitude)
    {
        if (shakeCo != null) StopCoroutine(shakeCo);
        shakeCo = StartCoroutine(ShakeRoutine(duration, magnitude));
    }

    IEnumerator ShakeRoutine(float duration, float magnitude)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;    // vẫn rung khi hit stop
            shakeOffset = Random.insideUnitCircle * magnitude;
            yield return null;
        }
        shakeOffset = Vector2.zero;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(levelLeft, -20f), new Vector3(levelLeft, 20f));
        Gizmos.DrawLine(new Vector3(levelRight, -20f), new Vector3(levelRight, 20f));
    }
}