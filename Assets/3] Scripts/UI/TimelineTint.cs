using UnityEngine;
using UnityEngine.UI;

// Tints any UI Graphic (Image, TMP_Text, RawImage) between Past and Future colours when the timeline swaps
public class TimelineTint : MonoBehaviour
{
    [SerializeField] private Color pastColor = new Color(0.961f, 0.725f, 0.259f, 1f);
    [SerializeField] private Color futureColor = new Color(0.220f, 0.741f, 0.973f, 1f);

    private Graphic targetGraphic;
    private bool subscribed;

    /// <summary>Caches the Graphic component on this GameObject.</summary>
    private void Awake()
    {
        targetGraphic = GetComponent<Graphic>();
    }

    /// <summary>Subscribes to timeline swaps and applies the current timeline colour.</summary>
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

    /// <summary>Hooks into LevelManager and syncs colour immediately.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimeline(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Updates the Graphic colour when the timeline swaps.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimeline(newTimeline);
    }

    /// <summary>Applies the Past or Future colour to the Graphic.</summary>
    private void ApplyTimeline(Timeline timeline)
    {
        if (targetGraphic != null)
        {
            targetGraphic.color = timeline == Timeline.Past ? pastColor : futureColor;
        }
    }
}
