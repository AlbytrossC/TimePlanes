using UnityEngine;

// Moves an enemy bullet along a configured direction and deals damage to the player on hit
public class EnemyProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 4.5f;
    [SerializeField] private int damage = 10;
    [SerializeField] private Vector2 direction = Vector2.down;

    private bool hasHit;

    /// <summary>Configures direction, speed, damage, and rotates the bullet to face its travel direction.</summary>
    public void Configure(Vector2 moveDirection, float moveSpeed, int projectileDamage)
    {
        direction = moveDirection.sqrMagnitude > 0f ? moveDirection.normalized : Vector2.down;
        speed = Mathf.Max(0.1f, moveSpeed);
        damage = Mathf.Max(1, projectileDamage);
        ApplyRotation();
    }

    /// <summary>Ensures standalone bullets face their configured direction on start.</summary>
    private void Start()
    {
        ApplyRotation();
    }

    /// <summary>Rotates the bullet so its top (+Y nose) points along the travel direction.</summary>
    private void ApplyRotation()
    {
        Vector2 dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.down;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    /// <summary>Moves the enemy bullet forward each frame while the game is active.</summary>
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.Paused)
        {
            return;
        }

        transform.position += (Vector3)(direction * speed * Time.deltaTime);
    }

    /// <summary>Hits the player's shield hitbox first (if active) or damages the player hull, then destroys the bullet.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
        {
            return;
        }

        PlayerShieldHitbox shield = other.GetComponent<PlayerShieldHitbox>();
        if (shield != null && shield.AbsorbBullet(damage))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        PlayerScript player = other.GetComponentInParent<PlayerScript>();
        if (player != null && !player.IsGhostMode)
        {
            hasHit = true;
            player.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
