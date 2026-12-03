using UnityEngine;

/// <summary>
/// HUD kiểm thử nhanh Tuần 2 bằng OnGUI: hiển thị Máu, Linh Khí và Màn hiện tại ở góc trên trái.
/// </summary>
public class DebugHUD : MonoBehaviour
{
    public Health playerHealth;
    public PlayerEnergy playerEnergy;

    GUIStyle boxStyle;
    GUIStyle labelStyle;
    Texture2D bgTex;

    void Start()
    {
        if (playerHealth == null || playerEnergy == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                if (playerHealth == null) playerHealth = p.GetComponent<Health>();
                if (playerEnergy == null) playerEnergy = p.GetComponent<PlayerEnergy>();
            }
        }
    }

    void OnDestroy()
    {
        if (bgTex != null) Destroy(bgTex);
    }

    void OnGUI()
    {
        if (boxStyle == null)
        {
            bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0.07f, 0.09f, 0.14f, 0.80f));
            bgTex.Apply();

            boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 8, 8),
                normal = { background = bgTex }
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        int hp = playerHealth != null ? playerHealth.CurrentHealth : 0;
        int maxHp = playerHealth != null ? playerHealth.maxHealth : 0;
        int en = playerEnergy != null ? playerEnergy.Current : 0;
        int maxEn = playerEnergy != null ? playerEnergy.maxEnergy : 100;
        bool fullEn = playerEnergy != null && playerEnergy.IsFull;

        int lvl = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelIndex + 1 : 1;
        int totalLvl = LevelManager.Instance != null && LevelManager.Instance.levelPrefabs != null
            ? LevelManager.Instance.levelPrefabs.Length
            : 1;

        GUILayout.BeginArea(new Rect(14, 14, 300, 96), boxStyle);
        GUILayout.Label($"Máu: {hp} / {maxHp}", labelStyle);
        GUILayout.Label(fullEn
            ? $"Linh Khí: {en} / {maxEn} (SẴN SÀNG - K)"
            : $"Linh Khí: {en} / {maxEn}", labelStyle);
        string levelText = LevelManager.Instance != null && LevelManager.Instance.AllLevelsCompleted
            ? $"Màn: {lvl} / {totalLvl} (Hoàn thành!)"
            : $"Màn: {lvl} / {totalLvl}";
        GUILayout.Label(levelText, labelStyle);
        GUILayout.EndArea();
    }
}
