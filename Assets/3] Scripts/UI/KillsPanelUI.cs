using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Populates K.I.A. and M.I.A. grids (all enemy types in Editor, stage-only enemy types in Play Mode) and tracks counts
[ExecuteAlways]
public class KillsPanelUI : MonoBehaviour
{
    public static KillsPanelUI Instance { get; private set; }

    [Header("All Enemy Types (Editor Preview Order)")]
    [SerializeField] private EnemyDefinition[] enemyTypes;

    [Header("Grid Containers (Optional Auto-Find)")]
    [SerializeField] private Transform kiaGrid;
    [SerializeField] private Transform miaGrid;

    private readonly Dictionary<EnemyDefinition, TMP_Text> kiaLabels = new Dictionary<EnemyDefinition, TMP_Text>();
    private readonly Dictionary<EnemyDefinition, TMP_Text> miaLabels = new Dictionary<EnemyDefinition, TMP_Text>();
    private readonly Dictionary<EnemyDefinition, int> kiaCounts = new Dictionary<EnemyDefinition, int>();
    private readonly Dictionary<EnemyDefinition, int> miaCounts = new Dictionary<EnemyDefinition, int>();

#if UNITY_EDITOR
    private bool editorRebuildQueued;
#endif

    /// <summary>Caches singleton reference and auto-finds K.I.A. and M.I.A. grid containers.</summary>
    private void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
        }

        FindGrids();
    }

    /// <summary>Builds the stage-filtered grids in Play Mode, or the full enemy preview in Edit Mode.</summary>
    private void Start()
    {
        if (Application.isPlaying)
        {
            RebuildGrids(GetStageEnemyTypes());
        }
        else
        {
            QueueEditorRebuild();
        }
    }

    /// <summary>Refreshes the Edit Mode preview whenever enabled in the Editor.</summary>
    private void OnEnable()
    {
        FindGrids();
        if (!Application.isPlaying)
        {
            QueueEditorRebuild();
        }
    }

#if UNITY_EDITOR
    /// <summary>Refreshes the Edit Mode preview whenever Inspector fields change.</summary>
    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            QueueEditorRebuild();
        }
    }
#endif

    /// <summary>Rebuilds both K.I.A. and M.I.A. grids using all configured enemy types.</summary>
    [ContextMenu("Rebuild Grids")]
    public void RebuildAllGrids()
    {
        FindGrids();
        RebuildGrids(GetAllConfiguredEnemyTypes());
    }

    /// <summary>Increments the K.I.A. counter when an enemy is killed on-screen.</summary>
    public void RecordKill(EnemyDefinition definition)
    {
        IncrementCounter(definition, kiaCounts, kiaLabels);
    }

    /// <summary>Increments the M.I.A. counter when an enemy escapes off-screen.</summary>
    public void RecordMiss(EnemyDefinition definition)
    {
        IncrementCounter(definition, miaCounts, miaLabels);
    }

    /// <summary>Auto-finds the K.I.A. and M.I.A. grid containers if not assigned.</summary>
    private void FindGrids()
    {
        if (kiaGrid == null)
        {
            kiaGrid = transform.Find("Kills Success Row/Content");
        }
        if (miaGrid == null)
        {
            miaGrid = transform.Find("Kills Failed Row/Content");
        }
    }

    /// <summary>Schedules a safe Edit Mode rebuild on the next editor tick.</summary>
    private void QueueEditorRebuild()
    {
#if UNITY_EDITOR
        if (editorRebuildQueued)
        {
            return;
        }
        editorRebuildQueued = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            editorRebuildQueued = false;
            if (this != null && !Application.isPlaying && gameObject.scene.IsValid())
            {
                FindGrids();
                RebuildGrids(GetAllConfiguredEnemyTypes());
            }
        };
