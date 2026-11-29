using UnityEngine;

// Handles an enemy's runtime health, death/explosion, and showing or hiding per timeline
public class EnemyScript : MonoBehaviour
{
    [SerializeField] private EnemyDefinition definition;
    [SerializeField] private GameObject explosionPrefab;

    private int currentHP;
    private GameObject spriteObj;
    private GameObject hitboxObj;
    private bool subscribed;
    private bool isDead;

    public EnemyDefinition Definition => definition;
    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

    /// <summary>Sets starting HP and finds the Sprite and Hitbox child objects.</summary>
    private void Awake()
    {
        currentHP = definition != null ? definition.maxHP : 1;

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

    /// <summary>Toggles the enemy's sprite and hitbox based on whether it exists in this timeline.</summary>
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

        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }

        // Scoring and drops can hook in here later
        Destroy(gameObject);
    }
}
