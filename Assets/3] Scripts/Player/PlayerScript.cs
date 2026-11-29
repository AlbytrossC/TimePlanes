using UnityEngine;
using UnityEngine.InputSystem;

// Handles player movement, shooting modes, timeline swap input, health, and post-hit invulnerability
public class PlayerScript : MonoBehaviour
{
    #region Inspector Settings
    [Header("Health, Shield & Fuel")]
    [SerializeField] private int maxHP = 100;
    [SerializeField] private int maxShield = 100;
    [SerializeField] private int startingShield = 100;
    [SerializeField] private int maxFuel = 100;
    [SerializeField] private int startingFuel = 0;
    [SerializeField] private int startingLives = 3;
    [SerializeField] private int collisionDamage = 25;

    [Header("Ghost Mode (Invulnerability)")]
    [SerializeField] private float ghostDuration = 2.5f;
    [Range(0f, 1f)] [SerializeField] private float ghostAlpha = 0.4f;
    [SerializeField] private float ghostFlickerOnTime = 0.1f;
    [SerializeField] private float ghostFlickerOffTime = 0.1f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;

    public enum ShootingMode
    {
        Single,
        Double,
        Triple,
        Wide
    }

    [Header("Weapons")]
    [SerializeField] private ShootingMode shootingMode = ShootingMode.Single;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject muzzleFlashPrefab;
    [SerializeField] private float fireRate = 8f;
    [SerializeField] private float muzzleOffsetY = 0.45f;
    [SerializeField] private float wingOffsetX = 0.22f;
    [SerializeField] private float wingOffsetY = 0.08f;
    [Range(0f, 45f)] [SerializeField] private float wideAngleDegrees = 18f;

    [Header("Play Area Clamp")]
    [SerializeField] private float playAreaPadding = 0.5f;

    [Header("References")]
    public GameObject sprite;
    public GameObject hitbox;
    #endregion

    #region Runtime State
    public int MaxHP => maxHP;
    public int CurrentHP { get; private set; }
    public int MaxShield => maxShield;
    public int CurrentShield { get; private set; }
    public int MaxFuel => maxFuel;
    public int CurrentFuel { get; private set; }
    public int CurrentLives { get; private set; }
    public Vector2 MoveInput { get; private set; }
    public bool IsGhostMode => ghostTimer > 0f;

    public event System.Action<int, int> OnHealthChanged;
    public event System.Action<int, int> OnShieldChanged;
    public event System.Action<int, int> OnFuelChanged;
    public event System.Action<int> OnLivesChanged;

    private InputAction moveAction;
    private InputAction primaryAction;
    private InputAction secondaryAction;
    private InputAction timeSwapAction;
    private Camera mainCamera;
    private SpriteRenderer playerRenderer;
    private float ghostTimer;
    private float flickerTimer;
    private bool flickerVisible;
    private float fireCooldown;
    #endregion

    #region Lifecycle & Input Setup
    /// <summary>Initialises health, shield, fuel, lives, caches references, and binds keyboard/gamepad inputs.</summary>
    private void Awake()
    {
        CurrentHP = maxHP;
        CurrentShield = Mathf.Clamp(startingShield, 0, maxShield);
        CurrentFuel = Mathf.Clamp(startingFuel, 0, maxFuel);
        CurrentLives = Mathf.Max(0, startingLives);

        if (sprite == null)
        {
            sprite = transform.Find("Sprite")?.gameObject;
        }
        if (hitbox == null)
        {
            hitbox = transform.Find("Hitbox")?.gameObject;
        }

        mainCamera = Camera.main;
        playerRenderer = GetComponentInChildren<SpriteRenderer>();

        // Movement: WASD + Gamepad Left Stick
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        // Primary fire: ',' key + Gamepad South button
        primaryAction = new InputAction("Primary", InputActionType.Button, "<Keyboard>/comma");
        primaryAction.AddBinding("<Gamepad>/buttonSouth");

        // Secondary (cycle weapon mode): '.' key + Gamepad East button
        secondaryAction = new InputAction("Secondary", InputActionType.Button, "<Keyboard>/period");
        secondaryAction.AddBinding("<Gamepad>/buttonEast");

        // Time-Swap: '/' key + Gamepad North button
        timeSwapAction = new InputAction("TimeSwap", InputActionType.Button, "<Keyboard>/slash");
        timeSwapAction.AddBinding("<Gamepad>/buttonNorth");
    }

    /// <summary>Enables all player input actions.</summary>
    private void OnEnable()
    {
        moveAction.Enable();
        primaryAction.Enable();
        secondaryAction.Enable();
        timeSwapAction.Enable();
    }

    /// <summary>Disables all player input actions.</summary>
    private void OnDisable()
    {
        moveAction.Disable();
        primaryAction.Disable();
        secondaryAction.Disable();
        timeSwapAction.Disable();
    }

    /// <summary>Disposes input actions when the player object is destroyed.</summary>
    private void OnDestroy()
    {
        moveAction.Dispose();
        primaryAction.Dispose();
        secondaryAction.Dispose();
        timeSwapAction.Dispose();
    }

