using UnityEngine;

/// <summary>
/// Trigger hitbox active during MothSilkOracle's crescent slash frames (2–3).
/// Deals 1 heart damage and horizontal knockback to the Player once per swing.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MothSilkOracleHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float knockbackX = 5.5f;
    [SerializeField] private float knockbackY = 4.0f;

    private bool hitThisSwing;

    private void OnEnable()
    {
        hitThisSwing = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hitThisSwing || !other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<PlayerHealth>(out var playerHealth) && !playerHealth.IsDead)
        {
            hitThisSwing = true;
            playerHealth.TakeDamage(damage);

            if (other.TryGetComponent<Rigidbody2D>(out var playerRb))
            {
                float dir = Mathf.Sign(other.transform.position.x - transform.position.x);
                if (Mathf.Approximately(dir, 0f)) dir = 1f;
                playerRb.linearVelocity = new Vector2(dir * knockbackX, knockbackY);
            }
        }
    }
}
