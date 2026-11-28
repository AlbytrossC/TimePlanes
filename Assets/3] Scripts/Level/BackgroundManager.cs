using UnityEngine;

// Swaps a level tile's background visuals between its Past and Future versions on timeline swap
public class BackgroundManager : MonoBehaviour
{
    public GameObject spritePast;
    public GameObject spriteFuture;

    private SpriteRenderer spriteRenderer;
    private Sprite pastSprite;
    private Sprite futureSprite;
    private bool subscribed;

    /// <summary>Auto-finds Past and Future child objects in the Inspector if unassigned.</summary>
    private void OnValidate()
    {
        if (spritePast == null)
        {
            spritePast = transform.Find("Past")?.gameObject;
        }
        if (spriteFuture == null)
        {
            spriteFuture = transform.Find("Future")?.gameObject;
        }
    }

    /// <summary>Caches sprite references from Past/Future children so runtime swaps stay fast.</summary>
    private void Awake()
    {
        if (spritePast == null)
        {
            spritePast = transform.Find("Past")?.gameObject;
        }
        if (spriteFuture == null)
        {
            spriteFuture = transform.Find("Future")?.gameObject;
        }

        spriteRenderer = GetComponent<SpriteRenderer>();

        if (spritePast != null)
        {
            SpriteRenderer pastRenderer = spritePast.GetComponent<SpriteRenderer>();
            if (pastRenderer != null)
            {
                pastSprite = pastRenderer.sprite;
            }
            spritePast.SetActive(false);
        }

        if (spriteFuture != null)
        {
            SpriteRenderer futureRenderer = spriteFuture.GetComponent<SpriteRenderer>();
            if (futureRenderer != null)
            {
                futureSprite = futureRenderer.sprite;
            }
            spriteFuture.SetActive(false);
        }

        if (spriteRenderer == null && (pastSprite != null || futureSprite != null))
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

    /// <summary>Hooks into LevelManager and syncs the background to the current timeline.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        SwapSprites(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when LevelManager fires a timeline swap.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        SwapSprites(newTimeline);
    }

    /// <summary>Displays either the Past or Future sprite/tilemap hierarchy for the active timeline.</summary>
    private void SwapSprites(Timeline timeline)
    {
        bool isPast = timeline == Timeline.Past;
        Sprite targetSprite = isPast ? pastSprite : futureSprite;
        GameObject activeObject = isPast ? (targetSprite == null ? spritePast : null)
                                         : (targetSprite == null ? spriteFuture : null);

        if (spritePast != null)
        {
            spritePast.SetActive(spritePast == activeObject);
        }
        if (spriteFuture != null)
        {
            spriteFuture.SetActive(spriteFuture == activeObject);
        }

        if (spriteRenderer != null)
        {
            if (targetSprite != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.sprite = targetSprite;
            }
            else
            {
                spriteRenderer.enabled = false;
            }
        }
    }
}
