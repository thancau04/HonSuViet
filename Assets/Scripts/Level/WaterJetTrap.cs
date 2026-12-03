using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Bẫy Trụ Phun / Luồng Nước Ngang: gắn trên vách đá, sủi bọt nạp áp lực 0.70s
/// rồi phóng tia nước ngang WaterShot (13 u/s) có thể nhảy né hoặc đánh phản đạn ngược lại.
/// </summary>
public class WaterJetTrap : MonoBehaviour, IRespawnResettable
{
    [Header("Tham chiếu & Hướng bắn")]
    public WaterShot projectilePrefab;
    public Transform muzzlePoint;
    public SpriteRenderer nozzleRenderer;
    public SpriteRenderer glowRenderer;
    public Light2D warnLight;
    [Tooltip("1 = bắn sang phải, -1 = bắn sang trái")]
    public int shootDirection = 1;

    [Header("Nhịp bắn & Thông số đạn")]
    public float startOffset = 0f;
    public float interval = 2.6f;
    public float telegraphTime = 0.70f;
    public float projectileSpeed = 13.0f;
    public int damage = 10;
    public float knockbackForce = 4.0f;
    public LayerMask playerLayer;
    public LayerMask groundLayer;

    public bool IsTelegraphing { get; private set; }
    public WaterShot LastFiredShot { get; private set; }

    Coroutine cycleCo;
    Color baseGlowColor = new Color(0.28f, 0.95f, 1f, 0.25f);

    void Awake()
    {
        if (playerLayer == 0) playerLayer = LayerMask.GetMask("Player");
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");
        if (glowRenderer != null) baseGlowColor = glowRenderer.color;
        ApplyOrient();
        SetTelegraphVisual(0f);
    }

    void OnEnable()
    {
        StartJet();
    }

    void OnDisable()
    {
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }
        IsTelegraphing = false;
        SetTelegraphVisual(0f);
    }

    void ApplyOrient()
    {
        int dir = shootDirection >= 0 ? 1 : -1;
        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(s.x) * dir, s.y, s.z);
    }

    void StartJet()
    {
        if (cycleCo != null) StopCoroutine(cycleCo);
        cycleCo = StartCoroutine(JetRoutine());
    }

    IEnumerator JetRoutine()
    {
        ApplyOrient();
        SetTelegraphVisual(0f);

        if (startOffset > 0f)
            yield return new WaitForSeconds(startOffset);

        while (true)
        {
            float rest = Mathf.Max(0.2f, interval - telegraphTime);
            IsTelegraphing = false;
            SetTelegraphVisual(0f);
            yield return new WaitForSeconds(rest);

            IsTelegraphing = true;
            Vector3 mPos = muzzlePoint != null ? muzzlePoint.position : transform.position;
            FxLibrary.Play("splash", mPos, 0.65f);

            float t = 0f;
            float tele = Mathf.Max(0.1f, telegraphTime);
            while (t < tele)
            {
                t += Time.deltaTime;
                SetTelegraphVisual(Mathf.Clamp01(t / tele));
                yield return null;
            }

            IsTelegraphing = false;
            SetTelegraphVisual(0f);
            Fire();
        }
    }

    public void Fire()
    {
        if (projectilePrefab == null) return;
        int dir = shootDirection >= 0 ? 1 : -1;
        Vector3 spawnPos = muzzlePoint != null ? muzzlePoint.position : transform.position + new Vector3(dir * 0.65f, 0f, 0f);
        WaterShot shot = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        shot.Init(damage, new Vector2(dir, 0f), projectileSpeed, playerLayer, groundLayer, knockbackForce);
        LastFiredShot = shot;
        FxLibrary.Play("splash", spawnPos, 0.85f);
    }

    void SetTelegraphVisual(float p)
    {
        if (glowRenderer != null)
        {
            Color c = baseGlowColor;
            c.a = p > 0.001f ? Mathf.Lerp(0.25f, 0.95f, p) : 0.12f;
            glowRenderer.color = c;
            float sc = Mathf.Lerp(0.45f, 0.92f, p);
            glowRenderer.transform.localScale = new Vector3(sc, sc, 1f);
        }
        if (warnLight != null)
            warnLight.intensity = p > 0.001f ? Mathf.Lerp(0.5f, 2.2f, p) : 0.35f;
    }

    public void ResetForRespawn()
    {
        IsTelegraphing = false;
        SetTelegraphVisual(0f);
        if (gameObject.activeInHierarchy)
            StartJet();
    }
}

