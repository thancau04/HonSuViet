using UnityEngine;

/// <summary>
/// HUD chính hiển thị chân dung Sơn Tinh, thanh Máu, thanh Linh Khí (nhấp nháy khi đầy) và biển Màn chơi.
/// </summary>
public class GameHUD : MonoBehaviour
{
    [Header("Tham chiếu Gameplay")]
    [SerializeField] Health playerHealth;
    [SerializeField] PlayerEnergy playerEnergy;
    [SerializeField] LevelManager levelManager;

    [Header("Thành phần UI")]
    [SerializeField] UnityEngine.UI.Image healthFill;
    [SerializeField] TMPro.TMP_Text healthText;
    [SerializeField] UnityEngine.UI.Image energyFill;
    [SerializeField] TMPro.TMP_Text energyText;
    [SerializeField] TMPro.TMP_Text stageText;

    [Header("Hiệu ứng")]
    [SerializeField] float smoothSpeed = 10f;
    [SerializeField] float fullGlowSpeed = 5f;
    [SerializeField] Color energyBaseColor = Color.white;
    [SerializeField] Color energyFullGlowColor = new Color(1f, 0.96f, 0.58f, 1f);

    float targetHealthFill = 1f;
    float targetEnergyFill = 0f;

    void Start()
    {
        ResolveReferences();

        if (playerHealth != null)
            playerHealth.OnHealthChanged += HandleHealthChanged;
        if (playerEnergy != null)
            playerEnergy.OnEnergyChanged += HandleEnergyChanged;
        if (levelManager != null)
            levelManager.LevelLoaded += HandleLevelLoaded;

        RefreshImmediate();
    }

    void OnDestroy()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= HandleHealthChanged;
        if (playerEnergy != null)
            playerEnergy.OnEnergyChanged -= HandleEnergyChanged;
        if (levelManager != null)
            levelManager.LevelLoaded -= HandleLevelLoaded;
    }

    void Update()
    {
        if (healthFill != null && Mathf.Abs(healthFill.fillAmount - targetHealthFill) > 0.0001f)
        {
            float next = Mathf.Lerp(healthFill.fillAmount, targetHealthFill, Time.unscaledDeltaTime * smoothSpeed);
            healthFill.fillAmount = Mathf.Abs(next - targetHealthFill) < 0.001f ? targetHealthFill : next;
        }

        if (energyFill != null)
        {
            if (Mathf.Abs(energyFill.fillAmount - targetEnergyFill) > 0.0001f)
            {
                float next = Mathf.Lerp(energyFill.fillAmount, targetEnergyFill, Time.unscaledDeltaTime * smoothSpeed);
                energyFill.fillAmount = Mathf.Abs(next - targetEnergyFill) < 0.001f ? targetEnergyFill : next;
            }

            if (playerEnergy != null && playerEnergy.IsFull)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * fullGlowSpeed);
                energyFill.color = Color.Lerp(energyBaseColor, energyFullGlowColor, pulse);
            }
            else
            {
                energyFill.color = energyBaseColor;
            }
        }
    }

    public void RefreshImmediate()
    {
        if (playerHealth != null)
        {
            HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.maxHealth);
            if (healthFill != null)
                healthFill.fillAmount = targetHealthFill;
        }

        if (playerEnergy != null)
        {
            HandleEnergyChanged(playerEnergy.Current, playerEnergy.maxEnergy);
            if (energyFill != null)
                energyFill.fillAmount = targetEnergyFill;
        }

        if (levelManager != null && levelManager.levelPrefabs != null && levelManager.levelPrefabs.Length > 0)
            HandleLevelLoaded(levelManager.CurrentLevelIndex, levelManager.levelPrefabs.Length);
    }

    void ResolveReferences()
    {
        if (playerHealth == null || playerEnergy == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("SonTinh");
            if (p != null)
            {
                if (playerHealth == null) playerHealth = p.GetComponent<Health>();
                if (playerEnergy == null) playerEnergy = p.GetComponent<PlayerEnergy>();
            }
        }

        if (levelManager == null)
            levelManager = LevelManager.Instance;
    }

    void HandleHealthChanged(int current, int max)
    {
        targetHealthFill = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        if (healthText != null)
            healthText.text = $"{current} / {max}";
    }

    void HandleEnergyChanged(int current, int max)
    {
        targetEnergyFill = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        if (energyText != null)
            energyText.text = $"{current} / {max}";
    }

    void HandleLevelLoaded(int currentIndex, int totalLevels)
    {
        if (stageText != null)
            stageText.text = $"Màn {currentIndex + 1} / {totalLevels}";
    }
}

