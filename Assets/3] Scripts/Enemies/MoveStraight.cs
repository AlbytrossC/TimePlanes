using UnityEngine;

// Moves an enemy in a straight line at a set speed (or uses its EnemyDefinition speed)
public class MoveStraight : MonoBehaviour, ISpeedModifiable
{
    [SerializeField] private Vector2 direction = Vector2.down;
    [SerializeField] private float speed = 0f;

    private float resolvedSpeed;
    private float speedMultiplier = 1f;

    public float CurrentSpeed => resolvedSpeed;

    /// <summary>Stores a speed multiplier from a parent formation before Start runs.</summary>
    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = multiplier;
    }

    /// <summary>Resolves the final movement speed using the override or EnemyDefinition.</summary>
    private void Start()
    {
        resolvedSpeed = speed;
        if (resolvedSpeed <= 0f)
        {
            EnemyScript enemy = GetComponent<EnemyScript>();
            resolvedSpeed = (enemy != null && enemy.Definition != null) ? enemy.Definition.moveSpeed : 2f;
        }
        resolvedSpeed *= speedMultiplier;
    }

    /// <summary>Moves the object along its direction each frame.</summary>
    private void Update()
    {
        transform.position += (Vector3)(direction.normalized * resolvedSpeed * Time.deltaTime);
    }
}
