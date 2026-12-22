using UnityEngine;

/// <summary>
/// Ground-patrolling ranged AI for EmberSpitter: walks between two points, stops to fire
/// a glowing EmberProjectile via Animation Event on Frame 3 of EmberSpitter_Attack when the
/// Player is in range, and uses EnemyHealth for Player melee and Magic Bolt damage.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator))]
public class EmberSpitterAI : MonoBehaviour
{
    private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");

    [Header("Patrol")]
    [SerializeField] private float patrolSpeed = 1.6f;
    [SerializeField] private float patrolDistance = 3.0f;

    [Header("Ranged Attack")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float detectionRange = 7.5f;
    [SerializeField] private float attackCooldown = 2.4f;
    [SerializeField] private float attackLockDuration = 0.65f;
    [SerializeField] private float projectileSpeed = 7.5f;
    [SerializeField] private float projectileArcVy = 1.5f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private Transform playerTransform;
    private PlayerHealth playerHealth;

    private float spawnX;
    private float patrolDir = 1f;
    private float facingDir = 1f;
    private float firePointBaseX = 0.85f;
    private float attackCooldownTimer;
    private float attackLockTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        spawnX = transform.position.x;

        if (firePoint != null)
        {
            firePointBaseX = Mathf.Abs(firePoint.localPosition.x);
        }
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
        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.fixedDeltaTime;
        }

        if (attackLockTimer > 0f)
        {
            attackLockTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // Check if Player is in ranged attack distance
        if (playerTransform != null && (playerHealth == null || !playerHealth.IsDead))
        {
            float dx = playerTransform.position.x - transform.position.x;
            float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= detectionRange && dy <= 3.5f && attackCooldownTimer <= 0f)
            {
                SetFacing(dx >= 0f ? 1f : -1f);
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                attackCooldownTimer = attackCooldown;
                attackLockTimer = attackLockDuration;
                animator.ResetTrigger(AttackTriggerHash);
                animator.SetTrigger(AttackTriggerHash);
                return;
            }
        }

        // Horizontal patrol between spawnX - patrolDistance and spawnX + patrolDistance
        if (transform.position.x >= spawnX + patrolDistance)
        {
            patrolDir = -1f;
        }
        else if (transform.position.x <= spawnX - patrolDistance)
        {
            patrolDir = 1f;
        }

        SetFacing(patrolDir);
        rb.linearVelocity = new Vector2(patrolDir * patrolSpeed, rb.linearVelocity.y);
    }

    private void SetFacing(float dir)
    {
        facingDir = dir >= 0f ? 1f : -1f;
        // Artwork faces RIGHT (+X) by default
        spriteRenderer.flipX = facingDir < 0f;

        if (firePoint != null)
        {
            Vector3 lp = firePoint.localPosition;
            lp.x = firePointBaseX * facingDir;
            firePoint.localPosition = lp;
        }
    }

    /// <summary>
    /// Called by the Animation Event on Frame 3 of EmberSpitter_Attack.anim.
    /// </summary>
    public void SpawnEmberProjectile()
    {
        if (projectilePrefab == null)
        {
            return;
        }

        Vector3 spawnPos = firePoint != null
            ? firePoint.position
            : transform.position + new Vector3(firePointBaseX * facingDir, 0.5f, 0f);

        GameObject projObj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        if (projObj.TryGetComponent<EmberProjectile>(out var proj))
        {
            proj.Launch(new Vector2(facingDir * projectileSpeed, projectileArcVy));
        }
    }

    private void OnDrawGizmosSelected()
    {
        float originX = Application.isPlaying ? spawnX : transform.position.x;
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.6f);
        Gizmos.DrawLine(
            new Vector3(originX - patrolDistance, transform.position.y, 0f),
            new Vector3(originX + patrolDistance, transform.position.y, 0f)
        );
        Gizmos.color = new Color(1f, 0.25f, 0.1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}
