using UnityEngine;
using UnityEngine.InputSystem;

// Handles player movement, shooting modes, timeline swap input, health/shield, collision ticks, and life-loss Ghost Mode
public class PlayerScript : MonoBehaviour
{
    #region Inspector Settings
    [Header("Health, Shield & Fuel")]
    [SerializeField] private int maxHP = 100;
    [SerializeField] private int maxFuel = 100;
    [SerializeField] private int startingFuel = 0;
    [SerializeField] private float pastFuelDrainPerSecond = 5f;
    [SerializeField] private int startingLives = 3;
    [SerializeField] private int collisionDamage = 15;
    [SerializeField] private float collisionTickCooldown = 0.5f;

    [Header("Upgrade Multipliers & Bombs")]
    [SerializeField] private float jetsLv1Multiplier = 1.25f;
    [SerializeField] private float jetsLv2Multiplier = 1.5f;
    [SerializeField] private GameObject bombPrefab;
    [SerializeField] private Sprite[] bombLevelSprites;
    [SerializeField] private GameObject bombExplosionPrefab;
    [SerializeField] private Sprite[] lazerBeamFrames;
    [SerializeField] private Sprite lazerEndGlowSprite;
    [SerializeField] private float lazerAnimFps = 14f;
    [SerializeField] private float lazerBeamWidth = 0.45f;
    [SerializeField] private float lazerTickRate = 12f;
    [SerializeField] private int lazerDamagePerTick = 1;

    [Header("Ghost Mode (Life-Loss Invulnerability)")]
    [SerializeField] private float ghostDuration = 5f;
    [Range(0f, 1f)] [SerializeField] private float ghostAlpha = 0.4f;
    [SerializeField] private float ghostFlickerOnTime = 0.1f;
    [SerializeField] private float ghostFlickerOffTime = 0.1f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float flyoutSpeed = 6.5f;
    [SerializeField] private float flyoutOffscreenMargin = 1.5f;

    /// <summary>Active primary weapon firing pattern (permanent Single/Double/Triple or temporary Wide/Lazer).</summary>
    public enum ShootingMode
    {
        Single,
        Double,
        Triple,
        Wide,
        Lazer
    }

    [Header("Weapons")]
    [SerializeField] private ShootingMode shootingMode = ShootingMode.Single;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private GameObject doubleBulletPrefab;
    [SerializeField] private GameObject tripleBulletPrefab;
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
    public static PlayerScript Instance { get; private set; }

    public int MaxHP => maxHP;
    public int CurrentHP { get; private set; }
    public int ShieldLevel { get; private set; }
    public int MaxShield => ShieldLevel * 25;
    public int CurrentShield { get; private set; }
    public int MaxFuel => maxFuel;
    public int CurrentFuel { get; private set; }
    public int LastFuelDelta { get; private set; }
    public int CurrentWarpCharges { get; private set; }
    public int CurrentLives { get; private set; }
    public int GunLevel { get; private set; }
    public int JetsLevel { get; private set; }
    public int BombLevel { get; private set; }
    public int CurrentBombs { get; private set; }
    public ShootingMode ActiveShootingMode => shootingMode;
    public float TempGunTimeRemaining => tempGunTimer;
    public Vector2 MoveInput { get; private set; }
    public bool IsGhostMode => ghostTimer > 0f;

    public event System.Action<int, int> OnHealthChanged;
    public event System.Action<int, int> OnShieldChanged;
    public event System.Action<int, int> OnFuelChanged;
    public event System.Action<int> OnWarpChargesChanged;
    public event System.Action<int> OnLivesChanged;
    public event System.Action<int> OnBombsChanged;
    public event System.Action<int> OnJetsLevelChanged;
    public event System.Action OnGearChanged;
    public event System.Action OnShieldDamaged;
    public event System.Action OnPlayerDamaged;

    private InputAction moveAction;
    private InputAction primaryAction;
    private InputAction secondaryAction;
    private InputAction timeSwapAction;
    private Camera mainCamera;
    private SpriteRenderer playerRenderer;
    private float ghostTimer;
    private float flickerTimer;
    private bool flickerVisible;
    private float collisionCooldownTimer;
    private float pastFuelDrainTimer;
    private float fireCooldown;
    private float tempGunTimer;
    private float lazerTickTimer;
    private float lazerAnimTimer;
    private int lazerAnimFrame;
    private GameObject lazerRoot;
    private SpriteRenderer lazerBeamRenderer;
    private SpriteRenderer lazerBottomGlow;
    private SpriteRenderer lazerTopGlow;
    private ParticleSystem lazerBottomSparks;
    private ParticleSystem lazerTopSparks;
    private bool isLevelCompleteFlyout;
    private bool flyoutPausedGame;
    private LevelScroller subscribedScroller;
    #endregion