    /// <summary>Runs movement, clamping, button inputs, and ghost mode timers while unpaused.</summary>
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        MovePlayer();
        ClampToPlayArea();
        HandleButtons();
        UpdateGhostMode();
    }
    #endregion

    #region Movement & Clamping
    /// <summary>Moves the player based on the current movement input.</summary>
    private void MovePlayer()
    {
        MoveInput = moveAction.ReadValue<Vector2>();
        transform.position += (Vector3)(MoveInput * moveSpeed * Time.deltaTime);
    }

    /// <summary>Keeps the player sprite inside the visible level strip plus padding.</summary>
    private void ClampToPlayArea()
    {
        Rect area = GetPlayArea();
        if (area.width <= 0f || area.height <= 0f)
        {
            return;
        }

        float halfW = playerRenderer != null ? playerRenderer.bounds.extents.x : 0f;
        float halfH = playerRenderer != null ? playerRenderer.bounds.extents.y : 0f;

        float minX = area.xMin + halfW + playAreaPadding;
        float maxX = area.xMax - halfW - playAreaPadding;
        float minY = area.yMin + halfH + playAreaPadding;
        float maxY = area.yMax - halfH - playAreaPadding;

        Vector3 pos = transform.position;
        pos.x = maxX <= minX ? area.center.x : Mathf.Clamp(pos.x, minX, maxX);
        pos.y = maxY <= minY ? area.center.y : Mathf.Clamp(pos.y, minY, maxY);
        transform.position = pos;
    }

    /// <summary>Gets the playable world rect from LevelScroller, or falls back to the camera view.</summary>
    private Rect GetPlayArea()
    {
        if (LevelScroller.Instance != null)
        {
            return LevelScroller.Instance.GetPlayArea();
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
        if (mainCamera == null)
        {
            return new Rect(0f, 0f, 0f, 0f);
        }

        float halfH = mainCamera.orthographicSize;
        float halfW = halfH * mainCamera.aspect;
        Vector3 c = mainCamera.transform.position;
        return new Rect(c.x - halfW, c.y - halfH, halfW * 2f, halfH * 2f);
    }
    #endregion

    #region Shooting & Actions
    /// <summary>Handles shooting cooldowns, cycling fire modes, and triggering timeline swaps.</summary>
    private void HandleButtons()
    {
        fireCooldown = Mathf.Max(0f, fireCooldown - Time.deltaTime);

        if (primaryAction.IsPressed() && fireCooldown <= 0f)
        {
            Fire();
            fireCooldown = 1f / fireRate;
        }

        if (secondaryAction.WasPressedThisFrame())
        {
            int count = System.Enum.GetValues(typeof(ShootingMode)).Length;
            shootingMode = (ShootingMode)(((int)shootingMode + 1) % count);
            Debug.Log("Shooting mode: " + shootingMode);
        }

        if (timeSwapAction.WasPressedThisFrame())
        {
            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.SwapTimeline();
            }
            else
            {
                Debug.LogWarning("No LevelManager in the scene to swap timelines.");
            }
        }
    }

    /// <summary>Spawns bullets according to the active shooting mode.</summary>
    private void Fire()
    {
        if (bulletPrefab == null)
        {
            return;
        }

        switch (shootingMode)
        {
            case ShootingMode.Single:
                SpawnBullet(new Vector2(0f, muzzleOffsetY), 0f);
                break;

            case ShootingMode.Double:
                SpawnBullet(new Vector2(-wingOffsetX, wingOffsetY), 0f);
                SpawnBullet(new Vector2(wingOffsetX, wingOffsetY), 0f);
                break;

            case ShootingMode.Triple:
                SpawnBullet(new Vector2(0f, muzzleOffsetY), 0f);
                SpawnBullet(new Vector2(-wingOffsetX, wingOffsetY), 0f);
                SpawnBullet(new Vector2(wingOffsetX, wingOffsetY), 0f);
                break;

            case ShootingMode.Wide:
                SpawnBullet(new Vector2(0f, muzzleOffsetY), 0f);
                SpawnBullet(new Vector2(-wingOffsetX, wingOffsetY), wideAngleDegrees);
                SpawnBullet(new Vector2(wingOffsetX, wingOffsetY), -wideAngleDegrees);
                break;
        }
    }

    /// <summary>Instantiates a bullet and optional muzzle flash at the given offset and angle.</summary>
    private void SpawnBullet(Vector2 localOffset, float angleDegrees)
    {
        Vector3 spawnPos = transform.position + (Vector3)localOffset;
        Quaternion bulletRot = bulletPrefab.transform.rotation * Quaternion.Euler(0f, 0f, angleDegrees);
        GameObject go = Instantiate(bulletPrefab, spawnPos, bulletRot);

        if (angleDegrees != 0f && go.TryGetComponent(out Projectile proj))
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, angleDegrees) * Vector2.up;
            proj.SetDirection(dir);
        }

        if (muzzleFlashPrefab != null)
        {
            Quaternion flashRot = Quaternion.Euler(0f, 0f, angleDegrees);
            GameObject flash = Instantiate(muzzleFlashPrefab, transform);
            flash.transform.localPosition = new Vector3(
                localOffset.x / transform.localScale.x,
                localOffset.y / transform.localScale.y,
                0f);
            flash.transform.localRotation = flashRot;
        }
    }
    #endregion

    #region Health, Shield, Fuel & Ghost Mode
    /// <summary>Applies damage (shield absorbs first, remainder hits HP) and triggers ghost mode or death.</summary>
    public void TakeDamage(int damage)
    {
        if (IsGhostMode || damage <= 0 || CurrentHP <= 0)
        {
            return;
        }

        int remaining = damage;
        if (CurrentShield > 0)
        {
            int absorbed = Mathf.Min(CurrentShield, remaining);
            CurrentShield -= absorbed;
            remaining -= absorbed;
            OnShieldChanged?.Invoke(CurrentShield, maxShield);
        }

        if (remaining > 0)
        {
            CurrentHP = Mathf.Max(0, CurrentHP - remaining);
            OnHealthChanged?.Invoke(CurrentHP, maxHP);
        }

        Debug.Log($"Player took {damage} damage. SHLD: {CurrentShield}/{maxShield}, HP: {CurrentHP}/{maxHP}");

        if (CurrentHP <= 0)
        {
            Die();
        }
        else
        {
            EnterGhostMode();
        }
    }

    /// <summary>Restores player HP by any integer amount (clamped to maxHP).</summary>
    public void Heal(int amount)
    {
        if (amount == 0) return;
        CurrentHP = Mathf.Clamp(CurrentHP + amount, 0, maxHP);
        OnHealthChanged?.Invoke(CurrentHP, maxHP);
    }

    /// <summary>Adjusts player Shield by any integer amount (clamped to 0..maxShield).</summary>
    public void AddShield(int amount)
    {
        if (amount == 0) return;
        CurrentShield = Mathf.Clamp(CurrentShield + amount, 0, maxShield);
        OnShieldChanged?.Invoke(CurrentShield, maxShield);
    }

    /// <summary>Adjusts player Fuel by any integer amount (clamped to 0..maxFuel).</summary>
    public void AddFuel(int amount)
    {
        if (amount == 0) return;
        CurrentFuel = Mathf.Clamp(CurrentFuel + amount, 0, maxFuel);
        OnFuelChanged?.Invoke(CurrentFuel, maxFuel);
    }

    /// <summary>Consumes fuel by the given amount if available, returning true on success.</summary>
    public bool ConsumeFuel(int amount)
    {
        if (amount <= 0 || CurrentFuel < amount) return false;
        CurrentFuel -= amount;
        OnFuelChanged?.Invoke(CurrentFuel, maxFuel);
        return true;
    }

    /// <summary>Starts the post-hit invulnerability timer and sprite flicker.</summary>
    private void EnterGhostMode()
    {
        if (ghostDuration <= 0f)
        {
            return;
        }
        ghostTimer = ghostDuration;
        flickerVisible = true;
        flickerTimer = ghostFlickerOnTime;
        SetSpriteAlpha(ghostAlpha);
    }

    /// <summary>Counts down invulnerability and flickers the player sprite alpha.</summary>
    private void UpdateGhostMode()
    {
        if (ghostTimer <= 0f)
        {
            return;
        }

        ghostTimer -= Time.deltaTime;
        if (ghostTimer <= 0f)
        {
            ghostTimer = 0f;
            SetSpriteAlpha(1f);
            return;
        }

        flickerTimer -= Time.deltaTime;
        if (flickerTimer <= 0f)
        {
            flickerVisible = !flickerVisible;
            flickerTimer = flickerVisible ? ghostFlickerOnTime : ghostFlickerOffTime;
            SetSpriteAlpha(flickerVisible ? ghostAlpha : 0f);
        }
    }

    /// <summary>Sets the alpha transparency of all player ship sprite layers.</summary>
    private void SetSpriteAlpha(float alpha)
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Color c = renderers[i].color;
            c.a = alpha;
            renderers[i].color = c;
        }
    }

    /// <summary>Handles player death by resetting visuals and pausing the level for now.</summary>
    private void Die()
    {
        ghostTimer = 0f;
        SetSpriteAlpha(1f);
        Debug.Log("Player destroyed.");

        PauseManager pause = FindFirstObjectByType<PauseManager>();
        if (pause != null)
        {
            pause.Pause();
        }
    }

    /// <summary>Deals collision damage to both the player and enemy on contact.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsGhostMode)
        {
            return;
        }

        EnemyScript enemy = other.GetComponentInParent<EnemyScript>();
        if (enemy != null)
        {
            TakeDamage(collisionDamage);
            if (!enemy.IsInAlternateForm)
            {
                enemy.TakeDamage(collisionDamage);
            }
            return;
        }

        if (other.GetComponentInParent<EnemyProjectile>() != null)
        {
            return;
        }

        if (other.GetComponentInParent<TimelineAnimatedSprite>() != null)
        {
            TakeDamage(collisionDamage);
        }
    }
    #endregion
}
