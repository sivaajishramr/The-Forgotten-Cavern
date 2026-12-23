using System.Collections;
using UnityEngine;

/// <summary>
/// Lightweight, reusable patrol/chase/attack AI for the common PlagueAlchemist enemy.
/// Turns around at platform edges or walls, chases the Player within detectionRange,
/// executes telegraphed censer slashes via Animation Events, and reacts with hit-flash,
/// knockback, and a green mist burst on death.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator))]
public class PlagueAlchemistAI : MonoBehaviour, IDamageable
{
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");

    [Header("Stats")]
    public int maxHP = 3;
    public int damage = 1;

    [Header("Movement & Patrol")]
    public float moveSpeed = 1.6f;
    public float chaseSpeed = 2.6f;
    public float patrolDistance = 3.0f;
    public Transform pointA;
    public Transform pointB;

    [Header("Detection & Attack")]
    public float detectionRange = 5.5f;
    public float attackRange = 1.9f;
    public float attackCooldown = 1.4f;
    [SerializeField] private float elevationTolerance = 2.4f;

    [Header("Environment Checks")]
    [SerializeField] private float edgeCheckForward = 0.65f;
    [SerializeField] private float edgeCheckDown = 1.2f;
    [SerializeField] private float wallCheckDistance = 0.65f;
    [SerializeField] private LayerMask groundLayer;

    [Header("References & Juice")]
    [SerializeField] private GameObject attackHitbox;
    [SerializeField] private PlagueAlchemistHitbox hitboxScript;
    [SerializeField] private float hitFlashDuration = 0.08f;
    [SerializeField] private float knockbackSpeed = 3.5f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private Transform playerTransform;
    private PlayerHealth playerHealth;

    private int currentHP;
    private float spawnX;
    private float patrolDir = 1f;
    private float facingDir = 1f;
    private float hitboxBaseX = 1.15f;
    private float attackCooldownTimer;
    private float knockbackTimer;
    private bool isAttacking;
    private bool isDead;
    private Color originalColor = Color.white;
    private Coroutine flashRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        originalColor = spriteRenderer.color;
        currentHP = maxHP;
        spawnX = transform.position.x;

        if (groundLayer.value == 0)
        {
            groundLayer = LayerMask.GetMask("ground", "Ground");
        }

