using System.Collections.Generic;
using UnityEngine;

// Player-dropped bomb supporting Lv0 (3s idle, small), Lv1 (1.5s idle, large), Lv2 (homing, small), and Lv3 (homing, large)
public class PlayerBomb : MonoBehaviour
{
    #region Inspector Settings
    [Header("Tuning")]
    [SerializeField] private float smallRadius = 1.4f;
    [SerializeField] private float largeRadius = 2.8f;
    [SerializeField] private float homingSpeed = 6.5f;
    [SerializeField] private float homingMaxLifetime = 4.5f;
    [SerializeField] private int bombDamage = 10;

    [Header("Explosion VFX")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float smallExplosionScale = 1.4f;
    [SerializeField] private float largeExplosionScale = 2.5f;
    #endregion

    #region Runtime State
    private int bombLevel;
    private bool isHoming;
    private bool isLarge;
    private float explosionRadius;
    private float fuseTimer;
    private bool detonated;
    private EnemyScript targetEnemy;
    #endregion

    #region Lifecycle & Homing
    /// <summary>Configures bomb behaviour, level sprite, and explosion VFX prefab.</summary>
    public void Configure(int level, Sprite bombSprite = null, GameObject explosionVfx = null)
    {
        bombLevel = Mathf.Clamp(level, 0, 3);
        isHoming = bombLevel >= 2;
        isLarge = bombLevel == 1 || bombLevel == 3;
        explosionRadius = isLarge ? largeRadius : smallRadius;

        if (explosionVfx != null)
        {
            explosionPrefab = explosionVfx;
        }

        fuseTimer = bombLevel switch
        {
            0 => 3.0f,
            1 => 1.5f,
            _ => homingMaxLifetime
        };

        SetupVisualAndCollider(bombSprite);
    }

    /// <summary>Handles fuse countdown for idle bombs or homing flight for Lv2/Lv3 bombs.</summary>
    private void Update()
    {
        if (detonated)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        fuseTimer -= Time.deltaTime;
        if (fuseTimer <= 0f)
        {
            Detonate();
            return;
        }

        if (isHoming)
        {
            UpdateHoming();
        }
        else if (LevelScroller.Instance != null)
        {
            // Idle bombs drift downward with the scrolling ground
            transform.position += Vector3.down * (LevelScroller.Instance.ScrollSpeed * Time.deltaTime);
        }
    }

    /// <summary>Detonates homing bombs immediately on contact with a valid active enemy.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (detonated || !isHoming)
        {
            return;
        }

        EnemyScript enemy = other.GetComponentInParent<EnemyScript>();
        if (enemy != null && !enemy.IsDead && !enemy.IsInAlternateForm)
        {
            Detonate();
        }
    }

    /// <summary>Steers Lv2/Lv3 bombs toward the nearest active enemy and rotates the rocket sprite to face its flight direction.</summary>
    private void UpdateHoming()
    {
        if (targetEnemy == null || targetEnemy.IsDead || targetEnemy.IsInAlternateForm || !targetEnemy.gameObject.activeInHierarchy)
        {
            targetEnemy = FindNearestEnemy();
        }

        Vector3 dir = targetEnemy != null
            ? (targetEnemy.transform.position - transform.position).normalized
            : Vector3.up;

        transform.position += dir * homingSpeed * Time.deltaTime;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        if (targetEnemy != null && Vector2.Distance(transform.position, targetEnemy.transform.position) <= 0.35f)
        {
            Detonate();
        }
    }

    /// <summary>Finds the closest live, non-alternate enemy in the scene.</summary>
    private EnemyScript FindNearestEnemy()
    {
        EnemyScript[] enemies = FindObjectsByType<EnemyScript>(FindObjectsSortMode.None);
        EnemyScript best = null;
        float bestSqrDist = float.MaxValue;
        Vector3 pos = transform.position;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyScript e = enemies[i];
            if (e == null || e.IsDead || e.IsInAlternateForm)
            {
                continue;
            }

            float sqr = (e.transform.position - pos).sqrMagnitude;
            if (sqr < bestSqrDist)
            {
                bestSqrDist = sqr;
                best = e;
            }
        }
        return best;
    }
    #endregion

    #region Detonation & Visuals
    /// <summary>Deals area damage to all valid enemies within explosionRadius and spawns the Explosion_VFX prefab.</summary>
    private void Detonate()
    {
        if (detonated)
        {
            return;
        }
        detonated = true;

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
        HashSet<EnemyScript> damaged = new HashSet<EnemyScript>();

        for (int i = 0; i < hits.Length; i++)
        {
            EnemyScript enemy = hits[i].GetComponentInParent<EnemyScript>();
            if (enemy != null && !enemy.IsDead && !enemy.IsInAlternateForm && damaged.Add(enemy))
            {
                enemy.TakeDamage(bombDamage);
            }
        }

        if (explosionPrefab != null)
        {
            GameObject fx = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            float scale = isLarge ? largeExplosionScale : smallExplosionScale;
            fx.transform.localScale = Vector3.one * scale;
        }

        Destroy(gameObject);
    }

    /// <summary>Applies the level-appropriate bomb sprite and ensures a trigger collider is attached.</summary>
    private void SetupVisualAndCollider(Sprite bombSprite)
    {
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
        }

        if (bombSprite != null)
        {
            sr.sprite = bombSprite;
        }
        sr.sortingOrder = 5;

        // Slightly larger world scale for Lv1 (large idle) and Lv3 (large homing)
        float visualScale = isLarge ? 1.35f : 1.0f;
        transform.localScale = Vector3.one * visualScale;

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        if (col == null)
        {
            col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.25f;
        }
    }
    #endregion
}
