using DG.Tweening;
using UnityEngine;

// Drives the player ship's hull, timeline-specific engine visuals, idle/boost/off thrust, and left/right banking roll
public class PlayerShipVisuals : MonoBehaviour
{
    /// <summary>Current engine thrust animation state derived from vertical movement input.</summary>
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
    [Range(0f, 0.5f)] [SerializeField] private float rollSquash = 0.28f;
    [SerializeField] private float rollSpeed = 10f;

    [Header("Jets Upgrade Flame Tints")]
    [SerializeField] private Color jetsLv0FlameTint = new Color(1.0f, 0.28f, 0.12f, 1f);
    [SerializeField] private Color jetsLv1FlameTint = new Color(0.18f, 0.72f, 1.0f, 1f);
    [SerializeField] private Color jetsLv2FlameTint = new Color(0.20f, 1.0f, 0.35f, 1f);

    [Header("In-Level Shield Visuals (Lv1..Lv4)")]
    [SerializeField] private Sprite shieldLv1Sprite;
    [SerializeField] private Sprite shieldLv2Sprite;
    [SerializeField] private Sprite shieldLv3Sprite;
    [SerializeField] private Sprite shieldLv4Sprite;
    [SerializeField] private Vector2 frontShieldOffset = new Vector2(0f, 0.55f);
    [SerializeField] private float frontShieldScale = 1.4f;
    [SerializeField] private float roundShieldScale = 1.45f;
    [SerializeField] private float maxShieldScale = 1.1f;
    [SerializeField] private Color maxShieldGoldHullTint = new Color(1.0f, 0.88f, 0.42f, 1f);

    [Header("Hit Flash (DOTween)")]
    [SerializeField] private float hitFlashDuration = 0.16f;
    [Range(0f, 1f)] [SerializeField] private float hitFlashPeakAlpha = 0.92f;

    [Header("Input Threshold")]
    [SerializeField] private float verticalThreshold = 0.1f;

    private PlayerScript playerScript;
    private Transform visualRoot;
    private SpriteRenderer hullRenderer;
    private SpriteRenderer engineRenderer;
    private SpriteRenderer engineFxRenderer;
    private SpriteRenderer shieldRenderer;
    private SpriteRenderer hullFlashRenderer;
    private SpriteRenderer shieldFlashRenderer;
    private Material whiteFlashMaterial;
    private Sprite lastActiveShieldSprite;
    private CircleCollider2D shieldCollider;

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
        shieldRenderer = GetOrCreateLayer("ShieldOverlay", baseOrder + 2, sharedMat);
        if (shieldRenderer != null)
        {
            shieldRenderer.enabled = false;
            shieldCollider = shieldRenderer.GetComponent<CircleCollider2D>();
            if (shieldCollider == null)
            {
                shieldCollider = shieldRenderer.gameObject.AddComponent<CircleCollider2D>();
            }
            shieldCollider.isTrigger = true;
            shieldCollider.enabled = false;

            PlayerShieldHitbox shieldHitbox = shieldRenderer.GetComponent<PlayerShieldHitbox>();
            if (shieldHitbox == null)
            {
                shieldHitbox = shieldRenderer.gameObject.AddComponent<PlayerShieldHitbox>();
            }
            shieldHitbox.Bind(playerScript);
        }

        Shader flashShader = Shader.Find("GUI/Text Shader");
        if (flashShader != null)
        {
            whiteFlashMaterial = new Material(flashShader);
        }