        if (attackHitbox != null)
        {
            hitboxBaseX = Mathf.Abs(attackHitbox.transform.localPosition.x);
            if (hitboxScript == null) hitboxScript = attackHitbox.GetComponent<PlagueAlchemistHitbox>();
            if (hitboxScript != null) hitboxScript.damage = damage;
            attackHitbox.SetActive(false);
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
        if (isDead)
        {
            return;
        }

        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.fixedDeltaTime;
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (isAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // Check Chase / Attack conditions
        if (playerTransform != null && (playerHealth == null || !playerHealth.IsDead))
        {
            float dx = playerTransform.position.x - transform.position.x;
            float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
            float absDx = Mathf.Abs(dx);

            if (absDx <= detectionRange && dy <= elevationTolerance)
            {
                float dir = dx >= 0f ? 1f : -1f;
                SetFacing(dir);

                if (absDx <= attackRange)
                {
                    animator.SetBool(IsWalkingHash, false);
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                    if (attackCooldownTimer <= 0f)
                    {
                        isAttacking = true;
                        attackCooldownTimer = attackCooldown;
                        if (hitboxScript != null) hitboxScript.damage = damage;
                        animator.ResetTrigger(AttackTriggerHash);
                        animator.SetTrigger(AttackTriggerHash);
                    }
                    return;
                }

                // Stop at edge if chasing so we don't walk off cliffs
                if (IsLedgeOrWallAhead(dir))
                {
                    animator.SetBool(IsWalkingHash, false);
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    return;
                }

                animator.SetBool(IsWalkingHash, true);
                rb.linearVelocity = new Vector2(dir * chaseSpeed, rb.linearVelocity.y);
                return;
            }
        }

        // Patrol
        float minX = (pointA != null && pointB != null) ? Mathf.Min(pointA.position.x, pointB.position.x) : spawnX - patrolDistance;
        float maxX = (pointA != null && pointB != null) ? Mathf.Max(pointA.position.x, pointB.position.x) : spawnX + patrolDistance;

        if (transform.position.x >= maxX || (patrolDir > 0f && IsLedgeOrWallAhead(1f)))
        {
            patrolDir = -1f;
        }
        else if (transform.position.x <= minX || (patrolDir < 0f && IsLedgeOrWallAhead(-1f)))
        {
            patrolDir = 1f;
        }

        SetFacing(patrolDir);
        animator.SetBool(IsWalkingHash, true);
        rb.linearVelocity = new Vector2(patrolDir * moveSpeed, rb.linearVelocity.y);
    }

    private bool IsLedgeOrWallAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * edgeCheckForward, 0.35f);
        bool hasGroundAhead = Physics2D.Raycast(origin, Vector2.down, edgeCheckDown, groundLayer);
        bool hitWall = Physics2D.Raycast((Vector2)transform.position + new Vector2(0f, 0.9f), new Vector2(dir, 0f), wallCheckDistance, groundLayer);
        return !hasGroundAhead || hitWall;
    }

    private void SetFacing(float dir)
    {
        facingDir = dir >= 0f ? 1f : -1f;
        // Sprite artwork faces RIGHT (+X) by default
        spriteRenderer.flipX = facingDir < 0f;

        if (attackHitbox != null)
        {
            Vector3 lp = attackHitbox.transform.localPosition;
            lp.x = hitboxBaseX * facingDir;
            attackHitbox.transform.localPosition = lp;
        }
    }

    // -------------------------
    // ANIMATION EVENTS
    // -------------------------
    public void EnableAttackHitbox()
    {
        if (attackHitbox != null && !isDead)
        {
            attackHitbox.SetActive(true);
        }
    }

    public void DisableAttackHitbox()
    {
        if (attackHitbox != null)
        {
            attackHitbox.SetActive(false);
        }
    }

    public void OnAttackComplete()
    {
        if (attackHitbox != null)
        {
            attackHitbox.SetActive(false);
        }
        isAttacking = false;
    }

    // -------------------------
    // DAMAGE & DEATH
    // -------------------------
    public void TakeDamage(int amount)
    {
        if (isDead || amount <= 0)
        {
            return;
        }

        currentHP -= amount;

        if (playerTransform != null)
        {
            float pushDir = Mathf.Sign(transform.position.x - playerTransform.position.x);
            if (Mathf.Approximately(pushDir, 0f)) pushDir = 1f;
            rb.linearVelocity = new Vector2(pushDir * knockbackSpeed, 2.2f);
            knockbackTimer = 0.14f;
        }

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());

        if (currentHP <= 0)
        {
            Die();
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = new Color(1f, 1f, 1f, 1f);
        yield return new WaitForSeconds(hitFlashDuration);
        if (!isDead)
        {
            spriteRenderer.color = originalColor;
        }
        flashRoutine = null;
    }

    private void Die()
    {
        isDead = true;
        DisableAttackHitbox();
        SpawnGreenMistBurst();
        Destroy(gameObject);
    }

    private void SpawnGreenMistBurst()
    {
        GameObject burst = new GameObject("PlagueMistBurst");
        burst.transform.position = transform.position + new Vector3(0f, 1.0f, 0f);
        ParticleSystem ps = burst.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startColor = new Color(0.32f, 0.85f, 0.38f, 0.85f);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;

        var rend = burst.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = spriteRenderer.sortingOrder + 1;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) rend.material = new Material(shader);
        }

        ps.Emit(18);
        Destroy(burst, 1.2f);
    }

    private void OnDrawGizmosSelected()
    {
        float originX = Application.isPlaying ? spawnX : transform.position.x;
        Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.55f);
        Gizmos.DrawLine(new Vector3(originX - patrolDistance, transform.position.y, 0f),
                        new Vector3(originX + patrolDistance, transform.position.y, 0f));
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
