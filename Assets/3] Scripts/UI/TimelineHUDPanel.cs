using UnityEngine;
using UnityEngine.UI;

// Swaps a MegaMan-style HUD panel's fill, repeating grid, and border colours when the timeline changes
public class TimelineHUDPanel : MonoBehaviour
{
    [Header("Past Colours (WWII)")]
    [SerializeField] private Color pastFillColor = new Color(0.063f, 0.141f, 0.078f, 0.94f);
    [SerializeField] private Color pastGridColor = new Color(0.851f, 0.627f, 0.235f, 0.24f);
    [SerializeField] private Color pastBorderColor = new Color(0.961f, 0.725f, 0.259f, 0.72f);

    [Header("Future Colours (Sci-Fi)")]
    [SerializeField] private Color futureFillColor = new Color(0.043f, 0.086f, 0.188f, 0.94f);
    [SerializeField] private Color futureGridColor = new Color(0.220f, 0.741f, 0.973f, 0.22f);
    [SerializeField] private Color futureBorderColor = new Color(0.220f, 0.741f, 0.973f, 0.68f);

    [Header("Grid")]
    [SerializeField] private float gridCellSize = 24f;

    private Image fillImage;
    private RawImage gridImage;
    private Image borderImage;
    private RectTransform rectTransform;
    private Vector2 lastRectSize;
    private bool subscribed;

    /// <summary>Caches the panel fill, Grid RawImage, and Border Image components.</summary>
    private void Awake()
    {
        rectTransform = transform as RectTransform;
        fillImage = GetComponent<Image>();

        Transform gridChild = transform.Find("Grid");
        gridImage = gridChild != null ? gridChild.GetComponent<RawImage>() : null;

        Transform borderChild = transform.Find("Border");
        borderImage = borderChild != null ? borderChild.GetComponent<Image>() : null;
    }

    /// <summary>Subscribes to timeline swaps if a LevelManager exists, otherwise keeps Future colours.</summary>
    private void OnEnable()
    {
        if (LevelManager.Instance != null)
        {
            Subscribe();
        }
        else
        {
            ApplyTimeline(Timeline.Future);
        }
    }

    /// <summary>Fallback subscription in case LevelManager initialized after OnEnable.</summary>
    private void Start()
    {
        if (!subscribed && LevelManager.Instance != null)
        {
            Subscribe();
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

    /// <summary>Keeps the grid UV tiling square whenever the panel resizes.</summary>
    private void LateUpdate()
    {
        UpdateGridUV();
    }

    /// <summary>Hooks into LevelManager and applies the current timeline palette.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimeline(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when the level swaps between Past and Future.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimeline(newTimeline);
    }

    /// <summary>Applies Past or Future colours to the panel fill, grid lines, and border.</summary>
    public void ApplyTimeline(Timeline timeline)
    {
        bool isPast = timeline == Timeline.Past;
        if (fillImage != null)
        {
            fillImage.color = isPast ? pastFillColor : futureFillColor;
        }
        if (gridImage != null)
        {
            gridImage.color = isPast ? pastGridColor : futureGridColor;
        }
        if (borderImage != null)
        {
            borderImage.color = isPast ? pastBorderColor : futureBorderColor;
        }
        UpdateGridUV();
    }

    /// <summary>Updates the grid RawImage UV rect only when the panel size changes.</summary>
    private void UpdateGridUV()
    {
        if (gridImage == null || rectTransform == null || gridCellSize <= 0f)
        {
            return;
        }

        Vector2 size = rectTransform.rect.size;
        if (size == lastRectSize)
        {
            return;
        }

        lastRectSize = size;
        gridImage.uvRect = new Rect(0f, 0f, Mathf.Max(1f, size.x / gridCellSize), Mathf.Max(1f, size.y / gridCellSize));
    }
}
