using UnityEngine;

/// <summary>
/// Lightweight flying AI for SporeBat: sine-wave hover, horizontal patrol, optional swoop
/// toward the Player within detection radius, and trigger contact damage via PlayerHealth.
/// Uses EnemyHealth on the same GameObject for Player melee and Magic Bolt damage.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
public class SporeBatAI : MonoBehaviour
{
    [Header("Patrol & Hover")]
    [SerializeField] private float patrolSpeed = 2.0f;
    [SerializeField] private float patrolDistance = 3.5f;
    [SerializeField] private float hoverAmplitude = 0.35f;
    [SerializeField] private float hoverFrequency = 2.5f;

    [Header("Swoop Detection")]
    [SerializeField] private float detectionRadius = 6.0f;
    [SerializeField] private float swoopSpeed = 3.4f;

    [Header("Combat")]
    [SerializeField] private int contactDamage = 1;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Transform playerTransform;
    private PlayerHealth playerHealth;

    private Vector2 spawnPosition;
    private float patrolDir = 1f;
    private float hoverPhaseOffset;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        spawnPosition = transform.position;
        hoverPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }
    }

    private void FixedUpdate()
    {
        Vector2 velocity;

        if (playerTransform != null && (playerHealth == null || !playerHealth.IsDead))
        {
            float distToPlayer = Vector2.Distance(rb.position, playerTransform.position);
            if (distToPlayer <= detectionRadius)
            {
                Vector2 dir = ((Vector2)playerTransform.position - rb.position).normalized;
                velocity = dir * swoopSpeed;
                ApplyMovement(velocity);
                return;
            }
        }

        // Gentle horizontal patrol with sine-wave vertical hover
        if (rb.position.x >= spawnPosition.x + patrolDistance)
        {
            patrolDir = -1f;
        }
        else if (rb.position.x <= spawnPosition.x - patrolDistance)
        {
            patrolDir = 1f;
        }

        float targetY = spawnPosition.y + Mathf.Sin(Time.time * hoverFrequency + hoverPhaseOffset) * hoverAmplitude;
        float vy = (targetY - rb.position.y) * 4f;
        velocity = new Vector2(patrolDir * patrolSpeed, vy);

        ApplyMovement(velocity);
    }

    private void ApplyMovement(Vector2 velocity)
    {
        rb.linearVelocity = velocity;

        // Sprite artwork faces RIGHT (+X) by default
        if (Mathf.Abs(velocity.x) > 0.05f)
        {
            spriteRenderer.flipX = velocity.x < 0f;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDamagePlayer(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDamagePlayer(other);
    }

    private void TryDamagePlayer(Collider2D other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<PlayerHealth>(out var targetHealth) && !targetHealth.IsDead)
        {
            targetHealth.TakeDamage(contactDamage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? (Vector3)spawnPosition : transform.position;
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.6f);
        Gizmos.DrawLine(origin + Vector3.left * patrolDistance, origin + Vector3.right * patrolDistance);
        Gizmos.color = new Color(1f, 0.4f, 0.4f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