    #region Lifecycle & Input Setup
    /// <summary>Initialises stats (all gear levels start at Lv0), caches references, and binds inputs.</summary>
    private void Awake()
    {
        Instance = this;
        CurrentHP = maxHP;
        ShieldLevel = 0;
        CurrentShield = 0;
        GunLevel = 0;
        JetsLevel = 0;
        BombLevel = 0;
        CurrentBombs = 0;
        shootingMode = ShootingMode.Single;
        CurrentFuel = Mathf.Clamp(startingFuel, 0, maxFuel);
        if (LevelProgressManager.PendingLives.HasValue)
        {
            CurrentLives = Mathf.Max(1, LevelProgressManager.PendingLives.Value);
            LevelProgressManager.PendingLives = null;
        }
        else
        {
            CurrentLives = startingLives > 0 ? startingLives : 3;
        }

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

    /// <summary>Subscribes to LevelScroller's end-of-level event.</summary>
    private void Start()
    {
        subscribedScroller = LevelScroller.Instance;
        if (subscribedScroller != null)
        {
            subscribedScroller.OnLevelScrollComplete += BeginLevelCompleteFlyout;
        }
    }

    /// <summary>Disposes input actions, unsubscribes from level events, flushes playtime, and cleans up laser visuals when destroyed.</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        LevelProgressManager.FlushPlaytimeIfDirty();

        if (subscribedScroller != null)
        {
            subscribedScroller.OnLevelScrollComplete -= BeginLevelCompleteFlyout;
        }

        moveAction.Dispose();
        primaryAction.Dispose();
        secondaryAction.Dispose();
        timeSwapAction.Dispose();

        if (lazerRoot != null)
        {
            Destroy(lazerRoot);
        }
    }

    /// <summary>Runs movement, clamping, button inputs, and ghost mode timers while unpaused.</summary>
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        if (CurrentHP > 0)
        {
            LevelProgressManager.AddPlaytime(Time.deltaTime);
        }

        if (collisionCooldownTimer > 0f)
        {
            collisionCooldownTimer -= Time.deltaTime;
        }

        if (isLevelCompleteFlyout)
        {
            UpdateLevelCompleteFlyout();
            return;
        }

