using UnityEngine;

// Flies an enemy diagonally down the screen, smoothly banking off the left and right play area edges
public class EnemyPathDiagonalBounce : MonoBehaviour, ISpeedModifiable
{
    /// <summary>Initial horizontal travel direction before banking off the play-area edge.</summary>
    public enum HorizontalDirection { Right, Left }
    /// <summary>Current movement phase of the diagonal-bounce flight path.</summary>
    private enum Phase { Flying, Turning }

    [SerializeField] private HorizontalDirection horizontalDirection = HorizontalDirection.Right;
    [Range(10f, 80f)] [SerializeField] private float angleDegrees = 30f;
    [SerializeField] private float speed = 0f;
    [SerializeField] private float bounceInset = 0.4f;
    [SerializeField] private float bounceTurnRadius = 0.6f;
    [SerializeField] private bool faceTravelDirection = true;

    private Phase phase = Phase.Flying;
    private Vector2 heading;
    private float turnDegreesLeft;
    private float turnSign = 1f;
    private float edgeX;
    private float resolvedSpeed;
    private float speedMultiplier = 1f;
    private Camera mainCamera;

    public float CurrentSpeed => resolvedSpeed;

    /// <summary>Stores a speed multiplier from a parent formation before Start runs.</summary>
    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = multiplier;
    }

    /// <summary>Resolves speed and sets the starting diagonal heading.</summary>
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

        float rad = angleDegrees * Mathf.Deg2Rad;
        float sign = horizontalDirection == HorizontalDirection.Right ? 1f : -1f;
        heading = new Vector2(sign * Mathf.Cos(rad), -Mathf.Sin(rad));
        ApplyRotation();
    }

    /// <summary>Moves the plane diagonally and starts a banked turn when it hits either side edge.</summary>
    private void Update()
    {
        float dt = Time.deltaTime;

        if (phase == Phase.Turning)
        {
            float step = Mathf.Min((resolvedSpeed / bounceTurnRadius) * Mathf.Rad2Deg * dt, turnDegreesLeft);
            heading = Quaternion.Euler(0f, 0f, turnSign * step) * heading;
            turnDegreesLeft -= step;
            ApplyRotation();

            Vector3 turnPos = transform.position + (Vector3)(heading * resolvedSpeed * dt);
            turnPos.x = edgeX;
            transform.position = turnPos;

            if (turnDegreesLeft <= 0f)
            {
                heading.y = -Mathf.Abs(heading.y);
                phase = Phase.Flying;
            }
            return;
        }

        Vector3 pos = transform.position + (Vector3)(heading * resolvedSpeed * dt);

        float minX;
        float maxX;
        if (LevelScroller.Instance != null)
        {
            Rect area = LevelScroller.Instance.GetPlayArea();
            minX = area.xMin + bounceInset;
            maxX = area.xMax - bounceInset;
        }
        else if (mainCamera != null)
        {
            float halfW = mainCamera.orthographicSize * mainCamera.aspect;
            minX = mainCamera.transform.position.x - halfW + bounceInset;
            maxX = mainCamera.transform.position.x + halfW - bounceInset;
        }
        else
        {
            minX = float.MinValue;
            maxX = float.MaxValue;
        }

        if (heading.x > 0f && pos.x >= maxX)
        {
            pos.x = maxX;
            BeginTurn(maxX);
        }
        else if (heading.x < 0f && pos.x <= minX)
        {
            pos.x = minX;
            BeginTurn(minX);
        }

        transform.position = pos;
    }

    /// <summary>Starts the banked turn off the given side edge.</summary>
    private void BeginTurn(float wallX)
    {
        phase = Phase.Turning;
        edgeX = wallX;
        turnDegreesLeft = 180f - 2f * angleDegrees;
        turnSign = heading.x > 0f ? -1f : 1f;
    }

    /// <summary>Rotates the plane to face its current travel direction.</summary>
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
