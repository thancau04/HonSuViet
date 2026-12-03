using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum LevelWeatherType
{
    SunDust = 0,
    ForestMistLeaves = 1,
    StormRainLightning = 2
}

/// <summary>
/// Áp dụng bản sắc ánh sáng URP 2D, nền Parallax và thời tiết riêng cho từng màn chơi,
/// đồng thời bảo vệ thứ tự lifecycle khi chuyển màn (L1 -> L2 -> L3), LevelSelect hoặc Restart.
/// </summary>
public class LevelAtmosphere : MonoBehaviour
{
    [Header("Ánh sáng URP 2D")]
    public Color globalLightColor = Color.white;
    public float globalLightIntensity = 1f;

    [Header("Nền Parallax")]
    public Sprite backgroundSprite;
    public Color backgroundTint = Color.white;
    public float bgScale = 1.38f;
    public float bgAnchorY = 2.6f;
    [Range(0f, 1f)] public float parallaxX = 0.72f;
    [Range(0f, 1f)] public float parallaxY = 0.85f;
    public bool enforceMultiElevationCoverage = true;
    public bool showSceneClouds = true;
    public Color cloudsTint = Color.white;

    [Header("Thời tiết & Chớp")]
    public LevelWeatherType weatherType = LevelWeatherType.SunDust;
    public float lightningInterval = 5.5f;
    public Material particleMaterial;
    public Material spriteDefaultMaterial;

    static LevelAtmosphere activeInstance;
    static Light2D cachedSceneLight;
    static Color sceneDefaultLightColor = Color.white;
    static float sceneDefaultLightIntensity = 1f;
    static GameObject cachedLayer0;
    static bool sceneDefaultLayer0Active = true;
    static Transform cachedLayer1;
    static bool sceneDefaultLayer1Active = true;
    static SpriteRenderer[] cachedCloudRenderers;
    static Color[] sceneDefaultCloudColors;
    static Material cachedLitSpriteMat;

    Transform cameraTransform;
    GameObject spawnedParallaxRoot;
    GameObject spawnedWeatherRoot;
    ParallaxBackground spawnedParallax;
    Coroutine lightningCo;
    bool applied;

    public GameObject SpawnedParallaxRoot => spawnedParallaxRoot;
    public GameObject SpawnedWeatherRoot => spawnedWeatherRoot;

    void OnEnable()
    {
        if (!applied)
            ApplyAtmosphere();
    }

    void Start()
    {
        if (spawnedParallax != null)
            spawnedParallax.UpdatePositions();

        if (weatherType == LevelWeatherType.StormRainLightning && cachedSceneLight != null && lightningInterval > 1f && lightningCo == null)
            lightningCo = StartCoroutine(LightningFlashRoutine());
    }

    void OnDestroy()
    {
        CleanupOwnObjects();
        if (activeInstance == this)
        {
            RestoreSceneDefaults();
            activeInstance = null;
        }
    }

