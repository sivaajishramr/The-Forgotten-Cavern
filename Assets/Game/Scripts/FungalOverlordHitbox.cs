using UnityEngine;

/// <summary>
/// Trigger hitbox parented to FungalOverlord's RootClub head or Arm_Claw hand.
/// Automatically tracks smooth skeletal swings and damages the Player once per swing.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FungalOverlordHitbox : MonoBehaviour
{
    public int damage = 1;
    [SerializeField] private float knockbackX = 7.0f;
    [SerializeField] private float knockbackY = 5.0f;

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
