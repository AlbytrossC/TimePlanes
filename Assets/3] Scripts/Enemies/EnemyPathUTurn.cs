using UnityEngine;

// Flies an enemy down the screen, does a smooth 180-degree U-turn at a set height, then flies back up
public class EnemyPathUTurn : MonoBehaviour, ISpeedModifiable
{
    /// <summary>Turn direction taken when executing the 180-degree U-turn arc.</summary>
    public enum TurnDirection { AutoInward, Left, Right }
    /// <summary>Current flight phase of the U-turn path.</summary>
    private enum Phase { Descending, Turning, Ascending }

    [SerializeField] private float speed = 0f;
    [Range(0f, 1f)] [SerializeField] private float turnTriggerViewportY = 0.33f;
    [SerializeField] private float turnRadius = 0.9f;
    [SerializeField] private TurnDirection turnDirection = TurnDirection.AutoInward;
    [SerializeField] private bool faceTravelDirection = true;

    private Phase phase = Phase.Descending;
    private Vector2 heading = Vector2.down;
    private float turnedDegrees;
    private float turnSign = 1f;
    private float resolvedSpeed;
    private float speedMultiplier = 1f;
    private Camera mainCamera;

    public float CurrentSpeed => resolvedSpeed;

    /// <summary>Stores a speed multiplier from a parent formation before Start runs.</summary>
    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = multiplier;
    }

    /// <summary>Sets up camera reference, movement speed, and starting rotation.</summary>
    private void Start()
    {
        mainCamera = Camera.main;
        resolvedSpeed = speed;
        if (resolvedSpeed <= 0f)
        {
            EnemyScript enemy = GetComponent<EnemyScript>();
            resolvedSpeed = enemy != null ? enemy.GetCurrentMoveSpeed() : 3.2f;
        }
        resolvedSpeed *= speedMultiplier;
        ApplyRotation();
    }

    /// <summary>Updates the plane's flight phase, turning arc, and position each frame.</summary>
    private void Update()
    {
        float dt = Time.deltaTime;

        if (phase == Phase.Turning)
        {
            float step = Mathf.Min((resolvedSpeed / turnRadius) * Mathf.Rad2Deg * dt, 180f - turnedDegrees);
            heading = Quaternion.Euler(0f, 0f, turnSign * step) * heading;
            turnedDegrees += step;
            ApplyRotation();

            if (turnedDegrees >= 180f)
            {
                phase = Phase.Ascending;
                heading = Vector2.up;
                ApplyRotation();
            }
        }
        else if (phase == Phase.Descending && mainCamera != null &&
                 mainCamera.WorldToViewportPoint(transform.position).y <= turnTriggerViewportY)
        {
            if (turnDirection == TurnDirection.AutoInward)
            {
                turnSign = transform.position.x > 0f ? -1f : 1f;
            }
            else
            {
                turnSign = turnDirection == TurnDirection.Right ? 1f : -1f;
            }
            phase = Phase.Turning;
        }

        transform.position += (Vector3)(heading * resolvedSpeed * dt);
    }

    /// <summary>Rotates the plane to face the direction it is flying.</summary>
    private void ApplyRotation()
    {
        if (!faceTravelDirection)
        {
            return;
        }
        float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
