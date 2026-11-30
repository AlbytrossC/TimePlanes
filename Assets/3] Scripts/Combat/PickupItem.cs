using UnityEngine;

// All collectible refill, gear upgrade (+), and temporary weapon override pickup types
public enum PickupType
{
    Health,
    Shield,
    Fuel,
    Bomb,
    GunPlus,
    ShieldPlus,
    JetsPlus,
    BombPlus,
    GunWide,
    GunLazer
}

// Unified dropdown-driven Pickup prefab supporting all 10 types, per-type Texture #27 glow, next-level + icons, and ground-scroll drift
public class PickupItem : MonoBehaviour
{
    #region Inspector Settings
    [Header("Pickup Selection")]
    [SerializeField] private PickupType pickupType = PickupType.Health;
    [SerializeField] private int refillAmount = 10;
    [SerializeField] private int fuelRefillAmount = 20;
    [SerializeField] private bool scrollWithLevel = true;

    [Header("Backdrop Glow (Texture #27)")]
    [SerializeField] private SpriteRenderer glowRenderer;
    [SerializeField] private float glowOpacity = 0.80f;
    [SerializeField] private float glowScale = 0.575f;

    [Header("Pickup Sprites")]
    [SerializeField] private Sprite healthSprite;
    [SerializeField] private Sprite shieldSprite;
    [SerializeField] private Sprite[] fuelAnimFrames;
    [SerializeField] private float fuelAnimFps = 12f;
    [SerializeField] private Sprite bombSprite;
    [SerializeField] private Sprite bombPlusSprite;
    [SerializeField] private Sprite gunWideSprite;
    [SerializeField] private Sprite gunLazerSprite;

    [Header("Dynamic Next-Level Upgrade Sprites")]
    [SerializeField] private Sprite[] gunPlusLevelSprites;
    [SerializeField] private Sprite[] shieldPlusLevelSprites;
    [SerializeField] private Sprite[] jetsPlusLevelSprites;
    [SerializeField] private Sprite[] nextLevelSprites;
    #endregion

    #region Runtime State
    private SpriteRenderer spriteRenderer;
    private PlayerScript cachedPlayer;
    private float animTimer;
    private int animFrame;
    private bool collected;

    public PickupType Type => pickupType;
    #endregion

