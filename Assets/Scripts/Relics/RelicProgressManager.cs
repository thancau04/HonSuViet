using System;
using UnityEngine;

/// <summary>
/// Quản lý tiến trình thu thập 3 Sính Lễ (0/3 -> 3/3) trong một lượt chơi
/// và áp Phước Lành Thụ Động khi từng Sính Lễ được mở khóa hoặc khi vào thẳng Màn 2/3.
/// </summary>
public class RelicProgressManager : MonoBehaviour
{
    public static RelicProgressManager Instance { get; private set; }

    public SummonSkillData[] relicSkills = new SummonSkillData[3];

    readonly bool[] unlocked = new bool[3];
    readonly bool[] passiveApplied = new bool[3];

    public int TotalRelics => 3;
    public int UnlockedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < unlocked.Length; i++)
            {
                if (unlocked[i]) count++;
            }
            return count;
        }
    }
    public bool HasAllRelics => UnlockedCount >= TotalRelics;

    public event Action<RelicId, SummonSkillData> OnRelicUnlocked;
    public event Action<int, int> OnProgressChanged;

    Health playerHealth;
    PlayerModifiers playerModifiers;

    void Awake()
    {
        Instance = this;

        int startIdx = GameLaunchConfig.UseLaunchLevel
            ? Mathf.Clamp(GameLaunchConfig.StartLevelIndex, 0, TotalRelics - 1)
            : 0;

        if (GameLaunchConfig.StartWithAllRelics)
        {
            for (int i = 0; i < TotalRelics; i++)
                unlocked[i] = true;
        }
        else
        {
            if (startIdx >= 1)
                unlocked[(int)RelicId.VoiChinNga] = true;
            if (startIdx >= 2)
                unlocked[(int)RelicId.GaChinCua] = true;
        }
    }

    void Start()
    {
        ResolvePlayer();

        for (int i = 0; i < TotalRelics; i++)
        {
            if (unlocked[i])
                ApplyPassive((RelicId)i);
        }

        OnProgressChanged?.Invoke(UnlockedCount, TotalRelics);
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool IsUnlocked(RelicId id)
    {
        int idx = (int)id;
        return idx >= 0 && idx < unlocked.Length && unlocked[idx];
    }

    public SummonSkillData GetData(RelicId id)
    {
        if (relicSkills == null) return null;
        for (int i = 0; i < relicSkills.Length; i++)
        {
            if (relicSkills[i] != null && relicSkills[i].id == id)
                return relicSkills[i];
        }
        int idx = (int)id;
        return idx >= 0 && idx < relicSkills.Length ? relicSkills[idx] : null;
    }

    public bool Unlock(RelicId id, bool silent = false)
    {
        return UnlockInternal(id, silent);
    }

    bool UnlockInternal(RelicId id, bool silent)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= unlocked.Length) return false;
        if (unlocked[idx]) return false;

        unlocked[idx] = true;
        ApplyPassive(id);

        SummonSkillData data = GetData(id);
        if (!silent)
            OnRelicUnlocked?.Invoke(id, data);
        OnProgressChanged?.Invoke(UnlockedCount, TotalRelics);
        return true;
    }

    void ApplyPassive(RelicId id)
    {
        int idx = (int)id;
        if (idx < 0 || idx >= passiveApplied.Length || passiveApplied[idx]) return;

        ResolvePlayer();
        passiveApplied[idx] = true;

        switch (id)
        {
            case RelicId.VoiChinNga:
                if (playerHealth != null)
                    playerHealth.IncreaseMaxHealth(15, healDelta: true);
                break;
            case RelicId.GaChinCua:
                if (playerModifiers != null)
                    playerModifiers.relicEnergyGainBonus += 0.15f;
                break;
            case RelicId.NguaChinHongMao:
                if (playerModifiers != null)
                    playerModifiers.relicMoveSpeedBonus += 0.08f;
                break;
        }
    }

    void ResolvePlayer()
    {
        if (playerHealth != null && playerModifiers != null) return;

        Transform p = LevelManager.Instance != null ? LevelManager.Instance.player : null;
        if (p == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go == null) go = GameObject.Find("SonTinh");
            if (go != null) p = go.transform;
        }
        if (p == null) return;

        if (playerHealth == null) playerHealth = p.GetComponent<Health>();
        if (playerModifiers == null) playerModifiers = p.GetComponent<PlayerModifiers>();
    }
}