        MovePlayer();
        ClampToPlayArea();
        HandleButtons();
        UpdatePastFuelDrain();
        UpdateGhostMode();
    }
    #endregion

    #region Movement & Clamping
    /// <summary>Moves the player based on the current movement input and Jets upgrade level.</summary>
    private void MovePlayer()
    {
        MoveInput = moveAction.ReadValue<Vector2>();
        float speedMult = JetsLevel == 2 ? jetsLv2Multiplier : (JetsLevel == 1 ? jetsLv1Multiplier : 1f);
        transform.position += (Vector3)(MoveInput * (moveSpeed * speedMult) * Time.deltaTime);
    }

    /// <summary>Locks player controls and begins flying the plane straight off the top of the screen.</summary>
    private void BeginLevelCompleteFlyout()
    {
        isLevelCompleteFlyout = true;
        flyoutPausedGame = false;
        SetLazerBeamVisible(false);
        MoveInput = Vector2.up;
    }

    /// <summary>Flies the player upward past the top screen edge, then pauses the game.</summary>
    private void UpdateLevelCompleteFlyout()
    {
        MoveInput = Vector2.up;
        transform.position += Vector3.up * (flyoutSpeed * Time.deltaTime);

        if (flyoutPausedGame)
        {
            return;
        }

        Rect area = GetPlayArea();
        float halfH = playerRenderer != null ? playerRenderer.bounds.extents.y : 0.5f;
        float exitY = (area.height > 0f ? area.yMax : 5f) + halfH + flyoutOffscreenMargin;

        if (transform.position.y >= exitY)
        {
            flyoutPausedGame = true;

            KillsPanelUI killsPanel = KillsPanelUI.Instance != null ? KillsPanelUI.Instance : FindFirstObjectByType<KillsPanelUI>();
            int points = killsPanel != null ? killsPanel.TotalScore : 0;
            int kills = killsPanel != null ? killsPanel.TotalKills : 0;
            int missed = killsPanel != null ? killsPanel.TotalMissed : 0;

            PauseManager pauseManager = FindFirstObjectByType<PauseManager>();
            if (pauseManager != null)
            {
                pauseManager.ShowStageComplete(points, kills, missed);
            }
            else
            {
                Time.timeScale = 0f;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.SetGameState(GameManager.GameState.Paused);
                }
            }
        }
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
    /// <summary>Handles shooting, temporary gun timers, bomb dropping, and timeline swaps.</summary>
    private void HandleButtons()
    {
        UpdateTemporaryGunTimer();
        fireCooldown = Mathf.Max(0f, fireCooldown - Time.deltaTime);

        if (shootingMode == ShootingMode.Lazer)
        {
            UpdateLazerBeam(primaryAction.IsPressed());
        }
        else
        {
            SetLazerBeamVisible(false);
            if (primaryAction.IsPressed() && fireCooldown <= 0f)
            {
                Fire();
                fireCooldown = 1f / fireRate;
            }
        }

        if (secondaryAction.WasPressedThisFrame())
        {
            DropBomb();
        }

        if (timeSwapAction.WasPressedThisFrame())
        {
            TrySwapTimeline();
        }
    }

    /// <summary>Swaps timelines: Future -> Past requires and spends 1 Warp Charge and fills fuel to 100; Past -> Future is free and keeps remaining fuel.</summary>
    private void TrySwapTimeline()
    {
        if (LevelManager.Instance == null)
        {
            Debug.LogWarning("No LevelManager in the scene to swap timelines.");
            return;
        }

        if (LevelManager.Instance.CurrentTimeline == Timeline.Future)
        {
            if (CurrentWarpCharges <= 0)
            {
                return;
            }

            CurrentWarpCharges--;
            OnWarpChargesChanged?.Invoke(CurrentWarpCharges);

            int previousFuel = CurrentFuel;
            CurrentFuel = maxFuel;
            LastFuelDelta = CurrentFuel - previousFuel;
            OnFuelChanged?.Invoke(CurrentFuel, maxFuel);

            pastFuelDrainTimer = 0f;
            LevelManager.Instance.SwapTimeline();
        }
        else
        {
            pastFuelDrainTimer = 0f;
            LevelManager.Instance.SwapTimeline();
        }
    }

    /// <summary>Counts down temporary Wide (10s) or Lazer (6s) overrides and reverts to permanent GunLevel.</summary>
    private void UpdateTemporaryGunTimer()
    {
        if (tempGunTimer <= 0f)
        {
            return;
        }

        tempGunTimer -= Time.deltaTime;
        if (tempGunTimer <= 0f)
        {
            tempGunTimer = 0f;
            shootingMode = (ShootingMode)GunLevel;
            SetLazerBeamVisible(false);
            OnGearChanged?.Invoke();
        }
    }

    /// <summary>Fires an animated Nairan Ray laser beam with white glow and waterfall-style sparks at both ends.</summary>
    private void UpdateLazerBeam(bool firing)
    {
        if (!firing)
        {
            SetLazerBeamVisible(false);
            return;
        }

        EnsureLazerVisuals();

        Rect area = GetPlayArea();
        Vector3 start = transform.position + new Vector3(0f, muzzleOffsetY, 0f);
        float topY = area.height > 0f ? area.yMax : start.y + 10f;
        float length = Mathf.Max(0.4f, topY - start.y);
        Vector3 end = new Vector3(start.x, topY, 0f);

        lazerRoot.SetActive(true);
        lazerBeamRenderer.transform.position = new Vector3(start.x, start.y + length * 0.5f, 0f);
        lazerBeamRenderer.size = new Vector2(lazerBeamWidth, length);

        // Animate Nairan Ray frames
        if (lazerBeamFrames != null && lazerBeamFrames.Length > 0)
        {
            if (lazerBeamFrames.Length > 1 && lazerAnimFps > 0f)
            {
                lazerAnimTimer += Time.deltaTime;
                float frameDur = 1f / lazerAnimFps;
                if (lazerAnimTimer >= frameDur)
                {
                    lazerAnimTimer -= frameDur;
                    lazerAnimFrame = (lazerAnimFrame + 1) % lazerBeamFrames.Length;
                }
            }
            lazerBeamRenderer.sprite = lazerBeamFrames[lazerAnimFrame];
        }

        // Position bottom & top white glows and waterfall-style spark splashes
        if (lazerBottomGlow != null)
        {
            lazerBottomGlow.transform.position = start;
            float pulse = 0.85f + Mathf.PingPong(Time.time * 6f, 0.3f);
            lazerBottomGlow.transform.localScale = new Vector3(0.65f * pulse, 0.45f * pulse, 1f);
        }
        if (lazerTopGlow != null)
        {
            lazerTopGlow.transform.position = end;
            float pulse = 0.90f + Mathf.PingPong(Time.time * 7f, 0.35f);
            lazerTopGlow.transform.localScale = new Vector3(0.85f * pulse, 0.55f * pulse, 1f);
        }
        if (lazerBottomSparks != null)
        {
            lazerBottomSparks.transform.position = start;
            if (!lazerBottomSparks.isPlaying)
            {
                lazerBottomSparks.Play();
            }
        }
        if (lazerTopSparks != null)
        {
            lazerTopSparks.transform.position = end;
            if (!lazerTopSparks.isPlaying)
            {
                lazerTopSparks.Play();
            }
        }

        // Piercing damage ticks along the beam
        lazerTickTimer -= Time.deltaTime;
        if (lazerTickTimer <= 0f)
        {
            lazerTickTimer = 1f / Mathf.Max(1f, lazerTickRate);
            RaycastHit2D[] hits = Physics2D.BoxCastAll(start, new Vector2(lazerBeamWidth, 0.2f), 0f, Vector2.up, length);
            var damaged = new System.Collections.Generic.HashSet<EnemyScript>();
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyScript enemy = hits[i].collider.GetComponentInParent<EnemyScript>();
                if (enemy != null && !enemy.IsDead && !enemy.IsInAlternateForm && damaged.Add(enemy))
                {
                    enemy.TakeDamage(lazerDamagePerTick);
                }
            }
        }
    }

    /// <summary>Lazily builds the tiled Nairan Ray SpriteRenderer, white end glows, and waterfall spark ParticleSystems.</summary>
    private void EnsureLazerVisuals()
    {
        if (lazerRoot != null)
        {
            return;
        }

        lazerRoot = new GameObject("LazerBeamVisuals");
        int order = playerRenderer != null ? playerRenderer.sortingOrder + 3 : 8;
        int layerId = playerRenderer != null ? playerRenderer.sortingLayerID : 0;

        GameObject beamObj = new GameObject("Beam");
        beamObj.transform.SetParent(lazerRoot.transform, false);
        lazerBeamRenderer = beamObj.AddComponent<SpriteRenderer>();
        lazerBeamRenderer.drawMode = SpriteDrawMode.Tiled;
        lazerBeamRenderer.tileMode = SpriteTileMode.Continuous;
        lazerBeamRenderer.sortingLayerID = layerId;
        lazerBeamRenderer.sortingOrder = order;
        if (lazerBeamFrames != null && lazerBeamFrames.Length > 0)
        {
            lazerBeamRenderer.sprite = lazerBeamFrames[0];
        }

        lazerBottomGlow = CreateLazerGlow("BottomGlow", lazerRoot.transform, layerId, order + 1);
        lazerTopGlow = CreateLazerGlow("TopGlow", lazerRoot.transform, layerId, order + 1);
        lazerBottomSparks = CreateLazerSparks("BottomSparks", lazerRoot.transform, layerId, order + 2, sprayDownward: false);
        lazerTopSparks = CreateLazerSparks("TopSparks", lazerRoot.transform, layerId, order + 2, sprayDownward: true);
    }

    /// <summary>Creates a soft white end-cap glow SpriteRenderer for the laser beam ends.</summary>
    private SpriteRenderer CreateLazerGlow(string name, Transform parent, int sortingLayerId, int sortingOrder)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = lazerEndGlowSprite;
        sr.color = new Color(0.92f, 0.98f, 1f, 0.92f);
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    /// <summary>Creates a waterfall-style white spark splash ParticleSystem for the top or bottom of the laser.</summary>
    private static ParticleSystem CreateLazerSparks(string name, Transform parent, int sortingLayerId, int sortingOrder, bool sprayDownward)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localRotation = Quaternion.Euler(0f, 0f, sprayDownward ? 180f : 0f);

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.75f, 0.95f, 1f, 0.95f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        var emission = ps.emission;
        emission.rateOverTime = 55f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 55f;
        shape.radius = 0.14f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colLifetime = ps.colorOverLifetime;
        colLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.92f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colLifetime.color = grad;

        ParticleSystemRenderer psr = obj.GetComponent<ParticleSystemRenderer>();
        psr.material = new Material(Shader.Find("Sprites/Default"));
        psr.sortingLayerID = sortingLayerId;
        psr.sortingOrder = sortingOrder;
        return ps;
    }

    /// <summary>Hides the animated laser beam, end glows, and stops spark emission.</summary>
    private void SetLazerBeamVisible(bool visible)
    {
        if (lazerRoot != null)
        {
            lazerRoot.SetActive(visible);
        }
    }

    /// <summary>Drops a bomb at the player's position if the player has at least one bomb in stock.</summary>
    private void DropBomb()
    {
        if (CurrentBombs <= 0)
        {
            return;
        }

        CurrentBombs--;
        OnBombsChanged?.Invoke(CurrentBombs);

        GameObject bombObj = bombPrefab != null
            ? Instantiate(bombPrefab, transform.position, Quaternion.identity)
            : new GameObject("PlayerBomb");

        if (bombPrefab == null)
        {
            bombObj.transform.position = transform.position;
        }

        PlayerBomb bomb = bombObj.GetComponent<PlayerBomb>();
        if (bomb == null)
        {
            bomb = bombObj.AddComponent<PlayerBomb>();
        }

        Sprite bombSprite = (bombLevelSprites != null && BombLevel >= 0 && BombLevel < bombLevelSprites.Length)
            ? bombLevelSprites[BombLevel]
            : null;
        bomb.Configure(BombLevel, bombSprite, bombExplosionPrefab);
    }

    /// <summary>Spawns bullets according to the active shooting mode.</summary>
    private void Fire()
    {
        GameObject activeBullet = GetActiveBulletPrefab();
        if (activeBullet == null)
        {
            return;
        }

        switch (shootingMode)
        {
            case ShootingMode.Single:
                SpawnBullet(activeBullet, new Vector2(0f, muzzleOffsetY), 0f);
                break;

            case ShootingMode.Double:
                SpawnBullet(activeBullet, new Vector2(-wingOffsetX, wingOffsetY), 0f);
                SpawnBullet(activeBullet, new Vector2(wingOffsetX, wingOffsetY), 0f);
                break;

            case ShootingMode.Triple:
                SpawnBullet(activeBullet, new Vector2(0f, muzzleOffsetY), 0f);
                SpawnBullet(activeBullet, new Vector2(-wingOffsetX, wingOffsetY), 0f);
                SpawnBullet(activeBullet, new Vector2(wingOffsetX, wingOffsetY), 0f);
                break;

            case ShootingMode.Wide:
                SpawnBullet(activeBullet, new Vector2(0f, muzzleOffsetY), 0f);
                SpawnBullet(activeBullet, new Vector2(-wingOffsetX, wingOffsetY), wideAngleDegrees);
                SpawnBullet(activeBullet, new Vector2(wingOffsetX, wingOffsetY), -wideAngleDegrees);
                break;
        }
    }

    /// <summary>Returns the bullet prefab for the player's current GunLevel (also used by Wide).</summary>
    private GameObject GetActiveBulletPrefab()
    {
        if (GunLevel >= 2 && tripleBulletPrefab != null)
        {
            return tripleBulletPrefab;
        }
        if (GunLevel == 1 && doubleBulletPrefab != null)
        {
            return doubleBulletPrefab;
        }
        return bulletPrefab;
    }

    /// <summary>Instantiates a bullet and optional muzzle flash at the given offset and angle.</summary>
    private void SpawnBullet(GameObject prefab, Vector2 localOffset, float angleDegrees)
    {
        Vector3 spawnPos = transform.position + (Vector3)localOffset;
        Quaternion bulletRot = prefab.transform.rotation * Quaternion.Euler(0f, 0f, angleDegrees);
        GameObject go = Instantiate(prefab, spawnPos, bulletRot);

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
    /// <summary>Applies damage (shield absorbs first and flashes white; remainder hits HP and flashes player white, or triggers life loss at 0 HP).</summary>
    public void TakeDamage(int damage)
    {
        if (IsGhostMode || isLevelCompleteFlyout || damage <= 0 || CurrentHP <= 0)
        {
            return;
        }

        int remaining = damage;
        if (CurrentShield > 0)
        {
            int absorbed = Mathf.Min(CurrentShield, remaining);
            CurrentShield -= absorbed;
            remaining -= absorbed;
            SyncShieldLevelDown();
            OnShieldChanged?.Invoke(CurrentShield, MaxShield);
            OnShieldDamaged?.Invoke();
        }

        if (remaining > 0)
        {
            CurrentHP = Mathf.Max(0, CurrentHP - remaining);
            OnHealthChanged?.Invoke(CurrentHP, maxHP);
            OnPlayerDamaged?.Invoke();
        }

        Debug.Log($"Player took {damage} damage. SHLD: {CurrentShield}/{MaxShield}, HP: {CurrentHP}/{maxHP}");

        if (CurrentHP <= 0)
        {
            Die();
        }
    }

    /// <summary>Applies incoming bullet damage directly to the active shield, flashing it white (and dropping ShieldLevel if a tier breaks).</summary>
    public void TakeShieldDamage(int damage)
    {
        if (damage <= 0 || CurrentShield <= 0)
        {
            return;
        }

        CurrentShield = Mathf.Max(0, CurrentShield - damage);
        SyncShieldLevelDown();
        OnShieldChanged?.Invoke(CurrentShield, MaxShield);
        OnShieldDamaged?.Invoke();
    }

    /// <summary>Restores player HP by any integer amount (clamped to maxHP; triggers death if reduced to 0).</summary>
    public void Heal(int amount)
    {
        if (amount == 0)
        {
            return;
        }
        CurrentHP = Mathf.Clamp(CurrentHP + amount, 0, maxHP);
        OnHealthChanged?.Invoke(CurrentHP, maxHP);

        if (amount < 0 && CurrentHP <= 0)
        {
            Die();
        }
    }

    /// <summary>Adjusts player Shield by any integer amount (clamped to 0..MaxShield; drops ShieldLevel if losing a 25-pt tier).</summary>
    public void AddShield(int amount)
    {
        if (amount == 0 || MaxShield <= 0)
        {
            return;
        }
        CurrentShield = Mathf.Clamp(CurrentShield + amount, 0, MaxShield);
        if (amount < 0)
        {
            SyncShieldLevelDown();
        }
        OnShieldChanged?.Invoke(CurrentShield, MaxShield);
    }

    /// <summary>Drops ShieldLevel whenever CurrentShield falls into a lower 25-point tier (e.g. 76 -> 75 drops Lv4 to Lv3).</summary>
    private void SyncShieldLevelDown()
    {
        int tierLevel = CurrentShield <= 0 ? 0 : Mathf.CeilToInt(CurrentShield / 25f);
        if (tierLevel < ShieldLevel)
        {
            ShieldLevel = tierLevel;
            OnGearChanged?.Invoke();
        }
    }

    /// <summary>Drains fuel by 1 at pastFuelDrainPerSecond (5/sec) while the Past timeline is active, swapping back to Future if fuel hits 0.</summary>
    private void UpdatePastFuelDrain()
    {
        bool inPast = LevelManager.Instance != null && LevelManager.Instance.CurrentTimeline == Timeline.Past;
        if (!inPast || CurrentHP <= 0 || pastFuelDrainPerSecond <= 0f)
        {
            pastFuelDrainTimer = 0f;
            return;
        }

        if (CurrentFuel <= 0)
        {
            pastFuelDrainTimer = 0f;
            LevelManager.Instance.SwapTimeline();
            return;
        }

        pastFuelDrainTimer += Time.deltaTime;
        float tickInterval = 1f / pastFuelDrainPerSecond;
        while (pastFuelDrainTimer >= tickInterval && CurrentFuel > 0)
        {
            pastFuelDrainTimer -= tickInterval;
            AddFuel(-1);
        }

        if (CurrentFuel <= 0)
        {
            pastFuelDrainTimer = 0f;
            LevelManager.Instance.SwapTimeline();
        }
    }

    /// <summary>Adjusts player Fuel; in Future, reaching maxFuel (100) grants +1 Warp/Fuel charge and carries over the remainder; in Past, clamps to 0..maxFuel.</summary>
    public void AddFuel(int amount)
    {
        if (amount == 0)
        {
            return;
        }

        if (amount < 0 && CurrentFuel <= 0)
        {
            return;
        }

        bool inPast = LevelManager.Instance != null && LevelManager.Instance.CurrentTimeline == Timeline.Past;
        if (inPast && amount > 0 && CurrentFuel >= maxFuel)
        {
            return;
        }

        if (amount > 0 && maxFuel > 0 && !inPast)
        {
            int total = CurrentFuel + amount;
            int gainedCharges = 0;
            while (total >= maxFuel)
            {
                total -= maxFuel;
                gainedCharges++;
            }

            CurrentFuel = total;
            if (gainedCharges > 0)
            {
                CurrentWarpCharges += gainedCharges;
                OnWarpChargesChanged?.Invoke(CurrentWarpCharges);
            }
        }
        else
        {
            CurrentFuel = Mathf.Clamp(CurrentFuel + amount, 0, maxFuel);
        }

        LastFuelDelta = amount;
        OnFuelChanged?.Invoke(CurrentFuel, maxFuel);
    }

    /// <summary>Consumes fuel by the given amount if available, returning true on success.</summary>
    public bool ConsumeFuel(int amount)
    {
        if (amount <= 0 || CurrentFuel < amount)
        {
            return false;
        }
        CurrentFuel -= amount;
        LastFuelDelta = -amount;
        OnFuelChanged?.Invoke(CurrentFuel, maxFuel);
        return true;
    }

    /// <summary>Adds bombs to the player's bomb inventory.</summary>
    public void AddBombs(int amount)
    {
        if (amount == 0)
        {
            return;
        }
        CurrentBombs = Mathf.Max(0, CurrentBombs + amount);
        OnBombsChanged?.Invoke(CurrentBombs);
    }

    /// <summary>Upgrades permanent Gun level (Lv0 Single -> Lv1 Double -> Lv2 Triple, capped at Lv2).</summary>
    public void UpgradeGun()
    {
        GunLevel = Mathf.Min(2, GunLevel + 1);
        if (tempGunTimer <= 0f)
        {
            shootingMode = (ShootingMode)GunLevel;
        }
        OnGearChanged?.Invoke();
    }

    /// <summary>Activates temporary LvW (Wide) shooting mode for the given duration (default 10s).</summary>
    public void ActivateWideGun(float duration = 10f)
    {
        shootingMode = ShootingMode.Wide;
        tempGunTimer = duration;
        SetLazerBeamVisible(false);
        OnGearChanged?.Invoke();
    }

    /// <summary>Activates temporary LvZ (Lazer beam) shooting mode for the given duration (default 6s).</summary>
    public void ActivateLazerGun(float duration = 6f)
    {
        shootingMode = ShootingMode.Lazer;
        tempGunTimer = duration;
        OnGearChanged?.Invoke();
    }

    /// <summary>Upgrades Shield level (Lv0..Lv4 -> 0/25/50/75/100 max shield) and fills the new 25-shield section.</summary>
    public void UpgradeShield()
    {
        if (ShieldLevel >= 4)
        {
            AddShield(25);
            return;
        }
        ShieldLevel++;
        CurrentShield = Mathf.Clamp(CurrentShield + 25, 0, MaxShield);
        OnShieldChanged?.Invoke(CurrentShield, MaxShield);
        OnGearChanged?.Invoke();
    }

    /// <summary>Upgrades Jets level (Lv0 -> Lv1 blue flames -> Lv2 green flames, capped at Lv2).</summary>
    public void UpgradeJets()
    {
        JetsLevel = Mathf.Min(2, JetsLevel + 1);
        OnJetsLevelChanged?.Invoke(JetsLevel);
        OnGearChanged?.Invoke();
    }

    /// <summary>Upgrades Bomb level (Lv0 -> Lv1 -> Lv2 -> Lv3, capped at Lv3).</summary>
    public void UpgradeBomb()
    {
        BombLevel = Mathf.Min(3, BombLevel + 1);
        OnGearChanged?.Invoke();
    }

    /// <summary>Debug helper: cycles Gun mode through Lv0, Lv1, Lv2, LvW (10s), and LvZ (6s).</summary>
    public void DebugCycleGun(int delta)
    {
        int current = ActiveShootingMode switch
        {
            ShootingMode.Wide => 3,
            ShootingMode.Lazer => 4,
            _ => GunLevel
        };
        int next = (current + delta + 5) % 5;

        if (next == 3)
        {
            ActivateWideGun(10f);
        }
        else if (next == 4)
        {
            ActivateLazerGun(6f);
        }
        else
        {
            tempGunTimer = 0f;
            GunLevel = next;
            shootingMode = (ShootingMode)GunLevel;
            SetLazerBeamVisible(false);
            OnGearChanged?.Invoke();
        }
    }

    /// <summary>Debug helper: cycles Shield level through Lv0..Lv4 and updates max/current shield.</summary>
    public void DebugCycleShield(int delta)
    {
        ShieldLevel = (ShieldLevel + delta + 5) % 5;
        CurrentShield = ShieldLevel == 0 ? 0 : Mathf.Clamp(CurrentShield + (delta > 0 ? 25 : 0), 0, MaxShield);
        OnShieldChanged?.Invoke(CurrentShield, MaxShield);
        OnGearChanged?.Invoke();
    }

    /// <summary>Debug helper: cycles Jets level through Lv0..Lv2 and updates engine flame tint.</summary>
    public void DebugCycleJets(int delta)
    {
        JetsLevel = (JetsLevel + delta + 3) % 3;
        OnJetsLevelChanged?.Invoke(JetsLevel);
        OnGearChanged?.Invoke();
    }

    /// <summary>Debug helper: cycles Bomb level through Lv0..Lv3 (also ensures at least 1 bomb when > 0).</summary>
    public void DebugCycleBomb(int delta)
    {
        BombLevel = (BombLevel + delta + 4) % 4;
        if (BombLevel > 0 && CurrentBombs == 0)
        {
            AddBombs(1);
        }
        OnGearChanged?.Invoke();
    }

    /// <summary>Starts the 5-second life-loss Ghost Mode invulnerability timer and sprite flicker.</summary>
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

    /// <summary>Sets the alpha transparency of all player ship sprite layers (ignoring transient white FlashOverlay renderers).</summary>
    private void SetSpriteAlpha(float alpha)
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].gameObject.name.EndsWith("FlashOverlay"))
            {
                continue;
            }

            Color c = renderers[i].color;
            c.a = alpha;
            renderers[i].color = c;
        }
    }

    /// <summary>Handles 0 HP: loses a life and enters 5s Ghost Mode with refilled HP if lives remain, or opens Game Over on the final life.</summary>
    private void Die()
    {
        CurrentLives = Mathf.Max(0, CurrentLives - 1);
        OnLivesChanged?.Invoke(CurrentLives);
        LevelProgressManager.RecordDeath();
        Debug.Log($"Player lost a life. Remaining lives: {CurrentLives}");

        if (CurrentLives > 0)
        {
            CurrentHP = maxHP;
            OnHealthChanged?.Invoke(CurrentHP, maxHP);
            EnterGhostMode();
            return;
        }

        ghostTimer = 0f;
        SetSpriteAlpha(1f);
        SetLazerBeamVisible(false);

        PauseManager pause = FindFirstObjectByType<PauseManager>();
        if (pause != null)
        {
            pause.ShowGameOver();
        }
    }

    /// <summary>Returns the damage dealt by a regular single-shot player bullet (fallback 1).</summary>
    private int GetSingleShotDamage()
    {
        if (bulletPrefab != null && bulletPrefab.TryGetComponent(out Projectile proj))
        {
            return Mathf.Max(1, proj.Damage);
        }
        return 1;
    }

    /// <summary>Handles initial contact with enemies or legacy projectiles.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        ProcessHazardContact(other);
    }

    /// <summary>Applies continuous 0.5s-cooldown collision ticks while overlapping an enemy.</summary>
    private void OnTriggerStay2D(Collider2D other)
    {
        ProcessHazardContact(other);
    }

    /// <summary>Deals 15 HP per 0.5s tick to the player and single-shot damage to collided enemies, or destroys legacy projectiles on hit.</summary>
    private void ProcessHazardContact(Collider2D other)
    {
        if (other.GetComponentInParent<FuelPickup>() != null ||
            other.GetComponentInParent<PickupItem>() != null ||
            other.GetComponentInParent<Projectile>() != null ||
            other.GetComponentInParent<EnemyProjectile>() != null)
        {
            return;
        }

        if (IsGhostMode || isLevelCompleteFlyout)
        {
            return;
        }

        EnemyScript enemy = other.GetComponentInParent<EnemyScript>();
        if (enemy != null)
        {
            if (collisionCooldownTimer > 0f)
            {
                return;
            }

            collisionCooldownTimer = Mathf.Max(0.05f, collisionTickCooldown);
            TakeDamage(collisionDamage);
            if (!enemy.IsInAlternateForm)
            {
                enemy.TakeDamage(GetSingleShotDamage());
            }
            return;
        }

        TimelineAnimatedSprite legacyProj = other.GetComponentInParent<TimelineAnimatedSprite>();
        if (legacyProj != null)
        {
            TakeDamage(collisionDamage);
            Destroy(legacyProj.gameObject);
        }
    }
    #endregion
}