    #region Lifecycle
    /// <summary>Caches the icon and glow SpriteRenderers on Awake.</summary>
    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (glowRenderer == null)
        {
            Transform glowChild = transform.Find("Glow");
            if (glowChild != null)
            {
                glowRenderer = glowChild.GetComponent<SpriteRenderer>();
            }
        }
    }

    /// <summary>Applies visuals for the selected PickupType and subscribes to player gear upgrades.</summary>
    private void Start()
    {
        cachedPlayer = FindFirstObjectByType<PlayerScript>();
        if (cachedPlayer != null)
        {
            cachedPlayer.OnGearChanged += RefreshVisuals;
        }
        RefreshVisuals();
    }

    /// <summary>Unsubscribes from player gear upgrades when destroyed.</summary>
    private void OnDestroy()
    {
        if (cachedPlayer != null)
        {
            cachedPlayer.OnGearChanged -= RefreshVisuals;
        }
    }

    /// <summary>Drifts idle pickups downward with the level scroll and steps the Fuel spin animation.</summary>
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        // Only drift with the background when standalone (not parented to a moving enemy)
        if (scrollWithLevel && transform.parent == null && LevelScroller.Instance != null)
        {
            transform.position += Vector3.down * (LevelScroller.Instance.ScrollSpeed * Time.deltaTime);
        }

        if (pickupType == PickupType.Fuel && spriteRenderer != null && fuelAnimFrames != null && fuelAnimFrames.Length > 1 && fuelAnimFps > 0f)
        {
            animTimer += Time.deltaTime;
            float step = 1f / fuelAnimFps;
            if (animTimer >= step)
            {
                animTimer -= step;
                animFrame = (animFrame + 1) % fuelAnimFrames.Length;
                spriteRenderer.sprite = fuelAnimFrames[animFrame];
            }
        }
    }
    #endregion

    #region Configuration & Visuals
    /// <summary>Configures the pickup type at runtime and updates its icon and glow colour immediately.</summary>
    public void Configure(PickupType type, int amount = 10)
    {
        pickupType = type;
        refillAmount = amount;
        if (type == PickupType.Fuel)
        {
            fuelRefillAmount = amount;
        }
        animFrame = 0;
        animTimer = 0f;
        RefreshVisuals();
    }

    /// <summary>Assigns a random PickupType from all 10 available pickup types.</summary>
    public void ConfigureRandom()
    {
        int count = System.Enum.GetValues(typeof(PickupType)).Length;
        PickupType chosen = (PickupType)Random.Range(0, count);
        int amount = chosen == PickupType.Fuel ? (fuelRefillAmount > 0 ? fuelRefillAmount : 20) : 10;
        Configure(chosen, amount);
    }

    /// <summary>Syncs the icon sprite (including dynamic next-level + sprites) and per-type Texture #27 glow colour.</summary>
    public void RefreshVisuals()
    {
        if (spriteRenderer != null)
        {
            Sprite targetSprite = ResolveIconSprite();
            if (targetSprite != null)
            {
                spriteRenderer.sprite = targetSprite;
            }
        }

        if (glowRenderer != null)
        {
            Color glowColor = GetGlowColor(pickupType);
            glowColor.a = glowOpacity;
            glowRenderer.color = glowColor;
            glowRenderer.transform.localScale = Vector3.one * glowScale;
        }
    }

    /// <summary>Returns the appropriate static, animated, or next-level + sprite for the current PickupType.</summary>
    private Sprite ResolveIconSprite()
    {
        switch (pickupType)
        {
            case PickupType.Health:
                return healthSprite;
            case PickupType.Shield:
                return shieldSprite;
            case PickupType.Fuel:
                return (fuelAnimFrames != null && fuelAnimFrames.Length > 0) ? fuelAnimFrames[0] : null;
            case PickupType.Bomb:
                return bombSprite;
            case PickupType.BombPlus:
                return bombPlusSprite;
            case PickupType.GunWide:
                return gunWideSprite;
            case PickupType.GunLazer:
                return gunLazerSprite;
            case PickupType.GunPlus:
                return GetNextLevelSprite(gunPlusLevelSprites, cachedPlayer != null ? cachedPlayer.GunLevel : 0);
            case PickupType.ShieldPlus:
                return GetNextLevelSprite(shieldPlusLevelSprites, cachedPlayer != null ? cachedPlayer.ShieldLevel : 0);
            case PickupType.JetsPlus:
                return GetNextLevelSprite(jetsPlusLevelSprites, cachedPlayer != null ? cachedPlayer.JetsLevel : 0);
            default:
                return null;
        }
    }

    /// <summary>Picks the next-level sprite (index = currentLevel, clamped) with fallback to legacy nextLevelSprites.</summary>
    private Sprite GetNextLevelSprite(Sprite[] sprites, int currentLevel)
    {
        Sprite[] source = (sprites != null && sprites.Length > 0) ? sprites : nextLevelSprites;
        if (source == null || source.Length == 0)
        {
            return null;
        }
        int index = Mathf.Clamp(currentLevel, 0, source.Length - 1);
        return source[index];
    }

    /// <summary>Returns the configured Texture #27 glow colour for each PickupType.</summary>
    private static Color GetGlowColor(PickupType type)
    {
        return type switch
        {
            PickupType.Health => new Color(0.133f, 0.773f, 0.369f, 1f),     // Green (#22c55e)
            PickupType.Shield => new Color(0.231f, 0.510f, 0.965f, 1f),     // Blue (#3b82f6)
            PickupType.Fuel => new Color(0.518f, 0.800f, 0.086f, 1f),       // Lime (#84cc16)
            PickupType.Bomb => new Color(0.980f, 0.800f, 0.082f, 1f),       // Yellow (#facc15)
            PickupType.GunPlus => new Color(0.961f, 0.725f, 0.259f, 1f),    // Amber (#f5b942)
            PickupType.ShieldPlus => new Color(0.231f, 0.510f, 0.965f, 1f), // Blue (#3b82f6)
            PickupType.JetsPlus => new Color(0.659f, 0.333f, 0.969f, 1f),   // Violet (#a855f7)
            PickupType.BombPlus => new Color(0.980f, 0.800f, 0.082f, 1f),   // Yellow (#facc15)
            PickupType.GunWide => new Color(0.961f, 0.725f, 0.259f, 1f),    // Amber (#f5b942)
            PickupType.GunLazer => new Color(0.961f, 0.725f, 0.259f, 1f),   // Amber (#f5b942)
            _ => Color.white
        };
    }
    #endregion

    #region Collection
    /// <summary>Applies the pickup effect when the player touches this pickup.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
        {
            return;
        }

        PlayerScript player = other.GetComponentInParent<PlayerScript>();
        if (player == null)
        {
            return;
        }

        collected = true;
        ApplyEffect(player);

        EnemyScript parentEnemy = GetComponentInParent<EnemyScript>();
        if (parentEnemy != null)
        {
            parentEnemy.CollectAsPickup();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>Dispatches the refill, gear upgrade, or temporary weapon override to the player.</summary>
    private void ApplyEffect(PlayerScript player)
    {
        switch (pickupType)
        {
            case PickupType.Health:
                player.Heal(refillAmount > 0 ? refillAmount : 10);
                break;
            case PickupType.Shield:
                player.AddShield(refillAmount > 0 ? refillAmount : 10);
                break;
            case PickupType.Fuel:
                player.AddFuel(fuelRefillAmount > 0 ? fuelRefillAmount : 20);
                break;
            case PickupType.Bomb:
                player.AddBombs(1);
                break;
            case PickupType.GunPlus:
                player.UpgradeGun();
                break;
            case PickupType.ShieldPlus:
                player.UpgradeShield();
                break;
            case PickupType.JetsPlus:
                player.UpgradeJets();
                break;
            case PickupType.BombPlus:
                player.UpgradeBomb();
                break;
            case PickupType.GunWide:
                player.ActivateWideGun(10f);
                break;
            case PickupType.GunLazer:
                player.ActivateLazerGun(6f);
                break;
        }
    }
    #endregion
}
