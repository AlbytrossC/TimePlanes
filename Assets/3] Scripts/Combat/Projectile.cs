using UnityEngine;

// Moves a bullet in a straight line and deals damage to enemies on trigger hit
public class Projectile : MonoBehaviour
{
    [SerializeField] private float speed = 14f;
    [SerializeField] private int damage = 1;
    [SerializeField] private Vector2 direction = Vector2.up;

    public int Damage => damage;

    private bool hasHit;

    /// <summary>Sets the bullet's direction, speed, and damage at spawn.</summary>
    public void Configure(Vector2 moveDirection, float moveSpeed, int projectileDamage)
    {
        SetDirection(moveDirection);
        speed = moveSpeed;
        damage = Mathf.Max(1, projectileDamage);
    }

    /// <summary>Updates the movement direction of the bullet.</summary>
    public void SetDirection(Vector2 moveDirection)
    {
        if (moveDirection.sqrMagnitude > 0f)
        {
            direction = moveDirection.normalized;
        }
        else
        {
            direction = Vector2.up;
        }
    }

    /// <summary>Moves the bullet forward each frame.</summary>
    private void Update()
    {
        Vector2 dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.up;
        transform.position += (Vector3)(dir * speed * Time.deltaTime);
    }

    /// <summary>Deals damage to an enemy on collision and destroys the bullet.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
        {
            return;
        }

        EnemyScript enemy = other.GetComponentInParent<EnemyScript>();
        if (enemy != null && !enemy.IsInAlternateForm)
        {
            hasHit = true;
            enemy.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
