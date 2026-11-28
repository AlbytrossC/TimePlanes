using UnityEngine;

// Cleans up empty formation parent objects once all child enemies are gone
public class DestroyWhenChildrenGone : MonoBehaviour
{
    /// <summary>Destroys this object if it has no children remaining.</summary>
    private void LateUpdate()
    {
        if (transform.childCount == 0)
        {
            Destroy(gameObject);
        }
    }
}
