using UnityEngine;

// Destroys an object (or its target) once it leaves the camera view plus a small margin
public class DestroyWhenOffscreen : MonoBehaviour
{
    [SerializeField] private float margin = 2f;
    [SerializeField] private GameObject target;
    [SerializeField] private bool requireOnScreenFirst = true;

    private Camera mainCamera;
    private bool hasBeenOnScreen;
    private bool hasTriggered;

    /// <summary>Caches the main camera reference.</summary>
    private void Start()
    {
        mainCamera = Camera.main;
    }

    /// <summary>Checks if the object has left the camera bounds and destroys it.</summary>
    private void Update()
    {
        if (mainCamera == null)
        {
            return;
        }

        float halfH = mainCamera.orthographicSize;
        float halfW = halfH * mainCamera.aspect;
        Vector3 camPos = mainCamera.transform.position;
        Vector3 pos = transform.position;

        bool outsideX = pos.x < camPos.x - halfW - margin || pos.x > camPos.x + halfW + margin;
        bool outsideY = pos.y < camPos.y - halfH - margin || pos.y > camPos.y + halfH + margin;

        // Track when the object first enters the screen so off-screen spawns aren't killed immediately
        if (pos.x >= camPos.x - halfW && pos.x <= camPos.x + halfW &&
            pos.y >= camPos.y - halfH && pos.y <= camPos.y + halfH)
        {
            hasBeenOnScreen = true;
        }

        if (requireOnScreenFirst && !hasBeenOnScreen)
        {
            return;
        }

        if (!hasTriggered && (outsideX || outsideY))
        {
            hasTriggered = true;
            GameObject toDestroy = target != null ? target : gameObject;

            EnemyScript enemy = toDestroy.GetComponent<EnemyScript>();
            if (enemy != null && !enemy.IsDead && KillsPanelUI.Instance != null)
            {
                KillsPanelUI.Instance.RecordMiss(enemy.Definition);
            }

            Destroy(toDestroy);
        }
    }
}
