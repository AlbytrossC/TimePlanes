using System.Collections;
using UnityEngine;

// Fires a single 1942-style shot (or burst) per enemy pass, randomly spaced across its formation at spawn
public class EnemyShooter : MonoBehaviour
{
    [Header("Single-Pass 1942 Pacing")]
    [SerializeField] private bool fireOnlyOnce = true;
    [SerializeField] private float minFireDelay = 0.25f;
    [SerializeField] private float safeFiringTravelDistance = 5.5f;
    [SerializeField] private float burstInterval = 0.14f;
    [SerializeField] private float spreadAngleDegrees = 16f;
    [SerializeField] private float playAreaInset = 0.35f;
    [SerializeField] private float bottomNoFireMargin = 1.4f;

    private EnemyScript enemyScript;
    private Transform playerTransform;
    private float fireCooldown;
    private bool hasFired;
    private bool isBursting;
    private bool delayAssigned;

    /// <summary>Caches EnemyScript on Awake.</summary>
    private void Awake()
    {
        enemyScript = GetComponent<EnemyScript>();
    }

    /// <summary>Assigns each enemy its own independent firing delay at spawn (randomly spaced across the formation).</summary>
    private void Start()
    {
        if (!delayAssigned)
        {
            AssignFormationFireDelays();
        }
    }

    /// <summary>Assigns a shuffled, evenly-spaced random fire delay to every enemy in this formation (or standalone).</summary>
    private void AssignFormationFireDelays()
    {
        float speed = enemyScript != null ? enemyScript.GetCurrentMoveSpeed() : 2.4f;
        float maxWindow = Mathf.Clamp(safeFiringTravelDistance / Mathf.Max(0.5f, speed), minFireDelay + 0.35f, 3.2f);

        // If part of a formation, assign shuffled stratified slots to all siblings at spawn so none bunch up
        // and killing any enemy never affects the remaining enemies' timings
        Transform parent = transform.parent;
        if (parent != null && parent.GetComponent<DestroyWhenChildrenGone>() != null)
        {
            EnemyShooter[] siblings = parent.GetComponentsInChildren<EnemyShooter>(true);
            int count = siblings.Length;
            if (count > 1)
            {
                int[] slots = new int[count];
                for (int i = 0; i < count; i++) slots[i] = i;

                // Fisher-Yates shuffle so firing order is random
                for (int i = count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (slots[i], slots[j]) = (slots[j], slots[i]);
                }

                float sliceWidth = (maxWindow - minFireDelay) / count;
                for (int i = 0; i < count; i++)
                {
                    float slotStart = minFireDelay + slots[i] * sliceWidth;
                    float jitter = Random.Range(0.15f, 0.85f) * sliceWidth;
                    siblings[i].SetAssignedDelay(slotStart + jitter);
                }
                return;
            }
        }

        SetAssignedDelay(Random.Range(minFireDelay, maxWindow));
    }

    /// <summary>Stores this enemy's pre-computed fire delay so it runs completely independently after spawn.</summary>
    private void SetAssignedDelay(float delay)
    {
        fireCooldown = delay;
        delayAssigned = true;
    }

    /// <summary>Counts down this enemy's independent timer while inside the firing zone and fires once.</summary>
    private void Update()
    {
        if (fireOnlyOnce && hasFired)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        if (enemyScript == null || enemyScript.IsDead || enemyScript.IsInAlternateForm || enemyScript.Definition == null)
        {
            return;
        }

        Timeline timeline = LevelManager.Instance != null ? LevelManager.Instance.CurrentTimeline : Timeline.Future;
        bool exists = timeline == Timeline.Past ? enemyScript.Definition.existsInPast : enemyScript.Definition.existsInFuture;
        if (!exists)
        {
            return;
        }

        EnemyTimelineStats stats = enemyScript.Definition.GetStats(timeline);
        if (stats.fireRate <= 0f || stats.bulletPrefab == null)
        {
            return;
        }

        if (!IsInsideFiringZone() || isBursting)
        {
            return;
        }

        fireCooldown -= Time.deltaTime;
        if (fireCooldown <= 0f)
        {
            hasFired = true;

            int burst = Mathf.Max(1, stats.burstCount);
            if (burst > 1)
            {
                StartCoroutine(FireBurstRoutine(stats, burst));
            }
            else
            {
                FireVolley(stats);
            }

            if (!fireOnlyOnce)
            {
                float baseInterval = 1f / stats.fireRate;
                fireCooldown = baseInterval * Random.Range(0.85f, 1.15f);
            }
        }
    }

    /// <summary>Fires multiple shots in quick succession for burst-capable enemies.</summary>
    private IEnumerator FireBurstRoutine(EnemyTimelineStats stats, int count)
    {
        isBursting = true;
        for (int i = 0; i < count; i++)
        {
            if (enemyScript == null || enemyScript.IsDead || enemyScript.IsInAlternateForm)
            {
                break;
            }
            FireVolley(stats);
            if (i < count - 1)
            {
                yield return new WaitForSeconds(burstInterval);
            }
        }
        isBursting = false;
    }

    /// <summary>Spawns one volley according to the configured fire pattern (Aimed, StraightDown, or Spread3).</summary>
    private void FireVolley(EnemyTimelineStats stats)
    {
        Vector2 baseDir = stats.firePattern == EnemyFirePattern.StraightDown
            ? Vector2.down
            : GetDirectionToPlayer();

        if (stats.firePattern == EnemyFirePattern.Spread3)
        {
            SpawnBullet(stats, RotateVector(baseDir, -spreadAngleDegrees));
            SpawnBullet(stats, baseDir);
            SpawnBullet(stats, RotateVector(baseDir, spreadAngleDegrees));
        }
        else
        {
            SpawnBullet(stats, baseDir);
        }
    }

    /// <summary>Instantiates a bullet prefab and configures its EnemyProjectile speed, direction, and damage.</summary>
    private void SpawnBullet(EnemyTimelineStats stats, Vector2 direction)
    {
        GameObject bulletObj = Instantiate(stats.bulletPrefab, transform.position, Quaternion.identity);
        EnemyProjectile proj = bulletObj.GetComponent<EnemyProjectile>();
        if (proj == null)
        {
            proj = bulletObj.AddComponent<EnemyProjectile>();
        }
        proj.Configure(direction, stats.bulletSpeed > 0f ? stats.bulletSpeed : 3.1f, stats.bulletDamage > 0 ? stats.bulletDamage : 10);
    }

    /// <summary>Returns a normalized vector aimed at the player, or straight down if the player isn't found.</summary>
    private Vector2 GetDirectionToPlayer()
    {
        if (playerTransform == null)
        {
            PlayerScript player = FindFirstObjectByType<PlayerScript>();
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }

        if (playerTransform == null)
        {
            return Vector2.down;
        }

        Vector2 toPlayer = (Vector2)(playerTransform.position - transform.position);
        return toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.down;
    }

    /// <summary>Checks whether this enemy is inside the visible play area and high enough to fire fairly.</summary>
    private bool IsInsideFiringZone()
    {
        if (LevelScroller.Instance == null)
        {
            return true;
        }

        Rect area = LevelScroller.Instance.GetPlayArea();
        Vector3 pos = transform.position;
        return pos.x >= area.xMin + playAreaInset &&
               pos.x <= area.xMax - playAreaInset &&
               pos.y <= area.yMax - playAreaInset &&
               pos.y >= area.yMin + bottomNoFireMargin;
    }

    /// <summary>Rotates a 2D direction vector by the given angle in degrees.</summary>
    private static Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }
}
