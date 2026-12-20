using UnityEngine;

/// <summary>
/// Deals melee slam damage to the Player while active during Guardian_Attack Frame 2.
/// </summary>
public class GuardianAttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    private bool hitThisSwing;

    private void OnEnable()
    {
        hitThisSwing = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hitThisSwing || !other.CompareTag("Player")) return;

        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            hitThisSwing = true;
            health.TakeDamage(damage);
        }
    }
}
