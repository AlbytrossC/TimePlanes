using UnityEngine;

// Drives the player ship's hull, timeline-specific engine visuals, idle/boost/off thrust, and left/right banking roll
public class PlayerShipVisuals : MonoBehaviour
{
    private enum ThrustState
    {
        Off,
        Idle,
        Boost
    }

    [Header("Hull")]
    [SerializeField] private Sprite hullSprite;

    [Header("Past Engine (Base)")]
    [SerializeField] private Sprite pastEngineSprite;
    [SerializeField] private Sprite[] pastIdleFrames;
    [SerializeField] private Sprite[] pastBoostFrames;
    [SerializeField] private float pastFramesPerSecond = 12f;

    [Header("Future Engine (Supercharged)")]
    [SerializeField] private Sprite futureEngineSprite;
    [SerializeField] private Sprite[] futureIdleFrames;
    [SerializeField] private Sprite[] futureBoostFrames;
    [SerializeField] private float futureFramesPerSecond = 12f;

    [Header("Banking / Roll")]
    [Range(0f, 0.5f)] [SerializeField] private float rollSquash = 0.24f;
    [Range(0f, 30f)] [SerializeField] private float maxRollAngle = 8f;
    [SerializeField] private float rollSpeed = 10f;

    [Header("Input Threshold")]
    [SerializeField] private float verticalThreshold = 0.1f;

    private PlayerScript playerScript;
    private Transform visualRoot;
    private SpriteRenderer hullRenderer;
    private SpriteRenderer engineRenderer;
    private SpriteRenderer engineFxRenderer;

    private Vector3 baseVisualScale = Vector3.one;
    private float currentRoll;
    private Timeline activeTimeline = Timeline.Future;
    private ThrustState currentThrust = ThrustState.Idle;
    private Sprite[] activeFrames;
    private float activeFps = 12f;
    private int currentFrame;
    private float animTimer;
    private bool subscribed;

    /// <summary>Finds or creates the Hull, Engine, and EngineFX SpriteRenderers under the Sprite child.</summary>
    private void Awake()
    {
        playerScript = GetComponent<PlayerScript>();

        Transform spriteChild = transform.Find("Sprite");
        visualRoot = spriteChild != null ? spriteChild : transform;
        baseVisualScale = visualRoot.localScale;

        hullRenderer = visualRoot.GetComponent<SpriteRenderer>();
        if (hullRenderer == null)
        {
            hullRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (hullRenderer != null && hullSprite != null)
        {
            hullRenderer.sprite = hullSprite;
        }

        int baseOrder = hullRenderer != null ? hullRenderer.sortingOrder : 0;
        Material sharedMat = hullRenderer != null ? hullRenderer.sharedMaterial : null;

        engineRenderer = GetOrCreateLayer("Engine", baseOrder - 1, sharedMat);
        engineFxRenderer = GetOrCreateLayer("EngineFX", baseOrder - 2, sharedMat);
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
            ApplyTimeline(activeTimeline);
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

    /// <summary>Updates left/right banking roll and engine thrust animation from movement input.</summary>
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        Vector2 move = playerScript != null ? playerScript.MoveInput : Vector2.zero;
        UpdateRoll(move.x);
        UpdateThrust(move.y);
        StepEngineAnimation();
    }

    /// <summary>Finds an existing child layer or creates one under the visual root.</summary>
    private SpriteRenderer GetOrCreateLayer(string layerName, int sortingOrder, Material material)
    {
        Transform existing = visualRoot.Find(layerName);
        GameObject layerObj;
        if (existing != null)
        {
            layerObj = existing.gameObject;
        }
        else
        {
            layerObj = new GameObject(layerName);
            layerObj.transform.SetParent(visualRoot, false);
        }

        SpriteRenderer sr = layerObj.GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            sr = layerObj.AddComponent<SpriteRenderer>();
        }

        sr.sortingOrder = sortingOrder;
        if (material != null)
        {
            sr.sharedMaterial = material;
        }
        return sr;
    }

    /// <summary>Hooks into LevelManager and syncs engine visuals to the current timeline.</summary>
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

    /// <summary>Swaps the engine hull sprite and active flame animation set for the given timeline.</summary>
    private void ApplyTimeline(Timeline timeline)
    {
        activeTimeline = timeline;
        bool isPast = timeline == Timeline.Past;

        if (engineRenderer != null)
        {
            engineRenderer.sprite = isPast ? pastEngineSprite : futureEngineSprite;
        }

        activeFps = isPast ? pastFramesPerSecond : futureFramesPerSecond;
        RefreshThrustFrames(forceReset: true);
    }

    /// <summary>Smoothly rolls/banks the visual root left or right based on horizontal input.</summary>
    private void UpdateRoll(float horizontalInput)
    {
        if (visualRoot == null)
        {
            return;
        }

        float targetRoll = Mathf.Clamp(horizontalInput, -1f, 1f);
        currentRoll = Mathf.MoveTowards(currentRoll, targetRoll, rollSpeed * Time.deltaTime);

        float squash = 1f - Mathf.Abs(currentRoll) * rollSquash;
        visualRoot.localScale = new Vector3(baseVisualScale.x * squash, baseVisualScale.y, baseVisualScale.z);
        visualRoot.localRotation = Quaternion.Euler(0f, 0f, -currentRoll * maxRollAngle);
    }

    /// <summary>Selects Boost (moving up), Off (moving down), or Idle (neutral vertical) thrust state.</summary>
    private void UpdateThrust(float verticalInput)
    {
        ThrustState desired;
        if (verticalInput > verticalThreshold)
        {
            desired = ThrustState.Boost;
        }
        else if (verticalInput < -verticalThreshold)
        {
            desired = ThrustState.Off;
        }
        else
        {
            desired = ThrustState.Idle;
        }

        if (desired != currentThrust)
        {
            currentThrust = desired;
            RefreshThrustFrames(forceReset: true);
        }
    }

    /// <summary>Assigns the matching idle/boost frame array and toggles the flame renderer.</summary>
    private void RefreshThrustFrames(bool forceReset)
    {
        if (engineFxRenderer == null)
        {
            return;
        }

        if (currentThrust == ThrustState.Off)
        {
            engineFxRenderer.enabled = false;
            activeFrames = null;
            return;
        }

        bool isPast = activeTimeline == Timeline.Past;
        if (currentThrust == ThrustState.Boost)
        {
            activeFrames = isPast ? pastBoostFrames : futureBoostFrames;
        }
        else
        {
            activeFrames = isPast ? pastIdleFrames : futureIdleFrames;
        }

        bool hasFrames = activeFrames != null && activeFrames.Length > 0;
        engineFxRenderer.enabled = hasFrames;

        if (forceReset)
        {
            currentFrame = 0;
            animTimer = 0f;
        }

        if (hasFrames)
        {
            currentFrame %= activeFrames.Length;
            engineFxRenderer.sprite = activeFrames[currentFrame];
        }
    }

    /// <summary>Steps the engine flame animation frames over time.</summary>
    private void StepEngineAnimation()
    {
        if (engineFxRenderer == null || !engineFxRenderer.enabled || activeFrames == null || activeFrames.Length <= 1 || activeFps <= 0f)
        {
            return;
        }

        animTimer += Time.deltaTime;
        float frameDuration = 1f / activeFps;
        if (animTimer >= frameDuration)
        {
            animTimer -= frameDuration;
            currentFrame = (currentFrame + 1) % activeFrames.Length;
            engineFxRenderer.sprite = activeFrames[currentFrame];
        }
    }
}
