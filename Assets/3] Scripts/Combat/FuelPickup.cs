using UnityEngine;

// Collectible Fuel pickup (standalone or alternate-timeline enemy form) that adds fuel to the player on contact
public class FuelPickup : MonoBehaviour
{
    [SerializeField] private int fuelAmount = 20;

    private bool collected;

    /// <summary>Grants fuel to the player on trigger contact and removes the pickup cleanly.</summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
        {
            return;
        }

        PlayerScript player = other.GetComponentInParent<PlayerScript>();
        if (player == null)
        {
            return;
        }

        collected = true;
        player.AddFuel(fuelAmount);

        EnemyScript parentEnemy = GetComponentInParent<EnemyScript>();
        if (parentEnemy != null)
        {
            parentEnemy.CollectAsPickup();
        }
        else
        {
            Destroy(gameObject);
        }
    }
}
