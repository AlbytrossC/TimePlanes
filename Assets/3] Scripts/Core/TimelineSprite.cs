using UnityEngine;

// Swaps an object's sprite whenever the level changes between Past and Future
public class TimelineSprite : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private Sprite pastSprite;
    [SerializeField] private Sprite futureSprite;

    [Header("Enemy Definition (Optional)")]
    [SerializeField] private EnemyDefinition definition;
    [SerializeField] private bool useLeaderSprites;

    private SpriteRenderer spriteRenderer;
    private bool subscribed;

    /// <summary>Finds and caches the SpriteRenderer on this object or its children.</summary>
    private void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            Debug.LogWarning("No SpriteRenderer found on " + name);
        }
    }

    /// <summary>Subscribes to timeline changes when enabled.</summary>
    private void OnEnable()
    {
        if (LevelManager.Instance != null)
        {
            Subscribe();
        }
    }

    /// <summary>Fallback subscription in case LevelManager wasn't ready in OnEnable.</summary>
    private void Start()
    {
        if (!subscribed && LevelManager.Instance != null)
        {
            Subscribe();
        }
    }

    /// <summary>Unsubscribes from timeline changes when disabled.</summary>
    private void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged -= HandleTimelineChanged;
            subscribed = false;
        }
    }

    /// <summary>Hooks into LevelManager and syncs the sprite to the current timeline.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimeline(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when LevelManager fires a timeline swap.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimeline(newTimeline);
    }

    /// <summary>Updates the SpriteRenderer to the right Past or Future sprite.</summary>
    private void ApplyTimeline(Timeline timeline)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        Sprite target;
        if (definition != null)
        {
            Sprite past = (useLeaderSprites && definition.leaderPastSprite != null) ? definition.leaderPastSprite : definition.pastSprite;
            Sprite future = (useLeaderSprites && definition.leaderFutureSprite != null) ? definition.leaderFutureSprite : definition.futureSprite;
            target = timeline == Timeline.Past ? past : future;
        }
        else
        {
            target = timeline == Timeline.Past ? pastSprite : futureSprite;
        }

        if (target != null)
        {
            spriteRenderer.sprite = target;
        }
    }
}