    void AcquireSceneReferences()
    {
        if (cachedSceneLight == null)
        {
            Light2D[] lights = FindObjectsByType<Light2D>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].lightType == Light2D.LightType.Global)
                {
                    cachedSceneLight = lights[i];
                    sceneDefaultLightColor = cachedSceneLight.color;
                    sceneDefaultLightIntensity = cachedSceneLight.intensity;
                    break;
                }
            }
        }

        Camera cam = Camera.main;
        if (cam == null) cam = FindAnyObjectByType<Camera>();
        if (cam != null)
            cameraTransform = cam.transform;

        if (cameraTransform != null)
        {
            Transform backdrop = cameraTransform.Find("CameraBackdrop");
            if (backdrop != null)
            {
                if (cachedLayer0 == null)
                {
                    Transform layer0 = backdrop.Find("Layer0_SkyMountain");
                    if (layer0 != null)
                    {
                        cachedLayer0 = layer0.gameObject;
                        sceneDefaultLayer0Active = cachedLayer0.activeSelf;
                        SpriteRenderer layer0Sr = cachedLayer0.GetComponent<SpriteRenderer>();
                        if (layer0Sr != null && layer0Sr.sharedMaterial != null)
                            cachedLitSpriteMat = layer0Sr.sharedMaterial;
                    }
                }

                if (cachedLayer1 == null)
                {
                    Transform layer1 = backdrop.Find("Layer1_Clouds");
                    if (layer1 != null)
                    {
                        cachedLayer1 = layer1;
                        sceneDefaultLayer1Active = layer1.gameObject.activeSelf;
                        cachedCloudRenderers = layer1.GetComponentsInChildren<SpriteRenderer>(true);
                        sceneDefaultCloudColors = new Color[cachedCloudRenderers.Length];
                        for (int i = 0; i < cachedCloudRenderers.Length; i++)
                            sceneDefaultCloudColors[i] = cachedCloudRenderers[i] != null ? cachedCloudRenderers[i].color : Color.white;
                    }
                }
            }
        }
    }

    void ApplyAtmosphere()
    {
        applied = true;
        activeInstance = this;
        AcquireSceneReferences();

        if (cachedSceneLight != null)
        {
            cachedSceneLight.color = globalLightColor;
            cachedSceneLight.intensity = globalLightIntensity;
        }

        if (cameraTransform != null)
        {
            Transform backdrop = cameraTransform.Find("CameraBackdrop");
            if (backdrop != null)
            {
                if (cachedLayer0 != null)
                    cachedLayer0.SetActive(backgroundSprite == null && sceneDefaultLayer0Active);

                if (cachedLayer1 != null)
                {
                    if (cachedCloudRenderers != null)
                    {
                        for (int i = 0; i < cachedCloudRenderers.Length; i++)
                        {
                            if (cachedCloudRenderers[i] != null)
                                cachedCloudRenderers[i].color = cloudsTint;
                        }
                    }
                    cachedLayer1.gameObject.SetActive(showSceneClouds);
                }

                if (backgroundSprite != null)
                    BuildParallaxBackground(backdrop);
            }

            BuildWeatherParticles(cameraTransform);
        }
    }

    Material ResolveBackgroundMaterial()
    {
        if (spriteDefaultMaterial != null) return spriteDefaultMaterial;
        if (cachedLitSpriteMat != null) return cachedLitSpriteMat;
        Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh != null) cachedLitSpriteMat = new Material(sh);
        return cachedLitSpriteMat;
    }

    void BuildParallaxBackground(Transform backdrop)
    {
        for (int c = backdrop.childCount - 1; c >= 0; c--)
        {
            Transform child = backdrop.GetChild(c);
            if (child != null && child.name == "Pack3_ParallaxBG")
                Destroy(child.gameObject);
        }

        spawnedParallaxRoot = new GameObject("Pack3_ParallaxBG");
        spawnedParallaxRoot.transform.SetParent(backdrop, false);
        spawnedParallaxRoot.transform.position = new Vector3(
            cameraTransform != null ? cameraTransform.position.x : 0f,
            bgAnchorY,
            15f);

        float effScale = enforceMultiElevationCoverage ? Mathf.Max(bgScale, 1.38f) : bgScale;
        float effParallaxY = enforceMultiElevationCoverage ? Mathf.Max(parallaxY, 0.85f) : parallaxY;
        float tileWorldW = backgroundSprite.bounds.size.x * effScale;
        Material matToUse = ResolveBackgroundMaterial();

        for (int i = 0; i < 3; i++)
        {
            GameObject tile = new GameObject($"BG_Tile_{i}");
            tile.transform.SetParent(spawnedParallaxRoot.transform, false);
            tile.transform.localPosition = new Vector3((i - 1) * tileWorldW, 0f, 0f);
            tile.transform.localScale = new Vector3(effScale, effScale, 1f);

            SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
            sr.sprite = backgroundSprite;
            sr.color = backgroundTint;
            sr.sortingLayerName = "Background";
            sr.sortingOrder = 0;
            if (matToUse != null)
                sr.sharedMaterial = matToUse;
        }

        spawnedParallax = spawnedParallaxRoot.AddComponent<ParallaxBackground>();
        spawnedParallax.cameraTransform = cameraTransform;
        spawnedParallax.followCameraFactor = parallaxX;
        spawnedParallax.followCameraYFactor = effParallaxY;
        spawnedParallax.referenceCameraY = 2.5f;
        spawnedParallax.mirrorAlternateTiles = true;
        spawnedParallax.InitTiles();
        spawnedParallax.UpdatePositions();
    }

    void BuildWeatherParticles(Transform camTf)
    {
        for (int c = camTf.childCount - 1; c >= 0; c--)
        {
            Transform child = camTf.GetChild(c);
            if (child != null && child.name == "Pack3_WeatherFX")
                Destroy(child.gameObject);
        }

        spawnedWeatherRoot = new GameObject("Pack3_WeatherFX");
        spawnedWeatherRoot.transform.SetParent(camTf, false);
        spawnedWeatherRoot.transform.localPosition = new Vector3(0f, 5.8f, 10f);

        ParticleSystem ps = spawnedWeatherRoot.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = spawnedWeatherRoot.GetComponent<ParticleSystemRenderer>();
        psr.sortingLayerName = "Default";
        psr.sortingOrder = 15;
        if (particleMaterial != null)
            psr.sharedMaterial = particleMaterial;

        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var emission = ps.emission;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.15f),
                new GradientAlphaKey(1f, 0.8f),
                new GradientAlphaKey(0f, 1f)
            });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        switch (weatherType)
        {
            case LevelWeatherType.SunDust:
                spawnedWeatherRoot.transform.localPosition = new Vector3(0f, 1.5f, 10f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 6.0f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                main.startColor = new Color(1f, 0.90f, 0.52f, 0.65f);
                main.maxParticles = 45;
                emission.rateOverTime = 8f;
                shape.scale = new Vector3(22f, 10f, 1f);
                vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                break;

            case LevelWeatherType.ForestMistLeaves:
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                main.startColor = new Color(0.68f, 0.96f, 0.72f, 0.58f);
                main.maxParticles = 55;
                emission.rateOverTime = 10f;
                shape.scale = new Vector3(22f, 1f, 1f);
                vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.3f);
                vel.y = new ParticleSystem.MinMaxCurve(-1.8f, -0.9f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                break;

            case LevelWeatherType.StormRainLightning:
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.0f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 18f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.11f);
                main.startColor = new Color(0.76f, 0.88f, 1f, 0.52f);
                main.maxParticles = 160;
                emission.rateOverTime = 135f;
                shape.scale = new Vector3(26f, 1f, 1f);
                vel.x = new ParticleSystem.MinMaxCurve(-4.2f, -3.5f);
                vel.y = new ParticleSystem.MinMaxCurve(-14f, -11f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 6.5f;
                psr.velocityScale = 0.04f;
                break;
        }
    }

    IEnumerator LightningFlashRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(lightningInterval);
            if (cachedSceneLight == null) yield break;

            cachedSceneLight.intensity = globalLightIntensity + 0.32f;
            yield return new WaitForSeconds(0.08f);
            if (cachedSceneLight != null)
                cachedSceneLight.intensity = globalLightIntensity;
            yield return new WaitForSeconds(0.10f);
            if (cachedSceneLight != null)
                cachedSceneLight.intensity = globalLightIntensity + 0.18f;
            yield return new WaitForSeconds(0.06f);
            if (cachedSceneLight != null)
                cachedSceneLight.intensity = globalLightIntensity;
        }
    }

    void CleanupOwnObjects()
    {
        if (lightningCo != null)
        {
            StopCoroutine(lightningCo);
            lightningCo = null;
        }

        if (spawnedParallaxRoot != null)
        {
            Destroy(spawnedParallaxRoot);
            spawnedParallaxRoot = null;
            spawnedParallax = null;
        }

        if (spawnedWeatherRoot != null)
        {
            Destroy(spawnedWeatherRoot);
            spawnedWeatherRoot = null;
        }
    }

    static void RestoreSceneDefaults()
    {
        if (cachedSceneLight != null)
        {
            cachedSceneLight.color = sceneDefaultLightColor;
            cachedSceneLight.intensity = sceneDefaultLightIntensity;
        }

        if (cachedLayer0 != null)
            cachedLayer0.SetActive(sceneDefaultLayer0Active);

        if (cachedLayer1 != null)
        {
            cachedLayer1.gameObject.SetActive(sceneDefaultLayer1Active);
            if (cachedCloudRenderers != null && sceneDefaultCloudColors != null)
            {
                int n = Mathf.Min(cachedCloudRenderers.Length, sceneDefaultCloudColors.Length);
                for (int i = 0; i < n; i++)
                {
                    if (cachedCloudRenderers[i] != null)
                        cachedCloudRenderers[i].color = sceneDefaultCloudColors[i];
                }
            }
        }
    }
}
