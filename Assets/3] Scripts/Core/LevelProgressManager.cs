using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Manages 4 save slots (A, B, C, D) stored as CSV files, tracking stage progress, ranks, enemy kills, deaths, game overs, and playtime
public static class LevelProgressManager
{
    #region Data Model & State
    /// <summary>Visual and progression state for a Level or Stage card on Stage Select.</summary>
    public enum CardProgressState
    {
        Locked,
        UnlockedIncomplete,
        RankD,
        RankC,
        RankB,
        RankA,
        RankS
    }

    /// <summary>Represents one stage row in a save slot CSV (level, stage letter, scene name, unlock/completion state, best score, best rank, and thresholds).</summary>
    public class StageEntry
    {
        public string StageCode;
        public int Level;
        public string Stage;
        public string SceneName;
        public bool Unlocked;
        public bool Completed;
        public int BestScore;
        public string BestRank;
        public int RankD;
        public int RankC;
        public int RankB;
        public int RankA;
        public int RankS;

        /// <summary>Creates a deep copy of this stage entry.</summary>
        public StageEntry Clone()
        {
            return (StageEntry)MemberwiseClone();
        }
    }

    /// <summary>Holds all persistent data for a single save slot (A, B, C, or D).</summary>
    public class SaveSlotData
    {
        public char SlotId;
        public string StartDate;
        public long LastPlayedUtcTicks;
        public int TotalDeaths;
        public int TotalGameOvers;
        public double TotalPlaytimeSeconds;
        public Dictionary<string, int> EnemyKills = new Dictionary<string, int>();
        public List<StageEntry> Stages = new List<StageEntry>();
    }

    /// <summary>Canonical enemy roster (asset key and display name) tracked in every save file.</summary>
    public static readonly (string Key, string DisplayName)[] CanonicalEnemies =
    {
        ("Enemy_Training_Drone", "Training Drone"),
        ("Enemy_WWII_Plane",     "WWII Plane"),
        ("Enemy_APE_Drone",      "A.P.E. Drone"),
        ("Enemy_APE_Pilot",      "A.P.E. Pilot"),
        ("Enemy_APE_Bomber",     "A.P.E. Bomber"),
        ("Enemy_APE_Enforcer",   "A.P.E. Enforcer"),
        ("Enemy_ACE_Pilot",      "A.C.E. Pilot"),
        ("Enemy_ACE_Enforcer",   "A.C.E. Enforcer"),
    };

    public static readonly char[] AllSlotIds = { 'A', 'B', 'C', 'D' };

    private static char activeSlotId = '\0';
    private static SaveSlotData activeData;
    private static float unsavedPlaytimeBuffer;

