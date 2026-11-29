using UnityEngine;

// Loops frame-by-frame Past and Future sprite animations and toggles visibility/collision per timeline
public class TimelineAnimatedSprite : MonoBehaviour
{
    [Header("Past Animation")]
    [SerializeField] private bool existsInPast = true;
    [SerializeField] private Sprite[] pastFrames;
    [SerializeField] private float pastFramesPerSecond = 12f;

    [Header("Future Animation")]
    [SerializeField] private bool existsInFuture = true;
    [SerializeField] private Sprite[] futureFrames;
    [SerializeField] private float futureFramesPerSecond = 12f;

    private SpriteRenderer spriteRenderer;
    private Collider2D hitbox;
    private Sprite[] activeFrames;
    private float activeFramesPerSecond;
    private int currentFrame;
    private float timer;
    private bool isVisibleInTimeline = true;
    private bool alwaysVisible;
    private bool subscribed;

    /// <summary>Forces this animated sprite to stay visible and animate in all timelines (e.g. when used as a substitute).</summary>
    public void SetAlwaysVisible(bool value)
    {
        alwaysVisible = value;
        Timeline current = LevelManager.Instance != null ? LevelManager.Instance.CurrentTimeline : Timeline.Future;
        ApplyTimeline(current);
    }

    /// <summary>Caches the SpriteRenderer and Collider2D on this object or its children.</summary>
    private void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        hitbox = GetComponentInChildren<Collider2D>();
    }

    /// <summary>Subscribes to timeline changes when enabled.</summary>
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

    /// <summary>Fallback subscription in case LevelManager was not ready in OnEnable.</summary>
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

    /// <summary>Advances the active frame animation while visible in the current timeline.</summary>
    private void Update()
    {
        if (!isVisibleInTimeline || spriteRenderer == null || activeFrames == null || activeFrames.Length <= 1 || activeFramesPerSecond <= 0f)
        {
            return;
        }

        timer += Time.deltaTime;
        float frameDuration = 1f / activeFramesPerSecond;
        if (timer >= frameDuration)
        {
            timer -= frameDuration;
            currentFrame = (currentFrame + 1) % activeFrames.Length;
            spriteRenderer.sprite = activeFrames[currentFrame];
        }
    }

    /// <summary>Hooks into LevelManager and syncs animation state to the active timeline.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimeline(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when LevelManager swaps between Past and Future.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimeline(newTimeline);
    }

    /// <summary>Updates visibility, collider state, and active sprite frames for the given timeline.</summary>
    private void ApplyTimeline(Timeline timeline)
    {
        bool isPast = timeline == Timeline.Past;
        isVisibleInTimeline = alwaysVisible || (isPast ? existsInPast : existsInFuture);
        activeFrames = isPast ? pastFrames : futureFrames;
        activeFramesPerSecond = isPast ? pastFramesPerSecond : futureFramesPerSecond;

        if (alwaysVisible && (activeFrames == null || activeFrames.Length == 0))
        {
            activeFrames = (futureFrames != null && futureFrames.Length > 0) ? futureFrames : pastFrames;
            activeFramesPerSecond = (futureFrames != null && futureFrames.Length > 0) ? futureFramesPerSecond : pastFramesPerSecond;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = isVisibleInTimeline;
        }
        if (hitbox != null)
        {
            hitbox.enabled = isVisibleInTimeline;
        }

        currentFrame = 0;
        timer = 0f;

        if (isVisibleInTimeline && spriteRenderer != null && activeFrames != null && activeFrames.Length > 0)
        {
            spriteRenderer.sprite = activeFrames[0];
        }
    }
}
