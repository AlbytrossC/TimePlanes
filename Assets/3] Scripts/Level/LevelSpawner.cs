using UnityEngine;

// Spawns enemy waves and formations once the level reaches each entry's scroll distance
public class LevelSpawner : MonoBehaviour
{
    [System.Serializable]
    public class SpawnEntry
    {
        public float distance;
        public GameObject prefab;
        public Vector2 position;
    }

    [SerializeField] private SpawnEntry[] spawns = new SpawnEntry[0];

    private int nextIndex;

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
