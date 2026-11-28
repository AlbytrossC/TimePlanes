using UnityEngine;

// Rolls a random speed multiplier once per formation so groups move at slightly different paces
public class FormationSpeedVariance : MonoBehaviour
{
    [SerializeField] private float minMultiplier = 0.85f;
    [SerializeField] private float maxMultiplier = 1.15f;

    /// <summary>Picks a random multiplier and applies it to all child movement scripts.</summary>
    private void Awake()
    {
        float multiplier = Random.Range(minMultiplier, maxMultiplier);
        foreach (ISpeedModifiable mover in GetComponentsInChildren<ISpeedModifiable>())
        {
            mover.SetSpeedMultiplier(multiplier);
        }
    }
}
