using UnityEngine;
using UnityEngine.UI;

// Displays a segmented MegaMan-style HUD bar (HP, SHLD, Warp, Fuel) with timeline-reactive track border
public class SegmentedBarUI : MonoBehaviour
{
    [Header("Value")]
    [Range(0f, 1f)]
    [SerializeField] private float normalizedValue = 0.72f;
    [SerializeField] private bool useTimelineFillColor = true;
    [SerializeField] private Color customFillColor = new Color(0.220f, 0.741f, 0.973f, 1f);

    [Header("Timeline Colours")]
    [SerializeField] private Color pastFillColor = new Color(0.961f, 0.725f, 0.259f, 1f);
    [SerializeField] private Color futureFillColor = new Color(0.220f, 0.741f, 0.973f, 1f);
    [SerializeField] private Color emptySegmentColor = new Color(0.220f, 0.741f, 0.973f, 0.14f);
    [SerializeField] private Color pastEmptySegmentColor = new Color(0.961f, 0.725f, 0.259f, 0.14f);

    private Image[] segments;
    private bool subscribed;

    /// <summary>Caches child segment Images inside the Track container.</summary>
    private void Awake()
    {
        CacheSegments();
    }

    /// <summary>Subscribes to timeline swaps and refreshes the bar visuals.</summary>
    private void OnEnable()
    {
        CacheSegments();
        if (Application.isPlaying && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
            subscribed = true;
            Refresh(LevelManager.Instance.CurrentTimeline);
        }
        else
        {
            Refresh(Timeline.Future);
        }
    }

    /// <summary>Fallback subscription if LevelManager was not ready in OnEnable.</summary>
    private void Start()
    {
        if (Application.isPlaying && !subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
            subscribed = true;
            Refresh(LevelManager.Instance.CurrentTimeline);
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

    /// <summary>Updates visuals in the Inspector when normalizedValue or colours change.</summary>
    private void OnValidate()
    {
        CacheSegments();
        Refresh(Timeline.Future);
    }

    /// <summary>Sets the bar fill (0 to 1) and updates all segment cells.</summary>
    public void SetValue(float value)
    {
        normalizedValue = Mathf.Clamp01(value);
        Timeline current = Application.isPlaying && LevelManager.Instance != null
            ? LevelManager.Instance.CurrentTimeline
            : Timeline.Future;
        Refresh(current);
    }

    /// <summary>Finds all segment Image children under the Track child.</summary>
    private void CacheSegments()
    {
        Transform track = transform.Find("Track");
        if (track == null)
        {
            segments = new Image[0];
            return;
        }

        int count = track.childCount;
        segments = new Image[count];
        for (int i = 0; i < count; i++)
        {
            segments[i] = track.GetChild(i).GetComponent<Image>();
        }
    }

    /// <summary>Updates segment colours when the timeline swaps.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        Refresh(newTimeline);
    }

    /// <summary>Colours each segment cell as filled or empty based on normalizedValue.</summary>
    private void Refresh(Timeline timeline)
    {
        if (segments == null || segments.Length == 0)
        {
            return;
        }

        bool isPast = timeline == Timeline.Past;
        Color activeColor = useTimelineFillColor ? (isPast ? pastFillColor : futureFillColor) : customFillColor;
        Color dimColor = isPast ? pastEmptySegmentColor : emptySegmentColor;

        int filledCount = Mathf.RoundToInt(normalizedValue * segments.Length);
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i] != null)
            {
                segments[i].color = i < filledCount ? activeColor : dimColor;
            }
        }
    }
}
