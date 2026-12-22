using UnityEngine;

/// <summary>
/// Glowing ember fireball spawned by EmberSpitter. Deals 1 heart damage to the Player
/// on trigger contact and destroys itself on hitting the Player, ground/walls, or expiring.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class EmberProjectile : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private LayerMask groundLayer;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;

        if (groundLayer.value == 0)
        {
            groundLayer = LayerMask.GetMask("ground", "Ground");
        }
    }

    public void Launch(Vector2 velocity)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = velocity;
        }

        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (other.TryGetComponent<PlayerHealth>(out var playerHealth) && !playerHealth.IsDead)
            {
                playerHealth.TakeDamage(damage);
            }
            Destroy(gameObject);
            return;
        }

        if (((1 << other.gameObject.layer) & groundLayer.value) != 0)
        {
            Destroy(gameObject);
        }
    }
}