#endif
    }

    /// <summary>Returns all non-null EnemyDefinitions configured in the Inspector.</summary>
    private List<EnemyDefinition> GetAllConfiguredEnemyTypes()
    {
        List<EnemyDefinition> list = new List<EnemyDefinition>();
        if (enemyTypes == null)
        {
            return list;
        }

        for (int i = 0; i < enemyTypes.Length; i++)
        {
            if (enemyTypes[i] != null && !list.Contains(enemyTypes[i]))
            {
                list.Add(enemyTypes[i]);
            }
        }
        return list;
    }

    /// <summary>Finds only the EnemyDefinitions actually used in the current stage's spawners and scene.</summary>
    private List<EnemyDefinition> GetStageEnemyTypes()
    {
        HashSet<EnemyDefinition> used = new HashSet<EnemyDefinition>();

        LevelSpawner[] spawners = FindObjectsByType<LevelSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < spawners.Length; i++)
        {
            spawners[i].CollectEnemyDefinitions(used);
        }

        EnemyScript[] sceneEnemies = FindObjectsByType<EnemyScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneEnemies.Length; i++)
        {
            if (sceneEnemies[i].Definition != null)
            {
                used.Add(sceneEnemies[i].Definition);
            }
        }

        // Preserve Inspector order for known types, then append any extra stage-only types
        List<EnemyDefinition> ordered = new List<EnemyDefinition>();
        if (enemyTypes != null)
        {
            for (int i = 0; i < enemyTypes.Length; i++)
            {
                if (enemyTypes[i] != null && used.Contains(enemyTypes[i]) && !ordered.Contains(enemyTypes[i]))
                {
                    ordered.Add(enemyTypes[i]);
                }
            }
        }

        foreach (EnemyDefinition def in used)
        {
            if (!ordered.Contains(def))
            {
                ordered.Add(def);
            }
        }

        return ordered;
    }

    /// <summary>Populates both K.I.A. and M.I.A. grids with the given list of enemy types.</summary>
    private void RebuildGrids(List<EnemyDefinition> definitions)
    {
        kiaLabels.Clear();
        miaLabels.Clear();
        kiaCounts.Clear();
        miaCounts.Clear();

        PopulateGrid(kiaGrid, definitions, kiaLabels, kiaCounts);
        PopulateGrid(miaGrid, definitions, miaLabels, miaCounts);
    }

    /// <summary>Reuses or clones grid tiles inside a grid container to match the target enemy definitions.</summary>
    private void PopulateGrid(Transform grid, List<EnemyDefinition> definitions, Dictionary<EnemyDefinition, TMP_Text> labelMap, Dictionary<EnemyDefinition, int> countMap)
    {
        if (grid == null || grid.childCount == 0)
        {
            return;
        }

        GameObject template = grid.GetChild(0).gameObject;

        // Ensure we have enough tiles without ever destroying the template
        while (grid.childCount < definitions.Count)
        {
            Instantiate(template, grid);
        }

        // Remove excess tiles beyond what we need (always keeping at least 1 template child)
        int keepCount = Mathf.Max(1, definitions.Count);
        for (int i = grid.childCount - 1; i >= keepCount; i--)
        {
            GameObject extra = grid.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                Destroy(extra);
            }
            else
            {
                DestroyImmediate(extra);
            }
        }

        if (definitions.Count == 0)
        {
            template.SetActive(false);
            return;
        }

        for (int i = 0; i < definitions.Count; i++)
        {
            EnemyDefinition def = definitions[i];
            GameObject tile = grid.GetChild(i).gameObject;
            tile.name = "Tile_" + def.name;
            tile.SetActive(true);

            ApplyTileIcon(tile.transform, def);

            TMP_Text label = tile.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "0";
                labelMap[def] = label;
            }
            countMap[def] = 0;
        }
    }

    /// <summary>Displays a left-Past / right-Future split icon, or the full sprite for single-timeline enemies.</summary>
    private static void ApplyTileIcon(Transform tileRoot, EnemyDefinition def)
    {
        Transform iconTransform = tileRoot.Find("Icon");
        if (iconTransform == null)
        {
            return;
        }

        // Clean any previously generated half-icon children before re-applying
        for (int i = iconTransform.childCount - 1; i >= 0; i--)
        {
            GameObject child = iconTransform.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }

        Image baseImage = iconTransform.GetComponent<Image>();
        bool hasPast = def.existsInPast && def.pastSprite != null;
        bool hasFuture = def.existsInFuture && def.futureSprite != null;

        if (hasPast && hasFuture)
        {
            if (baseImage != null)
            {
                baseImage.enabled = false;
            }

            CreateHalfImage(iconTransform, "PastHalf", def.pastSprite, Image.OriginHorizontal.Left);
            CreateHalfImage(iconTransform, "FutureHalf", def.futureSprite, Image.OriginHorizontal.Right);
        }
        else if (baseImage != null)
        {
            baseImage.enabled = true;
            baseImage.type = Image.Type.Simple;
            baseImage.preserveAspect = true;
            baseImage.color = Color.white;
            baseImage.sprite = hasPast ? def.pastSprite : def.futureSprite;
        }
    }

    /// <summary>Creates a full-stretch child Image clipped horizontally to the left or right half.</summary>
    private static void CreateHalfImage(Transform parent, string objectName, Sprite sprite, Image.OriginHorizontal origin)
    {
        GameObject halfObj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        halfObj.transform.SetParent(parent, false);

        RectTransform rt = halfObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = halfObj.GetComponent<Image>();
        img.sprite = sprite;
        img.color = Color.white;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)origin;
        img.fillAmount = 0.5f;
    }

    /// <summary>Increments a count dictionary entry and updates its matching TMP label.</summary>
    private static void IncrementCounter(EnemyDefinition def, Dictionary<EnemyDefinition, int> counts, Dictionary<EnemyDefinition, TMP_Text> labels)
    {
        if (def == null || !counts.ContainsKey(def))
        {
            return;
        }

        counts[def]++;
        if (labels.TryGetValue(def, out TMP_Text label) && label != null)
        {
            label.text = counts[def].ToString();
        }
    }
}
