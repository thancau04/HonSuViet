using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lắng nghe sự kiện dọn sạch EncounterZone từ LevelManager, hồi máu cuối trận, mở bảng chọn 1 trong 3 nâng cấp
/// và hỗ trợ bốc bù thẻ nâng cấp khi bắt đầu thẳng / chơi lại tại Màn 2 hoặc Màn 3.
/// </summary>
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    public UpgradeData[] pool;
    public UpgradePanel panel;
    public float offerDelay = 0.45f;

    public bool IsOpen { get; private set; }
    public int StartingUpgradesRemaining { get; private set; }
    public bool StartingUpgradesTriggered { get; private set; }

    Health playerHealth;
    PlayerModifiers playerModifiers;
    bool subscribed;

    void Awake()
    {
        Instance = this;
        StartingUpgradesRemaining = 0;
        StartingUpgradesTriggered = false;
    }

    void Start()
    {
        TrySubscribe();

        if (GameLaunchConfig.UseLaunchLevel && GameLaunchConfig.StartLevelIndex > 0)
        {
            int count = Mathf.Clamp(GameLaunchConfig.StartLevelIndex, 1, 2);
            StartCoroutine(OfferStartingUpgradesDeferred(count));
        }
    }

    void OnEnable()
    {
        TrySubscribe();
    }

    void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
            LevelManager.Instance.ZoneCleared -= HandleZoneCleared;
        subscribed = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void TrySubscribe()
    {
        if (subscribed || LevelManager.Instance == null) return;
        LevelManager.Instance.ZoneCleared += HandleZoneCleared;
        subscribed = true;
    }

    void ResolvePlayer()
    {
        if (playerHealth != null && playerModifiers != null) return;

        Transform p = LevelManager.Instance != null ? LevelManager.Instance.player : null;
        if (p == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) p = go.transform;
        }
        if (p == null) return;

        if (playerHealth == null) playerHealth = p.GetComponent<Health>();
        if (playerModifiers == null)
        {
            playerModifiers = p.GetComponent<PlayerModifiers>();
            if (playerModifiers == null)
                playerModifiers = p.gameObject.AddComponent<PlayerModifiers>();
        }
    }

    public void OfferStartingUpgrades(int count)
    {
        if (count <= 0) return;
        StartCoroutine(OfferStartingUpgradesRoutine(count));
    }

    IEnumerator OfferStartingUpgradesDeferred(int count)
    {
        yield return null;
        yield return OfferStartingUpgradesRoutine(count);
    }

    IEnumerator OfferStartingUpgradesRoutine(int count)
    {
        if (count <= 0 || panel == null || pool == null || pool.Length == 0) yield break;

        while (RelicUnlockModal.IsAnyOpen)
            yield return null;

        if (GameManager.Instance != null && GameManager.Instance.HasEnded) yield break;
        ResolvePlayer();
        if (playerHealth != null && playerHealth.IsDead) yield break;
        if (GetEligibleUpgrades().Count == 0) yield break;

        if (PauseMenu.Instance != null)
            PauseMenu.Instance.ForceClose();

        StartingUpgradesTriggered = true;
        IsOpen = true;
        SetPaused(true);

        for (int i = 0; i < count; i++)
        {
            if (GameManager.Instance != null && GameManager.Instance.HasEnded) break;
            if (playerHealth != null && playerHealth.IsDead) break;

            List<UpgradeData> choices = BuildRandomChoices(3);
            if (choices.Count == 0) break;

            StartingUpgradesRemaining = count - i;
            bool picked = false;
            UpgradeData chosenData = null;
            panel.Show(choices, playerModifiers, chosen =>
            {
                chosenData = chosen;
                picked = true;
            });

            while (!picked)
                yield return null;

            ResolvePlayer();
            if (chosenData != null && playerModifiers != null)
                playerModifiers.Apply(chosenData, playerHealth);
        }

        StartingUpgradesRemaining = 0;
        if (playerHealth != null)
        {
            PlayerSummon ps = playerHealth.GetComponent<PlayerSummon>();
            if (ps != null) ps.SuppressInput(0.15f);
        }

        IsOpen = false;
        if (!RelicUnlockModal.IsAnyOpen && (GameManager.Instance == null || !GameManager.Instance.HasEnded))
            SetPaused(false);
    }

    void HandleZoneCleared(EncounterZone zone)
    {
        if (zone == null || zone.isBossArena) return;

        ResolvePlayer();
        if (playerModifiers != null && playerModifiers.healOnClear > 0 && playerHealth != null)
            playerHealth.Heal(playerModifiers.healOnClear);

        if (zone.grantsUpgrade)
            StartCoroutine(OfferRoutine());
    }

    IEnumerator OfferRoutine()
    {
        if (offerDelay > 0f)
            yield return new WaitForSecondsRealtime(offerDelay);

        while (RelicUnlockModal.IsAnyOpen || IsOpen)
            yield return null;

        if (GameManager.Instance != null && GameManager.Instance.HasEnded) yield break;
        ResolvePlayer();
        if (playerHealth != null && playerHealth.IsDead) yield break;
        if (panel == null || pool == null || pool.Length == 0) yield break;

        List<UpgradeData> eligible = BuildRandomChoices(3);
        if (eligible.Count == 0) yield break;

        IsOpen = true;
        SetPaused(true);
        panel.Show(eligible, playerModifiers, HandleUpgradeChosen);
    }

    List<UpgradeData> BuildRandomChoices(int maxCount)
    {
        List<UpgradeData> eligible = GetEligibleUpgrades();
        for (int i = eligible.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (eligible[i], eligible[j]) = (eligible[j], eligible[i]);
        }
        if (eligible.Count > maxCount)
            eligible.RemoveRange(maxCount, eligible.Count - maxCount);
        return eligible;
    }

    public List<UpgradeData> GetEligibleUpgrades()
    {
        ResolvePlayer();
        List<UpgradeData> eligible = new List<UpgradeData>();
        if (pool == null) return eligible;
        bool noRelics = RelicProgressManager.Instance != null && RelicProgressManager.Instance.UnlockedCount == 0;
        foreach (UpgradeData u in pool)
        {
            if (u == null) continue;
            if (u.requiresAnyRelicUnlocked && noRelics) continue;
            if (playerModifiers != null && !playerModifiers.CanTake(u)) continue;
            eligible.Add(u);
        }
        return eligible;
    }

    void HandleUpgradeChosen(UpgradeData chosen)
    {
        ResolvePlayer();
        if (chosen != null && playerModifiers != null)
            playerModifiers.Apply(chosen, playerHealth);

        if (playerHealth != null)
        {
            PlayerSummon ps = playerHealth.GetComponent<PlayerSummon>();
            if (ps != null) ps.SuppressInput(0.15f);
        }

        IsOpen = false;
        SetPaused(false);
    }

    static void SetPaused(bool paused)
    {
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.SetPaused(paused);
        else
            Time.timeScale = paused ? 0f : 1f;
    }
}
