#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

// Syncs Assets/7] Definitions/EnemyStats.csv into all matching EnemyDefinition ScriptableObjects
public static class EnemyStatsCsvImporter
{
    private const string CsvAssetPath = "Assets/7] Definitions/EnemyStats.csv";
    private const string DefinitionsFolder = "Assets/7] Definitions";
    private const string PrefabsFolder = "Assets/2] Prefabs";

    /// <summary>Reads EnemyStats.csv and updates all matching EnemyDefinition assets in Assets/7] Definitions.</summary>
    [MenuItem("TimePlanes/Sync Enemy Stats from CSV")]
    public static void SyncFromCsv()
    {
        if (!File.Exists(CsvAssetPath))
        {
            Debug.LogError($"[EnemyStatsCsvImporter] Could not find CSV at {CsvAssetPath}");
            return;
        }

        string[] lines = File.ReadAllLines(CsvAssetPath);
        if (lines.Length < 2)
        {
            Debug.LogWarning("[EnemyStatsCsvImporter] CSV has no data rows.");
            return;
        }

        int updated = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            string[] cols = line.Split(',');
            if (cols.Length < 24)
            {
                Debug.LogWarning($"[EnemyStatsCsvImporter] Skipping row {i + 1}: expected 24 columns, got {cols.Length}.");
                continue;
            }

            string enemyId = cols[0].Trim();
            string assetPath = $"{DefinitionsFolder}/{enemyId}.asset";
            EnemyDefinition def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(assetPath);
            if (def == null)
            {
                Debug.LogWarning($"[EnemyStatsCsvImporter] EnemyDefinition not found: {assetPath}");
                continue;
            }

            def.displayName = cols[1].Trim();
            def.scoreValue = ParseInt(cols[2], 100);
            def.existsInPast = ParseBool(cols[3], true);
            def.existsInFuture = ParseBool(cols[4], true);
            def.alternateTimelinePrefab = LoadPrefabByName(cols[5].Trim());

            def.pastStats = new EnemyTimelineStats
            {
                maxHP = ParseInt(cols[6], 1),
                maxShield = ParseInt(cols[7], 0),
                moveSpeed = ParseFloat(cols[8], 3.2f),
                bulletPrefab = LoadPrefabByName(cols[9].Trim()),
                fireRate = ParseFloat(cols[10], 0f),
                bulletSpeed = ParseFloat(cols[11], 4.5f),
                bulletDamage = ParseInt(cols[12], 10),
                firePattern = ParsePattern(cols[13]),
                burstCount = Mathf.Max(1, ParseInt(cols[14], 1))
            };

            def.futureStats = new EnemyTimelineStats
            {
                maxHP = ParseInt(cols[15], 1),
                maxShield = ParseInt(cols[16], 0),
                moveSpeed = ParseFloat(cols[17], 3.6f),
                bulletPrefab = LoadPrefabByName(cols[18].Trim()),
                fireRate = ParseFloat(cols[19], 0f),
                bulletSpeed = ParseFloat(cols[20], 4.8f),
                bulletDamage = ParseInt(cols[21], 10),
                firePattern = ParsePattern(cols[22]),
                burstCount = Mathf.Max(1, ParseInt(cols[23], 1))
            };

            // Keep top-level fallback fields in sync with primary timeline
            EnemyTimelineStats primary = def.existsInFuture ? def.futureStats : def.pastStats;
            def.maxHP = Mathf.Max(1, primary.maxHP);
            def.moveSpeed = primary.moveSpeed > 0f ? primary.moveSpeed : 3.2f;

            EditorUtility.SetDirty(def);
            updated++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[EnemyStatsCsvImporter] Synced {updated} EnemyDefinition assets from {CsvAssetPath}.");
    }

    /// <summary>Loads a prefab from Assets/2] Prefabs by name, or returns null if blank.</summary>
    private static GameObject LoadPrefabByName(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName))
        {
            return null;
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{prefabName}.prefab");
    }

    /// <summary>Parses an invariant-culture integer from a CSV cell, returning fallback on failure.</summary>
    private static int ParseInt(string s, int fallback)
    {
        return int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }

    /// <summary>Parses an invariant-culture float from a CSV cell, returning fallback on failure.</summary>
    private static float ParseFloat(string s, float fallback)
    {
        return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }

    /// <summary>Parses a boolean from a CSV cell, returning fallback on failure.</summary>
    private static bool ParseBool(string s, bool fallback)
    {
        return bool.TryParse(s.Trim(), out bool v) ? v : fallback;
    }

    /// <summary>Parses an EnemyFirePattern enum value from a CSV cell, defaulting to Aimed.</summary>
    private static EnemyFirePattern ParsePattern(string s)
    {
        return Enum.TryParse(s.Trim(), true, out EnemyFirePattern p) ? p : EnemyFirePattern.Aimed;
    }
}
#endif
