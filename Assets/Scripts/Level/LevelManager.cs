using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Điều phối màn chơi: sinh prefab màn hiện tại, đặt Player & Camera, tăng máu quái +10% mỗi màn,
/// phát sự kiện ZoneCleared / BossDefeated cho UpgradeManager và GameManager.
/// </summary>
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    public LevelRoot[] levelPrefabs;
    public Transform player;
    public float enemyHealthGrowthPerLevel = 0.1f;
    [Tooltip("Chỉ số màn bắt đầu (0 = Màn 1). Luôn đặt về 0 khi hoàn tất kiểm thử.")]
    public int startLevel = 0;

    public int CurrentLevelIndex { get; private set; }
    public LevelRoot CurrentLevel { get; private set; }
    public bool AllLevelsCompleted { get; private set; }
    public bool HasCheckpoint { get; private set; }
    public Vector3 ActiveCheckpointPos { get; private set; }
    public int ActiveCheckpointIndex { get; private set; } = -1;
    public float EnemyHealthMultiplier => 1f + CurrentLevelIndex * enemyHealthGrowthPerLevel;

    public event Action<int, int> LevelLoaded;
    public event Action<EncounterZone> ZoneCleared;
    public event Action BossDefeated;

    readonly List<(EncounterZone zone, Action handler)> zoneSubscriptions = new List<(EncounterZone, Action)>();

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (levelPrefabs != null && levelPrefabs.Length > 0)
        {
            int initial = GameLaunchConfig.UseLaunchLevel ? GameLaunchConfig.StartLevelIndex : startLevel;
            LoadLevel(Mathf.Clamp(initial, 0, levelPrefabs.Length - 1));
        }
    }

    void OnDestroy()
    {
        UnsubscribeZones();
        if (Instance == this)
            Instance = null;
    }

    public void LoadLevel(int index)
    {
        if (levelPrefabs == null || index < 0 || index >= levelPrefabs.Length) return;

        UnsubscribeZones();
        ClearCheckpoint();

        if (CurrentLevel != null)
            Destroy(CurrentLevel.gameObject);

        AllLevelsCompleted = false;
        CurrentLevelIndex = index;
        CurrentLevel = Instantiate(levelPrefabs[index]);

        SubscribeZones(CurrentLevel);

        if (player != null && CurrentLevel.playerStart != null)
        {
            player.position = CurrentLevel.playerStart.position;
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        if (CameraController.Instance != null)
        {
            CameraController.Instance.SetBounds(
                CurrentLevel.left,
                CurrentLevel.right,
                CurrentLevel.cameraMinY,
                CurrentLevel.cameraMaxY);
            CameraController.Instance.SnapToTarget();
        }

        AudioManager.PlayMusic("music_level");
        LevelLoaded?.Invoke(CurrentLevelIndex, levelPrefabs.Length);
    }

    public void CompleteLevel()
    {
        int next = CurrentLevelIndex + 1;
        if (levelPrefabs != null && next < levelPrefabs.Length)
        {
            GameLaunchConfig.UnlockLevel(next);
            GameLaunchConfig.StartLevelIndex = next;
            GameLaunchConfig.UseLaunchLevel = true;
            LoadLevel(next);
            return;
        }

        AllLevelsCompleted = true;
    }

    public bool SetCheckpoint(Vector3 pos, int index)
    {
        if (HasCheckpoint && index <= ActiveCheckpointIndex)
            return false;
        HasCheckpoint = true;
        ActiveCheckpointPos = pos;
        ActiveCheckpointIndex = index;
        return true;
    }

    public void ClearCheckpoint()
    {
        HasCheckpoint = false;
        ActiveCheckpointPos = Vector3.zero;
        ActiveCheckpointIndex = -1;
    }

    void SubscribeZones(LevelRoot level)
    {
        if (level == null || level.zones == null) return;
        foreach (EncounterZone z in level.zones)
        {
            if (z == null) continue;
            EncounterZone captured = z;
            Action handler = () => HandleZoneCleared(captured);
            captured.Cleared += handler;
            zoneSubscriptions.Add((captured, handler));
        }
    }

    void UnsubscribeZones()
    {
        foreach (var entry in zoneSubscriptions)
        {
            if (entry.zone != null)
                entry.zone.Cleared -= entry.handler;
        }
        zoneSubscriptions.Clear();
    }

    void HandleZoneCleared(EncounterZone zone)
    {
        ZoneCleared?.Invoke(zone);
        if (zone != null && zone.isBossArena)
        {
            AllLevelsCompleted = true;
            BossDefeated?.Invoke();
        }
    }
}
