using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Scrolls level tiles downward past the camera and tracks total scroll distance and play area bounds
public class LevelScroller : MonoBehaviour
{
    #region Inspector Settings
    [Header("Scrolling")]
    [SerializeField] private float scrollSpeed = 2f;
    [SerializeField] private float jetsLv1ScrollMultiplier = 1.15f;
    [SerializeField] private float jetsLv2ScrollMultiplier = 1.30f;
    [SerializeField] private float scrollSpeedLerpRate = 4f;
    [SerializeField] private bool loopMode = false;

    public float ScrollSpeed => scrollSpeed * currentScrollMultiplier;

    [Header("Tiles (bottom to top)")]
    [SerializeField] private GameObject[] tiles = new GameObject[0];

    [Header("References")]
    [SerializeField] private Camera viewCamera;
    #endregion

    #region Singleton Setup
    private static LevelScroller instance;
    public static LevelScroller Instance
    {
        get
        {
            if (instance == null)
            {
                instance = UnityEngine.Object.FindFirstObjectByType<LevelScroller>();
            }
            return instance;
        }
    }

    /// <summary>Sets up the singleton instance for this level.</summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
    }
    #endregion

    #region Runtime State
    /// <summary>Tracks an instantiated scrolling background tile and its current vertical world bounds.</summary>
    private struct ActiveTile
    {
        public Transform Instance;
        public float BottomY;
        public float TopY;
    }

    private readonly List<ActiveTile> activeTiles = new List<ActiveTile>();
    private PlayerScript player;
    private float currentScrollMultiplier = 1f;
    private float targetScrollMultiplier = 1f;
    private float stackTopY;
    private float maxContentHalfWidth = -1f;
    private int nextTileIndex;
    private bool scrolling = true;

    private const float SpawnPadding = 0.5f;
    private const float CullPadding = 0.5f;

    public float ScrolledDistance { get; private set; }
    public bool HasReachedEnd { get; private set; }

    public event System.Action OnLevelScrollComplete;

    private float ScreenBottomY => viewCamera.transform.position.y - viewCamera.orthographicSize;
    private float ScreenTopY => viewCamera.transform.position.y + viewCamera.orthographicSize;
    #endregion

    /// <summary>Finds the camera, hides scene tile templates, subscribes to player Jets upgrades, and spawns the initial visible tiles.</summary>
    private void Start()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (viewCamera == null)
        {
            Debug.LogWarning("LevelScroller: No camera found.");
            enabled = false;
            return;
        }
        if (tiles == null || tiles.Length == 0)
        {
            Debug.LogWarning("LevelScroller: No tiles assigned.");
            enabled = false;
            return;
        }

        player = FindFirstObjectByType<PlayerScript>();
        if (player != null)
        {
            player.OnJetsLevelChanged += UpdateJetsScrollMultiplier;
            UpdateJetsScrollMultiplier(player.JetsLevel);
            currentScrollMultiplier = targetScrollMultiplier;
        }

        HideSceneTemplates();

        stackTopY = ScreenBottomY;
        FillCoverage();
    }

    /// <summary>Unsubscribes from player Jets upgrade events when destroyed.</summary>
    private void OnDestroy()
    {
        if (player != null)
        {
            player.OnJetsLevelChanged -= UpdateJetsScrollMultiplier;
        }
    }

    /// <summary>Sets the target scroll speed multiplier based on the player's current Jets upgrade level.</summary>
    private void UpdateJetsScrollMultiplier(int jetsLevel)
    {
        targetScrollMultiplier = jetsLevel >= 2
            ? jetsLv2ScrollMultiplier
            : (jetsLevel == 1 ? jetsLv1ScrollMultiplier : 1f);
    }

    /// <summary>Moves active tiles downward, removes off-screen tiles, and spawns upcoming tiles.</summary>
    private void Update()
    {
        if (!scrolling)
        {
            if (loopMode)
            {
                scrolling = true;
            }
            else
            {
                return;
            }
        }

        currentScrollMultiplier = Mathf.MoveTowards(
            currentScrollMultiplier,
            targetScrollMultiplier,
            scrollSpeedLerpRate * Time.deltaTime);

        float move = ScrollSpeed * Time.deltaTime;

        // Stop cleanly once the top of the final tile reaches the top of the screen
        if (!loopMode && !HasNextTile())
        {
            float remaining = stackTopY - ScreenTopY;
            if (remaining <= 0f)
            {
                scrolling = false;
                if (!HasReachedEnd)
                {
                    HasReachedEnd = true;
                    OnLevelScrollComplete?.Invoke();
                }
                return;
            }
            move = Mathf.Min(move, remaining);
        }

        Vector3 down = Vector3.down * move;
        for (int i = 0; i < activeTiles.Count; i++)
        {
            ActiveTile t = activeTiles[i];
            t.Instance.position += down;
            t.TopY -= move;
            t.BottomY -= move;
            activeTiles[i] = t;
        }
        stackTopY -= move;
        ScrolledDistance += move;

        // Destroy tiles that have scrolled past the bottom of the screen
        float cullY = ScreenBottomY - CullPadding;
        while (activeTiles.Count > 0 && activeTiles[0].TopY < cullY)
        {
            Destroy(activeTiles[0].Instance.gameObject);
            activeTiles.RemoveAt(0);
        }

        FillCoverage();
    }

    /// <summary>Returns the world-space rect of the playable level strip.</summary>
    public Rect GetPlayArea()
    {
        float camX = viewCamera.transform.position.x;
        float camY = viewCamera.transform.position.y;
        float halfH = viewCamera.orthographicSize;
        float halfW = maxContentHalfWidth > 0f ? maxContentHalfWidth : halfH * viewCamera.aspect;
        return new Rect(camX - halfW, camY - halfH, halfW * 2f, halfH * 2f);
    }

    /// <summary>Spawns tiles above the current stack until the screen top plus padding is covered.</summary>
    private void FillCoverage()
    {
        float spawnLimit = ScreenTopY + SpawnPadding;
        while (stackTopY < spawnLimit && HasNextTile())
        {
            if (!SpawnTileAt(stackTopY))
            {
                scrolling = false;
                return;
            }
        }
    }

    /// <summary>Returns true if there is another tile left to spawn (always true in loop mode).</summary>
    private bool HasNextTile()
    {
        return loopMode || nextTileIndex < tiles.Length;
    }

    /// <summary>Clones the next tile template and aligns its bottom edge at bottomY.</summary>
    private bool SpawnTileAt(float bottomY)
    {
        int index = loopMode ? 0 : nextTileIndex;
        GameObject template = tiles[index];
        if (!loopMode)
        {
            nextTileIndex++;
        }

        if (template == null)
        {
            Debug.LogWarning("LevelScroller: Tile slot " + index + " is empty.");
            return false;
        }

        GameObject go = Instantiate(template, transform);
        go.SetActive(true);

        Bounds content = ComputeContentBounds(go);
        if (content.size.y <= 0f)
        {
            Debug.LogWarning("LevelScroller: Tile " + template.name + " has no visible content.");
            Destroy(go);
            return false;
        }

        Vector3 offset = content.center - go.transform.position;
        float height = content.size.y;

        Vector3 camPos = viewCamera.transform.position;
        go.transform.position = new Vector3(
            camPos.x - offset.x,
            bottomY - offset.y + height * 0.5f,
            go.transform.position.z);

        if (content.extents.x > maxContentHalfWidth)
        {
            maxContentHalfWidth = content.extents.x;
        }

        activeTiles.Add(new ActiveTile { Instance = go.transform, BottomY = bottomY, TopY = bottomY + height });
        stackTopY = bottomY + height;
        return true;
    }

    /// <summary>Measures the combined world bounds of all renderers and tilemaps on a tile.</summary>
    private static Bounds ComputeContentBounds(GameObject go)
    {
        Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
        bool initialized = false;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled)
            {
                continue;
            }

            Bounds b;
            if (r.TryGetComponent(out Tilemap tilemap))
            {
                // TilemapRenderer.bounds isn't ready on the spawn frame, so read localBounds directly
                tilemap.CompressBounds();
                Bounds local = tilemap.localBounds;
                if (local.size.x <= 0f || local.size.y <= 0f)
                {
                    continue;
                }

                Vector3 worldCenter = tilemap.transform.TransformPoint(local.center);
                Vector3 lossy = tilemap.transform.lossyScale;
                Vector3 worldSize = new Vector3(
                    Mathf.Abs(local.size.x * lossy.x),
                    Mathf.Abs(local.size.y * lossy.y),
                    Mathf.Abs(local.size.z * lossy.z));
                b = new Bounds(worldCenter, worldSize);
            }
            else
            {
                b = r.bounds;
            }

            if (!initialized)
            {
                bounds = b;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(b);
            }
        }
        return bounds;
    }

    /// <summary>Deactivates any tile templates that were placed directly in the scene.</summary>
    private void HideSceneTemplates()
    {
        foreach (GameObject tile in tiles)
        {
            if (tile != null && tile.scene.IsValid())
            {
                tile.SetActive(false);
            }
        }
    }

    /// <summary>Draws the playable area outline in the Scene view when selected.</summary>
    private void OnDrawGizmosSelected()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (viewCamera == null)
        {
            return;
        }

        Gizmos.color = Color.cyan;
        Rect area = GetPlayArea();
        Gizmos.DrawWireCube(new Vector3(area.center.x, area.center.y, 0f), new Vector3(area.width, area.height, 0f));
    }
}
