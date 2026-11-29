using UnityEngine;

// Moves an enemy bullet along a configured direction and deals damage to the player on hit
public class EnemyProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 4.5f;
    [SerializeField] private int damage = 10;
    [SerializeField] private Vector2 direction = Vector2.down;

    private bool hasHit;

    /// <summary>Configures direction, speed, and damage immediately after spawning.</summary>
    public void Configure(Vector2 moveDirection, float moveSpeed, int projectileDamage)
    {
        direction = moveDirection.sqrMagnitude > 0f ? moveDirection.normalized : Vector2.down;
        speed = Mathf.Max(0.1f, moveSpeed);
        damage = Mathf.Max(1, projectileDamage);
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

    /// <summary>Damages the player on trigger contact and destroys the bullet.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
        {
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
