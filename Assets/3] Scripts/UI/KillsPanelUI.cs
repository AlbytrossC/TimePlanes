using System.Collections.Generic;
using DG.Tweening;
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

    [Header("Tile Outline (MegaMan Style)")]
    [SerializeField] private Sprite tileOutlineSprite;
    [SerializeField] private Color pastOutlineColor = new Color(0.961f, 0.725f, 0.259f, 1f);
    [SerializeField] private Color futureOutlineColor = new Color(0.220f, 0.741f, 0.973f, 1f);

    [Header("Counter Layout & Feedback")]
    [SerializeField] private Vector2 counterInsetOffset = new Vector2(-12f, 10f);
    [SerializeField] private float counterBumpPixels = 7f;
    [SerializeField] private float counterBumpUpDuration = 0.06f;
    [SerializeField] private float counterBumpDownDuration = 0.10f;
    [SerializeField] private float outlineFlashDuration = 0.18f;

    [Header("Grid Containers (Optional Auto-Find)")]
    [SerializeField] private Transform kiaGrid;
    [SerializeField] private Transform miaGrid;

    private readonly Dictionary<EnemyDefinition, TMP_Text> kiaLabels = new Dictionary<EnemyDefinition, TMP_Text>();
    private readonly Dictionary<EnemyDefinition, TMP_Text> miaLabels = new Dictionary<EnemyDefinition, TMP_Text>();
    private readonly Dictionary<EnemyDefinition, RectTransform> kiaIcons = new Dictionary<EnemyDefinition, RectTransform>();
    private readonly Dictionary<EnemyDefinition, RectTransform> miaIcons = new Dictionary<EnemyDefinition, RectTransform>();
    private readonly Dictionary<EnemyDefinition, Image> kiaOutlines = new Dictionary<EnemyDefinition, Image>();
    private readonly Dictionary<EnemyDefinition, Image> miaOutlines = new Dictionary<EnemyDefinition, Image>();
    private readonly Dictionary<EnemyDefinition, int> kiaCounts = new Dictionary<EnemyDefinition, int>();
    private readonly Dictionary<EnemyDefinition, int> miaCounts = new Dictionary<EnemyDefinition, int>();
    private readonly Dictionary<RectTransform, Vector2> rectBasePositions = new Dictionary<RectTransform, Vector2>();
    private readonly List<Image> tileOutlines = new List<Image>();
    private bool subscribed;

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
            if (!subscribed && LevelManager.Instance != null)
            {
                Subscribe();
            }
        }
        else
        {
            QueueEditorRebuild();
        }
    }

    /// <summary>Refreshes the Edit Mode preview or subscribes to timeline swaps in Play Mode.</summary>
    private void OnEnable()
    {
        FindGrids();
        if (Application.isPlaying)
        {
            if (LevelManager.Instance != null)
            {
                Subscribe();
            }
        }
        else
        {
            QueueEditorRebuild();
        }
    }

    /// <summary>Unsubscribes from timeline swaps when disabled.</summary>
    private void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged -= HandleTimelineChanged;
            subscribed = false;
        }
    }

    /// <summary>Hooks into LevelManager and tints all tile outlines for the active timeline.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyOutlineColor(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when the level swaps between Past and Future.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyOutlineColor(newTimeline);
    }

    /// <summary>Updates the colour of every tile's round outline for the given timeline.</summary>
    private void ApplyOutlineColor(Timeline timeline)
    {
        Color target = timeline == Timeline.Past ? pastOutlineColor : futureOutlineColor;
        for (int i = 0; i < tileOutlines.Count; i++)
        {
            if (tileOutlines[i] != null)
            {
                tileOutlines[i].color = target;
            }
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

    public int TotalKills { get; private set; }
    public int TotalMissed { get; private set; }
    public int TotalScore { get; private set; }
    public event System.Action OnStatsChanged;

    /// <summary>Increments the K.I.A. counter when an enemy is killed on-screen.</summary>
    public void RecordKill(EnemyDefinition definition)
    {
        TotalKills++;
        if (definition != null)
        {
            TotalScore += definition.scoreValue;
            LevelProgressManager.RecordEnemyKill(definition);
        }
        IncrementCounter(definition, kiaCounts, kiaLabels, kiaIcons, kiaOutlines);
        OnStatsChanged?.Invoke();
    }

    /// <summary>Increments the M.I.A. counter when an enemy escapes off-screen.</summary>
    public void RecordMiss(EnemyDefinition definition)
    {
        TotalMissed++;
        IncrementCounter(definition, miaCounts, miaLabels, miaIcons, miaOutlines);
        OnStatsChanged?.Invoke();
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
        kiaIcons.Clear();
        miaIcons.Clear();
        kiaOutlines.Clear();
        miaOutlines.Clear();
        kiaCounts.Clear();
        miaCounts.Clear();
        rectBasePositions.Clear();
        tileOutlines.Clear();

        PopulateGrid(kiaGrid, definitions, kiaLabels, kiaIcons, kiaOutlines, kiaCounts);
        PopulateGrid(miaGrid, definitions, miaLabels, miaIcons, miaOutlines, miaCounts);

        Timeline active = (Application.isPlaying && LevelManager.Instance != null)
            ? LevelManager.Instance.CurrentTimeline
            : Timeline.Future;
        ApplyOutlineColor(active);
    }

    /// <summary>Reuses or clones grid tiles inside a grid container to match the target enemy definitions.</summary>
    private void PopulateGrid(
        Transform grid,
        List<EnemyDefinition> definitions,
        Dictionary<EnemyDefinition, TMP_Text> labelMap,
        Dictionary<EnemyDefinition, RectTransform> iconMap,
        Dictionary<EnemyDefinition, Image> outlineMap,
        Dictionary<EnemyDefinition, int> countMap)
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

            Image outline = ApplyTileOutline(tile);
            if (outline != null)
            {
                outlineMap[def] = outline;
            }
            ApplyTileIcon(tile.transform, def);
            RectTransform iconRt = tile.transform.Find("Icon") as RectTransform;
            if (iconRt != null)
            {
                iconMap[def] = iconRt;
                rectBasePositions[iconRt] = iconRt.anchoredPosition;
            }

            TMP_Text label = tile.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                // Inset counter cleanly inside the bottom-right corner of the bracket
                RectTransform lrt = label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(0f, counterInsetOffset.y);
                lrt.offsetMax = new Vector2(counterInsetOffset.x, 0f);
                label.alignment = TextAlignmentOptions.BottomRight;
                label.text = "0";
                labelMap[def] = label;
                rectBasePositions[lrt] = lrt.anchoredPosition;
            }
            countMap[def] = 0;
        }
    }

    /// <summary>Applies the open round corner-bracket outline sprite to a tile's background Image and returns it.</summary>
    private Image ApplyTileOutline(GameObject tile)
    {
        if (tileOutlineSprite == null || tile == null)
        {
            return null;
        }

        Image bg = tile.GetComponent<Image>();
        if (bg == null)
        {
            return null;
        }

        bg.sprite = tileOutlineSprite;
        bg.type = Image.Type.Simple;
        bg.preserveAspect = true;
        tileOutlines.Add(bg);
        return bg;
    }

    /// <summary>Displays a left-Past / right-Future split icon, or the full sprite for single-timeline enemies.</summary>
    private static void ApplyTileIcon(Transform tileRoot, EnemyDefinition def)
    {
        Transform iconTransform = tileRoot.Find("Icon");
        if (iconTransform == null)
        {
            return;
        }

        // Keep icon upright and inset neatly inside the open corner brackets
        iconTransform.localRotation = Quaternion.identity;
        RectTransform iconRect = iconTransform as RectTransform;
        if (iconRect != null)
        {
            iconRect.anchorMin = new Vector2(0.16f, 0.16f);
            iconRect.anchorMax = new Vector2(0.84f, 0.84f);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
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

    /// <summary>Increments a count dictionary entry, updates its TMP label, and triggers the DOTween white outline flash + counter/icon bump.</summary>
    private void IncrementCounter(
        EnemyDefinition def,
        Dictionary<EnemyDefinition, int> counts,
        Dictionary<EnemyDefinition, TMP_Text> labels,
        Dictionary<EnemyDefinition, RectTransform> icons,
        Dictionary<EnemyDefinition, Image> outlines)
    {
        if (def == null || !counts.ContainsKey(def))
        {
            return;
        }

        counts[def]++;
        if (labels.TryGetValue(def, out TMP_Text label) && label != null)
        {
            label.text = counts[def].ToString();

            if (Application.isPlaying && isActiveAndEnabled)
            {
                icons.TryGetValue(def, out RectTransform iconRt);
                outlines.TryGetValue(def, out Image outline);
                PlayCounterBumpTween(label, iconRt, outline);
            }
        }
    }

    /// <summary>Uses DOTween to flash the tile's corner outline white and bump both the counter text and enemy icon upward then straight back down.</summary>
    private void PlayCounterBumpTween(TMP_Text label, RectTransform iconRt, Image outline)
    {
        BumpRect(label.rectTransform);
        if (iconRt != null)
        {
            BumpRect(iconRt);
        }

        if (outline != null)
        {
            Timeline current = LevelManager.Instance != null ? LevelManager.Instance.CurrentTimeline : Timeline.Future;
            Color targetCol = current == Timeline.Past ? pastOutlineColor : futureOutlineColor;

            outline.DOKill();
            outline.color = Color.white;
            outline.DOColor(targetCol, outlineFlashDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(outline.gameObject);
        }
    }

    /// <summary>Bumps a UI RectTransform upward by counterBumpPixels then straight back to its resting position.</summary>
    private void BumpRect(RectTransform rt)
    {
        if (rt == null)
        {
            return;
        }

        Vector2 basePos = rectBasePositions.TryGetValue(rt, out Vector2 stored) ? stored : rt.anchoredPosition;
        rt.DOKill();
        rt.anchoredPosition = basePos;

        Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(rt.gameObject);
        seq.Append(rt.DOAnchorPosY(basePos.y + counterBumpPixels, counterBumpUpDuration).SetEase(Ease.OutQuad));
        seq.Append(rt.DOAnchorPosY(basePos.y, counterBumpDownDuration).SetEase(Ease.InQuad));
    }
}