    /// <summary>Resets cached static state when entering Play Mode (supports disabled Domain Reload).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeSlotId = '\0';
        activeData = null;
        unsavedPlaytimeBuffer = 0f;
        PendingLives = null;
    }

    /// <summary>Optional remaining lives carried across scene reloads (null starts with default starting lives).</summary>
    public static int? PendingLives { get; set; }

    /// <summary>Currently active save slot letter ('A'..'D'), or '\0' when running an unsaved editor test session.</summary>
    public static char ActiveSlotId => activeSlotId;
    #endregion

    #region Save Slot Management (A..D)
    /// <summary>Returns the CSV file path for the given slot ('A'..'D').</summary>
    public static string GetSlotCsvPath(char slotId)
    {
        char upper = char.ToUpperInvariant(slotId);
        return Path.Combine(Application.persistentDataPath, $"SaveSlot_{upper}.csv");
    }

    /// <summary>Returns true if a save CSV exists on disk for the given slot ('A'..'D').</summary>
    public static bool SlotExists(char slotId)
    {
        return File.Exists(GetSlotCsvPath(slotId));
    }

    /// <summary>Returns true if at least one of the 4 save slots ('A'..'D') has a save file.</summary>
    public static bool HasAnySave()
    {
        for (int i = 0; i < AllSlotIds.Length; i++)
        {
            if (SlotExists(AllSlotIds[i]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Returns the slot letter ('A'..'D') with the most recent LastPlayedUtcTicks, or '\0' if no saves exist.</summary>
    public static char GetMostRecentSlot()
    {
        char bestSlot = '\0';
        long bestTicks = long.MinValue;

        for (int i = 0; i < AllSlotIds.Length; i++)
        {
            char slot = AllSlotIds[i];
            if (!SlotExists(slot))
            {
                continue;
            }

            SaveSlotData data = ReadSlotFromDisk(slot);
            if (data != null && data.LastPlayedUtcTicks >= bestTicks)
            {
                bestTicks = data.LastPlayedUtcTicks;
                bestSlot = slot;
            }
        }

        return bestSlot;
    }

    /// <summary>Loads and returns a snapshot of the given slot's save data from disk, or null if the slot is empty.</summary>
    public static SaveSlotData LoadSlotPreview(char slotId)
    {
        char upper = char.ToUpperInvariant(slotId);
        if (activeData != null && activeSlotId == upper)
        {
            FlushPlaytimeIfDirty();
            return CloneSlotData(activeData, upper);
        }

        if (!SlotExists(upper))
        {
            return null;
        }

        return ReadSlotFromDisk(upper);
    }

    /// <summary>Creates a brand-new save in the given slot ('A'..'D'), sets it as active, and writes its CSV to disk.</summary>
    public static void CreateNewSave(char slotId)
    {
        char upper = char.ToUpperInvariant(slotId);
        activeSlotId = upper;
        activeData = CreateBlankSlotData(upper);
        unsavedPlaytimeBuffer = 0f;
        PendingLives = null;
        WriteSlotToDisk(activeData);
    }

    /// <summary>Loads an existing slot ('A'..'D') as the active session slot and updates its last-played timestamp.</summary>
    public static bool SelectActiveSlot(char slotId)
    {
        char upper = char.ToUpperInvariant(slotId);
        if (!SlotExists(upper))
        {
            return false;
        }

        activeData = ReadSlotFromDisk(upper) ?? CreateBlankSlotData(upper);
        activeSlotId = upper;
        activeData.LastPlayedUtcTicks = DateTime.UtcNow.Ticks;
        unsavedPlaytimeBuffer = 0f;
        PendingLives = null;
        WriteSlotToDisk(activeData);
        return true;
    }

    /// <summary>Copies all save data from sourceSlot into targetSlot (creating or overwriting targetSlot's CSV).</summary>
    public static bool CopySlot(char sourceSlot, char targetSlot)
    {
        char src = char.ToUpperInvariant(sourceSlot);
        char dst = char.ToUpperInvariant(targetSlot);
        SaveSlotData srcData = LoadSlotPreview(src);
        if (srcData == null)
        {
            return false;
        }

        SaveSlotData copied = CloneSlotData(srcData, dst);
        copied.LastPlayedUtcTicks = DateTime.UtcNow.Ticks;
        WriteSlotToDisk(copied);

        if (activeSlotId == dst)
        {
            activeData = copied;
        }
        return true;
    }

    /// <summary>Permanently deletes the save CSV for the given slot ('A'..'D').</summary>
    public static void DeleteSlot(char slotId)
    {
        char upper = char.ToUpperInvariant(slotId);
        string path = GetSlotCsvPath(upper);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("LevelProgressManager: Failed to delete slot " + upper + ". " + ex.Message);
        }

        if (activeSlotId == upper)
        {
            activeSlotId = '\0';
            activeData = null;
            unsavedPlaytimeBuffer = 0f;
        }
    }

    /// <summary>Ensures activeData is ready (auto-selecting the most recent slot if available, or an in-memory session for direct Editor scene launches).</summary>
    public static void EnsureLoaded()
    {
        if (activeData != null)
        {
            return;
        }

        char recent = GetMostRecentSlot();
        if (recent != '\0')
        {
            activeSlotId = recent;
            activeData = ReadSlotFromDisk(recent) ?? CreateBlankSlotData(recent);
            return;
        }

        // In-memory fallback when launching a gameplay scene directly in the Editor with 0 save files on disk
        activeSlotId = '\0';
        activeData = CreateBlankSlotData('A');
    }

    /// <summary>Saves the active slot to disk if an active slot has been created/selected.</summary>
    public static void Save()
    {
        if (activeData == null || activeSlotId == '\0')
        {
            return;
        }

        activeData.LastPlayedUtcTicks = DateTime.UtcNow.Ticks;
        WriteSlotToDisk(activeData);
    }
    #endregion

    #region Lifetime Stats & Summary Helpers
    /// <summary>Accumulates active gameplay seconds (flushed to disk whenever Save or FlushPlaytimeIfDirty runs).</summary>
    public static void AddPlaytime(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
        {
            return;
        }

        EnsureLoaded();
        activeData.TotalPlaytimeSeconds += deltaSeconds;
        unsavedPlaytimeBuffer += deltaSeconds;
        if (unsavedPlaytimeBuffer >= 10f)
        {
            unsavedPlaytimeBuffer = 0f;
            Save();
        }
    }

    /// <summary>Flushes any buffered playtime to the active save slot CSV.</summary>
    public static void FlushPlaytimeIfDirty()
    {
        if (unsavedPlaytimeBuffer > 0f)
        {
            unsavedPlaytimeBuffer = 0f;
            Save();
        }
    }

    /// <summary>Increments the active save's lifetime kill counter for the given EnemyDefinition.</summary>
    public static void RecordEnemyKill(EnemyDefinition definition)
    {
        if (definition == null)
        {
            return;
        }

        EnsureLoaded();
        string key = definition.name;
        activeData.EnemyKills.TryGetValue(key, out int count);
        activeData.EnemyKills[key] = count + 1;
    }

    /// <summary>Increments the active save's lifetime death counter and saves to disk.</summary>
    public static void RecordDeath()
    {
        EnsureLoaded();
        activeData.TotalDeaths++;
        unsavedPlaytimeBuffer = 0f;
        Save();
    }

    /// <summary>Increments the active save's lifetime Game Over counter and saves to disk.</summary>
    public static void RecordGameOver()
    {
        EnsureLoaded();
        activeData.TotalGameOvers++;
        unsavedPlaytimeBuffer = 0f;
        Save();
    }

    /// <summary>Formats a duration in seconds as 0h00m00s.</summary>
    public static string FormatPlaytime(double totalSeconds)
    {
        long whole = Math.Max(0L, (long)Math.Floor(totalSeconds));
        long hours = whole / 3600L;
        long minutes = (whole % 3600L) / 60L;
        long seconds = whole % 60L;
        return $"{hours}h{minutes:00}m{seconds:00}s";
    }

    /// <summary>Computes overall stage completion percentage (0..100), overall rating (S..D), and S-Rank mastery percentage (0..100) for a save slot.</summary>
    public static void ComputeSlotSummary(SaveSlotData data, out int completionPercent, out string overallRating, out int sRankMasteryPercent)
    {
        if (data == null || data.Stages == null || data.Stages.Count == 0)
        {
            completionPercent = 0;
            overallRating = "D";
            sRankMasteryPercent = 0;
            return;
        }

        int total = data.Stages.Count;
        int completed = 0;
        int sCount = 0;
        int rankSum = 0;

        for (int i = 0; i < total; i++)
        {
            StageEntry s = data.Stages[i];
            if (!s.Completed)
            {
                continue;
            }

            completed++;
            int r = Mathf.Max(1, RankOrder(s.BestRank));
            rankSum += r;
            if (r == 5)
            {
                sCount++;
            }
        }

        completionPercent = Mathf.RoundToInt(completed * 100f / total);
        sRankMasteryPercent = Mathf.RoundToInt(sCount * 100f / total);

        if (completed == 0)
        {
            overallRating = "D";
        }
        else
        {
            int avgOrder = Mathf.Clamp(Mathf.RoundToInt((float)rankSum / completed), 1, 5);
            overallRating = avgOrder switch
            {
                5 => "S",
                4 => "A",
                3 => "B",
                2 => "C",
                _ => "D"
            };
        }
    }
    #endregion

    #region Stage Queries & Progression
    /// <summary>Returns the StageCode (e.g. L1SA) matching the currently active Unity scene.</summary>
    public static string GetCurrentStageCode()
    {
        EnsureLoaded();
        string sceneName = SceneManager.GetActiveScene().name;
        for (int i = 0; i < activeData.Stages.Count; i++)
        {
            if (string.Equals(activeData.Stages[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                return activeData.Stages[i].StageCode;
            }
        }
        return "L1SA";
    }

    /// <summary>Returns the 1-based Level number (1, 2, or 3) for the active Unity scene.</summary>
    public static int GetCurrentLevelNumber()
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, GetCurrentStageCode());
        return entry != null ? entry.Level : 1;
    }

    /// <summary>Returns whether the given StageCode (e.g. L1SB) is currently unlocked.</summary>
    public static bool IsStageUnlocked(string stageCode)
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, stageCode);
        return entry != null && entry.Unlocked;
    }

    /// <summary>Calculates the D/C/B/A/S rating for a score on the given stage using its per-stage score thresholds.</summary>
    public static string CalculateRank(string stageCode, int score)
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, stageCode);
        return entry != null ? CalculateRankForEntry(entry, score) : "D";
    }

    /// <summary>Returns the saved best rank ("S".."D") for a single stage, or empty string if the stage is incomplete.</summary>
    public static string GetStageBestRank(string stageCode)
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, stageCode);
        if (entry == null || !entry.Completed)
        {
            return string.Empty;
        }
        return string.IsNullOrEmpty(entry.BestRank) ? "D" : entry.BestRank;
    }

    /// <summary>Returns the minimum rank ("S".."D") across all 3 stages of a Level once all 3 are completed, or empty string if any stage is incomplete.</summary>
    public static string GetLevelBestRank(int levelNumber)
    {
        EnsureLoaded();
        bool foundAny = false;
        int lowestRankOrder = 5;

        for (int i = 0; i < activeData.Stages.Count; i++)
        {
            StageEntry e = activeData.Stages[i];
            if (e.Level != levelNumber)
            {
                continue;
            }

            foundAny = true;
            if (!e.Completed)
            {
                return string.Empty;
            }

            int r = Mathf.Max(1, RankOrder(e.BestRank));
            if (r < lowestRankOrder)
            {
                lowestRankOrder = r;
            }
        }

        if (!foundAny)
        {
            return string.Empty;
        }

        return lowestRankOrder switch
        {
            5 => "S",
            4 => "A",
            3 => "B",
            2 => "C",
            _ => "D"
        };
    }

    /// <summary>Returns the visual progression state (Locked, UnlockedIncomplete, or RankD..RankS) for a single stage.</summary>
    public static CardProgressState GetStageCardState(string stageCode)
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, stageCode);
        if (entry == null || !entry.Unlocked)
        {
            return CardProgressState.Locked;
        }
        if (!entry.Completed)
        {
            return CardProgressState.UnlockedIncomplete;
        }
        return RankToCardState(entry.BestRank);
    }

    /// <summary>Returns the visual progression state for a Level (1..3) based on its A/B/C stages.</summary>
    public static CardProgressState GetLevelCardState(int levelNumber)
    {
        EnsureLoaded();
        bool anyUnlocked = false;
        bool allCompleted = true;
        int lowestRankOrder = 5;

        for (int i = 0; i < activeData.Stages.Count; i++)
        {
            StageEntry e = activeData.Stages[i];
            if (e.Level != levelNumber)
            {
                continue;
            }
            if (e.Unlocked)
            {
                anyUnlocked = true;
            }
            if (!e.Completed)
            {
                allCompleted = false;
            }
            else
            {
                int r = RankOrder(e.BestRank);
                if (r < lowestRankOrder)
                {
                    lowestRankOrder = r;
                }
            }
        }

        if (!anyUnlocked)
        {
            return CardProgressState.Locked;
        }
        if (!allCompleted)
        {
            return CardProgressState.UnlockedIncomplete;
        }
        return lowestRankOrder switch
        {
            5 => CardProgressState.RankS,
            4 => CardProgressState.RankA,
            3 => CardProgressState.RankB,
            2 => CardProgressState.RankC,
            _ => CardProgressState.RankD
        };
    }

    /// <summary>Marks a stage completed, records its best score and rank, unlocks the next stage in sequence, and saves the CSV.</summary>
    public static string CompleteStage(string stageCode, int stageTotalScore)
    {
        EnsureLoaded();
        int idx = FindIndexByCode(activeData.Stages, stageCode);
        if (idx < 0)
        {
            return null;
        }

        StageEntry current = activeData.Stages[idx];
        current.Unlocked = true;
        current.Completed = true;
        string achievedRank = CalculateRankForEntry(current, stageTotalScore);
        if (stageTotalScore > current.BestScore || string.IsNullOrEmpty(current.BestRank))
        {
            current.BestScore = Mathf.Max(current.BestScore, stageTotalScore);
            if (RankOrder(achievedRank) >= RankOrder(current.BestRank))
            {
                current.BestRank = achievedRank;
            }
        }

        string nextScene = null;
        if (idx + 1 < activeData.Stages.Count)
        {
            StageEntry next = activeData.Stages[idx + 1];
            next.Unlocked = true;
            nextScene = next.SceneName;
        }

        unsavedPlaytimeBuffer = 0f;
        Save();
        return nextScene;
    }

    /// <summary>Resets Stage B and Stage C of the given level back to locked on Game Over, keeping Stage A unlocked.</summary>
    public static void ResetLevelStageProgress(int levelNumber)
    {
        EnsureLoaded();
        for (int i = 0; i < activeData.Stages.Count; i++)
        {
            StageEntry e = activeData.Stages[i];
            if (e.Level != levelNumber)
            {
                continue;
            }

            if (string.Equals(e.Stage, "A", StringComparison.OrdinalIgnoreCase))
            {
                e.Unlocked = true;
                e.Completed = false;
            }
            else
            {
                e.Unlocked = false;
                e.Completed = false;
            }
        }

        unsavedPlaytimeBuffer = 0f;
        Save();
    }

    /// <summary>Returns the scene name for Stage A of the given level number.</summary>
    public static string GetLevelStageASceneName(int levelNumber)
    {
        EnsureLoaded();
        for (int i = 0; i < activeData.Stages.Count; i++)
        {
            StageEntry e = activeData.Stages[i];
            if (e.Level == levelNumber && string.Equals(e.Stage, "A", StringComparison.OrdinalIgnoreCase))
            {
                return e.SceneName;
            }
        }
        return "Level_One_Stage_A";
    }

    /// <summary>Returns the Unity scene name mapped to the given StageCode (e.g. L2SB -> Level_Two_Stage_B).</summary>
    public static string GetStageSceneName(string stageCode)
    {
        EnsureLoaded();
        StageEntry entry = FindByCode(activeData.Stages, stageCode);
        return entry != null ? entry.SceneName : "Level_One_Stage_A";
    }

    /// <summary>Returns the next stage's scene name after stageCode, or null if it is the final stage.</summary>
    public static string GetNextStageSceneName(string stageCode)
    {
        EnsureLoaded();
        int idx = FindIndexByCode(activeData.Stages, stageCode);
        if (idx >= 0 && idx + 1 < activeData.Stages.Count)
        {
            return activeData.Stages[idx + 1].SceneName;
        }
        return null;
    }
    #endregion

    #region CSV Serialization & Helpers
    /// <summary>Reads a SaveSlotData object from SaveSlot_{slotId}.csv on disk.</summary>
    private static SaveSlotData ReadSlotFromDisk(char slotId)
    {
        string path = GetSlotCsvPath(slotId);
        if (!File.Exists(path))
        {
            return null;
        }

        SaveSlotData data = CreateBlankSlotData(slotId);
        try
        {
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("StageCode,", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] cols = line.Split(',');
                if (cols[0].Equals("#Meta", StringComparison.OrdinalIgnoreCase) && cols.Length >= 3)
                {
                    string key = cols[1].Trim();
                    string val = cols[2].Trim();
                    if (key == "StartDate")
                    {
                        data.StartDate = val;
                    }
                    else if (key == "LastPlayedUtcTicks" && long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                    {
                        data.LastPlayedUtcTicks = ticks;
                    }
                    else if (key == "TotalDeaths" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int deaths))
                    {
                        data.TotalDeaths = deaths;
                    }
                    else if (key == "TotalGameOvers" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int gos))
                    {
                        data.TotalGameOvers = gos;
                    }
                    else if (key == "TotalPlaytimeSeconds" && double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double secs))
                    {
                        data.TotalPlaytimeSeconds = secs;
                    }
                    continue;
                }

                if (cols[0].Equals("#Kills", StringComparison.OrdinalIgnoreCase) && cols.Length >= 3)
                {
                    string enemyKey = cols[1].Trim();
                    if (int.TryParse(cols[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int kCount))
                    {
                        data.EnemyKills[enemyKey] = kCount;
                    }
                    continue;
                }

                if (cols.Length >= 6)
                {
                    StageEntry entry = FindByCode(data.Stages, cols[0].Trim());
                    if (entry == null)
                    {
                        continue;
                    }

                    if (bool.TryParse(cols[4].Trim(), out bool unlocked))
                    {
                        entry.Unlocked = unlocked;
                    }
                    if (bool.TryParse(cols[5].Trim(), out bool completed))
                    {
                        entry.Completed = completed;
                    }
                    if (cols.Length >= 7 && int.TryParse(cols[6].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int bestScore))
                    {
                        entry.BestScore = bestScore;
                    }
                    if (cols.Length >= 8)
                    {
                        entry.BestRank = cols[7].Trim();
                    }
                    else if (entry.Completed)
                    {
                        entry.BestRank = CalculateRankForEntry(entry, entry.BestScore);
                    }
                }
            }

            StageEntry l1sa = FindByCode(data.Stages, "L1SA");
            if (l1sa != null)
            {
                l1sa.Unlocked = true;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("LevelProgressManager: Failed reading slot " + slotId + ". " + ex.Message);
        }

        return data;
    }

    /// <summary>Writes a SaveSlotData object to SaveSlot_{SlotId}.csv on disk.</summary>
    private static void WriteSlotToDisk(SaveSlotData data)
    {
        if (data == null)
        {
            return;
        }

        try
        {
            string path = GetSlotCsvPath(data.SlotId);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("#Meta,StartDate,").AppendLine(data.StartDate ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            sb.Append("#Meta,LastPlayedUtcTicks,").AppendLine(data.LastPlayedUtcTicks.ToString(CultureInfo.InvariantCulture));
            sb.Append("#Meta,TotalDeaths,").AppendLine(data.TotalDeaths.ToString(CultureInfo.InvariantCulture));
            sb.Append("#Meta,TotalGameOvers,").AppendLine(data.TotalGameOvers.ToString(CultureInfo.InvariantCulture));
            sb.Append("#Meta,TotalPlaytimeSeconds,").AppendLine(data.TotalPlaytimeSeconds.ToString("F2", CultureInfo.InvariantCulture));

            for (int i = 0; i < CanonicalEnemies.Length; i++)
            {
                string key = CanonicalEnemies[i].Key;
                data.EnemyKills.TryGetValue(key, out int cnt);
                sb.Append("#Kills,").Append(key).Append(',').Append(cnt.ToString(CultureInfo.InvariantCulture)).AppendLine();
            }

            sb.AppendLine("StageCode,Level,Stage,SceneName,Unlocked,Completed,BestScore,BestRank");
            for (int i = 0; i < data.Stages.Count; i++)
            {
                StageEntry e = data.Stages[i];
                sb.Append(e.StageCode).Append(',')
                  .Append(e.Level).Append(',')
                  .Append(e.Stage).Append(',')
                  .Append(e.SceneName).Append(',')
                  .Append(e.Unlocked ? "true" : "false").Append(',')
                  .Append(e.Completed ? "true" : "false").Append(',')
                  .Append(e.BestScore).Append(',')
                  .Append(e.BestRank ?? string.Empty).AppendLine();
            }

            File.WriteAllText(path, sb.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogWarning("LevelProgressManager: Failed writing slot " + data.SlotId + ". " + ex.Message);
        }
    }

    /// <summary>Creates a fresh SaveSlotData initialized with today's StartDate, 0 stats, and only L1SA unlocked.</summary>
    private static SaveSlotData CreateBlankSlotData(char slotId)
    {
        SaveSlotData data = new SaveSlotData
        {
            SlotId = char.ToUpperInvariant(slotId),
            StartDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            LastPlayedUtcTicks = DateTime.UtcNow.Ticks,
            TotalDeaths = 0,
            TotalGameOvers = 0,
            TotalPlaytimeSeconds = 0.0,
            Stages = CreateDefaultStageEntries()
        };

        for (int i = 0; i < CanonicalEnemies.Length; i++)
        {
            data.EnemyKills[CanonicalEnemies[i].Key] = 0;
        }

        return data;
    }

    /// <summary>Creates an independent deep clone of a SaveSlotData under a target slot letter.</summary>
    private static SaveSlotData CloneSlotData(SaveSlotData source, char targetSlotId)
    {
        SaveSlotData copy = new SaveSlotData
        {
            SlotId = char.ToUpperInvariant(targetSlotId),
            StartDate = source.StartDate,
            LastPlayedUtcTicks = source.LastPlayedUtcTicks,
            TotalDeaths = source.TotalDeaths,
            TotalGameOvers = source.TotalGameOvers,
            TotalPlaytimeSeconds = source.TotalPlaytimeSeconds,
            EnemyKills = new Dictionary<string, int>(source.EnemyKills),
            Stages = new List<StageEntry>(source.Stages.Count)
        };

        for (int i = 0; i < source.Stages.Count; i++)
        {
            copy.Stages.Add(source.Stages[i].Clone());
        }

        return copy;
    }

    /// <summary>Finds a stage entry in a list by its code (e.g. L1SA).</summary>
    private static StageEntry FindByCode(List<StageEntry> list, string stageCode)
    {
        int idx = FindIndexByCode(list, stageCode);
        return idx >= 0 ? list[idx] : null;
    }

    /// <summary>Finds the index of a stage entry in a list by its code.</summary>
    private static int FindIndexByCode(List<StageEntry> list, string stageCode)
    {
        if (list == null || string.IsNullOrEmpty(stageCode))
        {
            return -1;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].StageCode, stageCode, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Computes D..S rank for a StageEntry using its custom per-stage score thresholds.</summary>
    private static string CalculateRankForEntry(StageEntry e, int score)
    {
        if (score >= e.RankS)
        {
            return "S";
        }
        if (score >= e.RankA)
        {
            return "A";
        }
        if (score >= e.RankB)
        {
            return "B";
        }
        if (score >= e.RankC)
        {
            return "C";
        }
        return "D";
    }

    /// <summary>Maps a rank string (D..S) to its corresponding CardProgressState.</summary>
    private static CardProgressState RankToCardState(string rank)
    {
        return rank switch
        {
            "S" => CardProgressState.RankS,
            "A" => CardProgressState.RankA,
            "B" => CardProgressState.RankB,
            "C" => CardProgressState.RankC,
            _ => CardProgressState.RankD
        };
    }

    /// <summary>Returns a comparable numeric order for rank strings (D=1..S=5).</summary>
    private static int RankOrder(string rank)
    {
        return rank switch
        {
            "S" => 5,
            "A" => 4,
            "B" => 3,
            "C" => 2,
            "D" => 1,
            _ => 0
        };
    }

    /// <summary>Builds the default progression table with per-stage rating thresholds and only L1SA unlocked.</summary>
    private static List<StageEntry> CreateDefaultStageEntries()
    {
        return new List<StageEntry>
        {
            new StageEntry { StageCode = "L1SA", Level = 1, Stage = "A", SceneName = "Level_One_Stage_A",   Unlocked = true,  Completed = false, BestScore = 0, BestRank = "", RankD = 1000, RankC = 2000, RankB = 3200, RankA = 4500, RankS = 5800 },
            new StageEntry { StageCode = "L1SB", Level = 1, Stage = "B", SceneName = "Level_One_Stage_B",   Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 1200, RankC = 2400, RankB = 3800, RankA = 5200, RankS = 6800 },
            new StageEntry { StageCode = "L1SC", Level = 1, Stage = "C", SceneName = "Level_One_Stage_C",   Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 1500, RankC = 3000, RankB = 4600, RankA = 6200, RankS = 8000 },
            new StageEntry { StageCode = "L2SA", Level = 2, Stage = "A", SceneName = "Level_Two_Stage_A",   Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 1800, RankC = 3400, RankB = 5200, RankA = 7000, RankS = 9000 },
            new StageEntry { StageCode = "L2SB", Level = 2, Stage = "B", SceneName = "Level_Two_Stage_B",   Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 2000, RankC = 3800, RankB = 5800, RankA = 7800, RankS = 10000 },
            new StageEntry { StageCode = "L2SC", Level = 2, Stage = "C", SceneName = "Level_Two_Stage_C",   Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 2400, RankC = 4400, RankB = 6600, RankA = 9000, RankS = 11500 },
            new StageEntry { StageCode = "L3SA", Level = 3, Stage = "A", SceneName = "Level_Three_Stage_A", Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 2600, RankC = 4800, RankB = 7200, RankA = 9800, RankS = 12500 },
            new StageEntry { StageCode = "L3SB", Level = 3, Stage = "B", SceneName = "Level_Three_Stage_B", Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 3000, RankC = 5400, RankB = 8200, RankA = 11000, RankS = 14000 },
            new StageEntry { StageCode = "L3SC", Level = 3, Stage = "C", SceneName = "Level_Three_Stage_C", Unlocked = false, Completed = false, BestScore = 0, BestRank = "", RankD = 3500, RankC = 6400, RankB = 9600, RankA = 13000, RankS = 16500 },
        };
    }
    #endregion
}
