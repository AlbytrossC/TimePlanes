using UnityEngine;

// Handles an enemy's runtime health, death/explosion, and showing or hiding per timeline
public class EnemyScript : MonoBehaviour
{
    [SerializeField] private EnemyDefinition definition;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject alternateTimelinePrefab;

    [Header("Pickup Drops & Rewards")]
    [SerializeField] private GameObject pickupPrefab;
    [Range(0f, 1f)] [SerializeField] private float pickupDropChance = 0.15f;
    [Range(0f, 1f)] [SerializeField] private float pastPickupDropChance = 0.25f;
    [SerializeField] private int fuelOnKill = 5;

    private int currentHP;
    private GameObject spriteObj;
    private GameObject hitboxObj;
    private GameObject alternateInstance;
    private bool subscribed;
    private bool isDead;

    public EnemyDefinition Definition => definition;
    public int CurrentHP => currentHP;
    public bool IsDead => isDead;
    public bool IsInAlternateForm { get; private set; }

    /// <summary>Sets starting HP, finds Sprite/Hitbox children, and ensures an EnemyShooter is attached.</summary>
    private void Awake()
    {
        if (definition != null)
        {
            Timeline startTimeline = LevelManager.Instance != null ? LevelManager.Instance.CurrentTimeline : Timeline.Future;
            EnemyTimelineStats stats = definition.GetStats(startTimeline);
            currentHP = stats.maxHP > 0 ? stats.maxHP : Mathf.Max(1, definition.maxHP);
        }
        else
        {
            currentHP = 1;
        }

        Transform spriteTransform = transform.Find("Sprite");
        Transform hitboxTransform = transform.Find("Hitbox");
        if (spriteTransform != null)
        {
            spriteObj = spriteTransform.gameObject;
        }
        if (hitboxTransform != null)
        {
            hitboxObj = hitboxTransform.gameObject;
        }

        if (GetComponent<EnemyShooter>() == null)
        {
            gameObject.AddComponent<EnemyShooter>();
        }
    }

    /// <summary>Returns the enemy's move speed for the current timeline (falling back to Definition.moveSpeed).</summary>
    public float GetCurrentMoveSpeed()
    {
        if (definition == null)
        {
            return 3.2f;
        }

        Timeline timeline = LevelManager.Instance != null ? LevelManager.Instance.CurrentTimeline : Timeline.Future;
        EnemyTimelineStats stats = definition.GetStats(timeline);
        return stats.moveSpeed > 0f ? stats.moveSpeed : definition.moveSpeed;
    }

    /// <summary>Subscribes to timeline swaps when enabled.</summary>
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

    /// <summary>Unsubscribes from timeline swaps when disabled.</summary>
    private void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged -= HandleTimelineChanged;
            subscribed = false;
        }
    }

    /// <summary>Connects to LevelManager and applies the current timeline visibility.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimeline(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when the active timeline changes.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimeline(newTimeline);
    }

    /// <summary>Toggles the enemy's sprite/hitbox or swaps to its alternate-timeline prefab (e.g. Bullet_2) per timeline.</summary>
    private void ApplyTimeline(Timeline timeline)
    {
        if (definition == null)
        {
            return;
        }

        bool exists = timeline == Timeline.Past ? definition.existsInPast : definition.existsInFuture;
        if (spriteObj != null)
        {
            spriteObj.SetActive(exists);
        }
        if (hitboxObj != null)
        {
            hitboxObj.SetActive(exists);
        }

        GameObject altPrefab = alternateTimelinePrefab != null ? alternateTimelinePrefab : definition.alternateTimelinePrefab;
        bool useAlternate = !exists && altPrefab != null;
        IsInAlternateForm = useAlternate;

        if (useAlternate)
        {
            if (alternateInstance == null)
            {
                alternateInstance = Instantiate(altPrefab, transform);
                alternateInstance.transform.localPosition = Vector3.zero;
                alternateInstance.transform.localRotation = Quaternion.identity;

                // Parent enemy already handles off-screen cleanup
                DestroyWhenOffscreen offscreen = alternateInstance.GetComponent<DestroyWhenOffscreen>();
                if (offscreen != null)
                {
                    offscreen.enabled = false;
                }

                TimelineAnimatedSprite anim = alternateInstance.GetComponentInChildren<TimelineAnimatedSprite>();
                if (anim != null)
                {
                    anim.SetAlwaysVisible(true);
                }
            }
            alternateInstance.SetActive(true);
        }
        else if (alternateInstance != null)
        {
            alternateInstance.SetActive(false);
        }
    }

    /// <summary>Reduces the enemy's HP and triggers death if it hits zero.</summary>
    public void TakeDamage(int damage)
    {
        if (isDead)
        {
            return;
        }

        currentHP -= damage;
        if (currentHP <= 0)
        {
            Die();
        }
    }

    /// <summary>Destroys the enemy cleanly when collected as an alternate-timeline pickup (no K.I.A./M.I.A.).</summary>
    public void CollectAsPickup()
    {
        if (isDead)
        {
            return;
        }
        isDead = true;
        Destroy(gameObject);
    }

    /// <summary>Spawns the explosion effect (if assigned), records a K.I.A., and destroys the enemy.</summary>
    private void Die()
    {
        if (isDead)
        {
            return;
        }
        isDead = true;

        if (KillsPanelUI.Instance != null)
        {
            KillsPanelUI.Instance.RecordKill(definition);
        }

        if (fuelOnKill > 0)
        {
            PlayerScript player = PlayerScript.Instance != null ? PlayerScript.Instance : FindFirstObjectByType<PlayerScript>();
            if (player != null)
            {
                player.AddFuel(fuelOnKill);
            }
        }

        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }

        bool inPast = LevelManager.Instance != null && LevelManager.Instance.CurrentTimeline == Timeline.Past;
        float dropChance = inPast ? pastPickupDropChance : pickupDropChance;
        if (pickupPrefab != null && Random.value <= dropChance)
        {
            GameObject drop = Instantiate(pickupPrefab, transform.position, Quaternion.identity);
            PickupItem pickup = drop.GetComponent<PickupItem>();
            if (pickup != null)
            {
                pickup.ConfigureRandom();
            }
        }

        // Scoring and drops can hook in here later
        Destroy(gameObject);
    }
}
