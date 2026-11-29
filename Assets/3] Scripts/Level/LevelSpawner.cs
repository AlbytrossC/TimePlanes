using System.Collections.Generic;
using UnityEngine;

// Spawns enemy waves and formations once the level reaches each entry's scroll distance
public class LevelSpawner : MonoBehaviour
{
    /// <summary>Defines an enemy or formation prefab and the scroll distance and world position at which it spawns.</summary>
    [System.Serializable]
    public class SpawnEntry
    {
        public float distance;
        public GameObject prefab;
        public Vector2 position;
    }

    [SerializeField] private SpawnEntry[] spawns = new SpawnEntry[0];

    private int nextIndex;

    /// <summary>Adds every unique EnemyDefinition referenced by this spawner's prefabs into results.</summary>
    public void CollectEnemyDefinitions(HashSet<EnemyDefinition> results)
    {
        if (results == null || spawns == null)
        {
            return;
        }

        for (int i = 0; i < spawns.Length; i++)
        {
            if (spawns[i] == null || spawns[i].prefab == null)
            {
                continue;
            }

            EnemyScript[] enemies = spawns[i].prefab.GetComponentsInChildren<EnemyScript>(true);
            for (int j = 0; j < enemies.Length; j++)
            {
                if (enemies[j] != null && enemies[j].Definition != null)
                {
                    results.Add(enemies[j].Definition);
                }
            }
        }
    }

    /// <summary>Checks scroll distance each frame and spawns any due encounters.</summary>
    private void Update()
    {
        if (LevelScroller.Instance == null)
        {
            return;
        }

        float scrolled = LevelScroller.Instance.ScrolledDistance;

        while (nextIndex < spawns.Length && spawns[nextIndex] != null && scrolled >= spawns[nextIndex].distance)
        {
            SpawnEntry entry = spawns[nextIndex];
            nextIndex++;

            if (entry.prefab == null)
            {
                Debug.LogWarning("LevelSpawner: Entry at distance " + entry.distance + " has no prefab.");
                continue;
            }

            Instantiate(entry.prefab, new Vector3(entry.position.x, entry.position.y, 0f), entry.prefab.transform.rotation);
        }
    }
}
