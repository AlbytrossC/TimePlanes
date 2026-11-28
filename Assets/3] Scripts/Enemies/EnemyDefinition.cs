using UnityEngine;

// ScriptableObject storing shared stats and timeline sprites for an enemy type
[CreateAssetMenu(fileName = "EnemyDefinition", menuName = "TimePlanes/Enemy Definition")]
public class EnemyDefinition : ScriptableObject
{
    [Header("Stats")]
    public int maxHP = 1;
    public float moveSpeed = 2f;
    public int scoreValue = 100;

    [Header("Timeline Sprites")]
    public Sprite pastSprite;
    public Sprite futureSprite;

    [Header("Leader Sprites")]
    public Sprite leaderPastSprite;
    public Sprite leaderFutureSprite;

    [Header("Timeline Availability")]
    public bool existsInPast = true;
    public bool existsInFuture = true;
}