        hullFlashRenderer = CreateFlashOverlay("HullFlashOverlay", visualRoot, hullRenderer, baseOrder + 1);
        if (shieldRenderer != null)
        {
            shieldFlashRenderer = CreateFlashOverlay("ShieldFlashOverlay", shieldRenderer.transform, shieldRenderer, baseOrder + 3);
        }
    }

    /// <summary>Cleans up the runtime white-flash material when destroyed.</summary>
    private void OnDestroy()
    {
        if (whiteFlashMaterial != null)
        {
            Destroy(whiteFlashMaterial);
        }
    }

    /// <summary>Subscribes to timeline, Jets, and Shield changes when enabled.</summary>
    private void OnEnable()
    {
        if (playerScript != null)
        {
            playerScript.OnJetsLevelChanged += ApplyJetsFlameTint;
            playerScript.OnGearChanged += RefreshShieldVisual;
            playerScript.OnShieldChanged += HandleShieldChanged;
            playerScript.OnShieldDamaged += FlashShieldWhite;
            playerScript.OnPlayerDamaged += FlashHullWhite;
            ApplyJetsFlameTint(playerScript.JetsLevel);
            RefreshShieldVisual();
        }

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
        RefreshShieldVisual();
    }

    /// <summary>Unsubscribes from timeline, Jets, and Shield changes when disabled.</summary>
    private void OnDisable()
    {
        if (playerScript != null)
        {
            playerScript.OnJetsLevelChanged -= ApplyJetsFlameTint;
            playerScript.OnGearChanged -= RefreshShieldVisual;
            playerScript.OnShieldChanged -= HandleShieldChanged;
            playerScript.OnShieldDamaged -= FlashShieldWhite;
            playerScript.OnPlayerDamaged -= FlashHullWhite;
        }

        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged -= HandleTimelineChanged;
            subscribed = false;
        }
    }

    /// <summary>Refreshes the in-world shield overlay whenever shield HP changes.</summary>
    private void HandleShieldChanged(int current, int max)
    {
        RefreshShieldVisual();
    }

    /// <summary>Renders the Lv1/Lv2 front shield, Lv3 centered round shield, or Lv4 gold outline + gold hull overlay.</summary>
    private void RefreshShieldVisual()
    {
        int level = (playerScript != null && playerScript.CurrentShield > 0) ? playerScript.ShieldLevel : 0;

        if (hullRenderer != null)
        {
            Color hullColor = level >= 4 ? maxShieldGoldHullTint : Color.white;
            hullColor.a = hullRenderer.color.a;
            hullRenderer.color = hullColor;
        }

        if (shieldRenderer == null)
        {
            return;
        }

        if (level <= 0)
        {
            shieldRenderer.enabled = false;
            if (shieldCollider != null)
            {
                shieldCollider.enabled = false;
            }
            return;
        }

        Sprite targetSprite = level switch
        {
            1 => shieldLv1Sprite,
            2 => shieldLv2Sprite,
            3 => shieldLv3Sprite,
            _ => shieldLv4Sprite
        };

        shieldRenderer.enabled = targetSprite != null;
        if (shieldCollider != null)
        {
            shieldCollider.enabled = true;
            shieldCollider.radius = level <= 2 ? 0.28f : 0.52f;
        }

        if (targetSprite == null)
        {
            return;
        }

        shieldRenderer.sprite = targetSprite;
        lastActiveShieldSprite = targetSprite;
        if (level <= 2)
        {
            // Lv1 (green) and Lv2 (blue) sit in front of the player's nose
            shieldRenderer.transform.localPosition = new Vector3(frontShieldOffset.x, frontShieldOffset.y, 0f);
            shieldRenderer.transform.localScale = Vector3.one * frontShieldScale;
        }
        else if (level == 3)
        {
            // Lv3 (round shield) centers over the whole player
            shieldRenderer.transform.localPosition = Vector3.zero;
            shieldRenderer.transform.localScale = Vector3.one * roundShieldScale;
        }
        else
        {
            // Lv4 (max gold shield) overlays the gold outline centered on the ship
            shieldRenderer.transform.localPosition = Vector3.zero;
            shieldRenderer.transform.localScale = Vector3.one * maxShieldScale;
        }
    }

    /// <summary>Tints the engine flame renderer for Jets Lv0 (default), Lv1 (blue), or Lv2 (green).</summary>
    private void ApplyJetsFlameTint(int jetsLevel)
    {
        if (engineFxRenderer == null)
        {
            return;
        }

        Color tint = jetsLevel == 2 ? jetsLv2FlameTint : (jetsLevel == 1 ? jetsLv1FlameTint : jetsLv0FlameTint);
        tint.a = engineFxRenderer.color.a;
        engineFxRenderer.color = tint;
    }

    /// <summary>Creates an initially hidden pure-white silhouette SpriteRenderer for hit-flash feedback.</summary>
    private SpriteRenderer CreateFlashOverlay(string objName, Transform parent, SpriteRenderer referenceRenderer, int sortingOrder)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        if (referenceRenderer != null)
        {
            sr.sortingLayerID = referenceRenderer.sortingLayerID;
        }
        sr.sortingOrder = sortingOrder;
        if (whiteFlashMaterial != null)
        {
            sr.sharedMaterial = whiteFlashMaterial;
        }
        sr.color = new Color(1f, 1f, 1f, 0f);
        sr.enabled = false;
        return sr;
    }

    /// <summary>Flashes the player's hull sprite pure white on taking HP damage.</summary>
    private void FlashHullWhite()
    {
        if (hullFlashRenderer == null || hullRenderer == null || hullRenderer.sprite == null)
        {
            return;
        }

        PlaySpriteWhiteFlash(hullFlashRenderer, hullRenderer.sprite);
    }

    /// <summary>Flashes the active in-world shield sprite pure white on taking shield damage.</summary>
    private void FlashShieldWhite()
    {
        if (shieldFlashRenderer == null)
        {
            return;
        }

        Sprite target = (shieldRenderer != null && shieldRenderer.sprite != null)
            ? shieldRenderer.sprite
            : lastActiveShieldSprite;

        if (target != null)
        {
            PlaySpriteWhiteFlash(shieldFlashRenderer, target);
        }
    }

    /// <summary>Tweens a white silhouette overlay from peak alpha down to 0 via DOTween.</summary>
    private void PlaySpriteWhiteFlash(SpriteRenderer flashSr, Sprite sprite)
    {
        flashSr.DOKill();
        flashSr.sprite = sprite;
        flashSr.color = new Color(1f, 1f, 1f, hitFlashPeakAlpha);
        flashSr.enabled = true;

        flashSr.DOFade(0f, hitFlashDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(flashSr.gameObject)
            .OnComplete(() =>
            {
                if (flashSr != null)
                {
                    flashSr.enabled = false;
                }
            });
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

        if (hullRenderer != null)
        {
            sr.sortingLayerID = hullRenderer.sortingLayerID;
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
        visualRoot.localRotation = Quaternion.identity;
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
