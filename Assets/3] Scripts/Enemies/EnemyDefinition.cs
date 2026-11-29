using UnityEngine;

// Firing pattern options for 1942-style enemy shooting
public enum EnemyFirePattern
{
    Aimed,
    StraightDown,
    Spread3
}

// Per-timeline combat and movement stats for an enemy type (populated from EnemyStats.csv)
[System.Serializable]
public struct EnemyTimelineStats
{
    public int maxHP;
    public int maxShield;
    public float moveSpeed;
    public GameObject bulletPrefab;
    public float fireRate;
    public float bulletSpeed;
    public int bulletDamage;
    public EnemyFirePattern firePattern;
    public int burstCount;
}

// ScriptableObject storing shared stats and timeline sprites for an enemy type
[CreateAssetMenu(fileName = "EnemyDefinition", menuName = "TimePlanes/Enemy Definition")]
public class EnemyDefinition : ScriptableObject
{
    [Header("Identity & Fallback Stats")]
    public string displayName;
    public int maxHP = 1;
    public float moveSpeed = 3.2f;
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
    public GameObject alternateTimelinePrefab;

    [Header("Past Stats (WWII)")]
    public EnemyTimelineStats pastStats;

    [Header("Future Stats (Sci-Fi)")]
    public EnemyTimelineStats futureStats;

    /// <summary>Returns the Past or Future stats block for the given timeline.</summary>
    public EnemyTimelineStats GetStats(Timeline timeline)
    {
        return timeline == Timeline.Past ? pastStats : futureStats;
    }
}
