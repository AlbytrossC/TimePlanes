using UnityEngine;

// Dedicated trigger hitbox on the player's in-world ShieldOverlay that intercepts incoming enemy bullets
public class PlayerShieldHitbox : MonoBehaviour
{
    private PlayerScript owner;

    /// <summary>Binds this shield hitbox to its owning PlayerScript.</summary>
    public void Bind(PlayerScript player)
    {
        owner = player;
    }

    /// <summary>Absorbs an incoming bullet's damage into the player's shield; returns true if the shield caught it.</summary>
    public bool AbsorbBullet(int damage)
    {
        if (owner == null || owner.ShieldLevel <= 0 || owner.CurrentShield <= 0)
        {
            return false;
        }

        owner.TakeShieldDamage(damage);
        return true;
    }
}
