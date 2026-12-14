using UnityEngine;

/// <summary>
/// AI controller for the Moss Crawler enemy.
/// Supports both immediate platform patrolling and camouflaged plant-ambush mode.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator), typeof(EnemyHealth))]
public class MossCrawlerAI : MonoBehaviour
{
    private enum CrawlerState
    {
        HiddenPlant,
        Revealing,
        Patrol,
        Chase,
        Attacking
    }

    [Header("Spawn Mode")]
    [SerializeField] private bool startHiddenAsPlant = false;
    [SerializeField] private float ambushRadius = 4.0f;
    [SerializeField] private float revealDuration = 0.4f;

    [Header("Movement & Patrol")]
    [SerializeField] private float patrolSpeed = 1.8f;
    [SerializeField] private float chaseSpeed = 3.2f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckAhead = 0.55f;
    [SerializeField] private float groundCheckDepth = 1.2f;
    [SerializeField] private float wallCheckDistance = 0.6f;

    [Header("Combat")]
    [SerializeField] private float chaseRange = 6.0f;
    [SerializeField] private float attackRange = 1.4f;
    [SerializeField] private float attackDuration = 0.4f;
    [SerializeField] private float attackCooldown = 1.2f;
    [SerializeField] private int attackDamage = 1;

    private static readonly int HashIsHidden = Animator.StringToHash("IsHidden");
    private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int HashReveal = Animator.StringToHash("Reveal");
    private static readonly int HashAttack = Animator.StringToHash("Attack");

    private Rigidbody2D rb;
    private CapsuleCollider2D capsuleCol;
    private SpriteRenderer spriteRenderer;
    private Animator animator;

    private Transform playerTransform;
    private PlayerHealth playerHealth;
    private PlayerDash playerDash;

    private CrawlerState state;
    private float facingDir = 1f;
    private float desiredMoveDir;
    private float stateTimer;
    private float attackCooldownTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        capsuleCol = GetComponent<CapsuleCollider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();

        if (groundLayer.value == 0)
        {
            int groundMask = LayerMask.GetMask("ground");
            groundLayer = groundMask != 0 ? groundMask : LayerMask.GetMask("Default");
        }
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
            playerDash = playerObj.GetComponent<PlayerDash>();
        }

        if (startHiddenAsPlant)
        {
            state = CrawlerState.HiddenPlant;
            animator.SetBool(HashIsHidden, true);
            animator.Play("HiddenPlant", 0, 0f);
        }
        else
        {
            state = CrawlerState.Patrol;
            animator.SetBool(HashIsHidden, false);
        }

        UpdateFacingVisuals();
    }

    private void Update()
    {
        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        float distToPlayer = playerTransform != null
            ? Vector2.Distance(transform.position, playerTransform.position)
            : float.MaxValue;

        switch (state)
        {
            case CrawlerState.HiddenPlant:
                desiredMoveDir = 0f;
                if (distToPlayer <= ambushRadius)
                {
                    BeginRevealAmbush();
                }
                break;

            case CrawlerState.Revealing:
                desiredMoveDir = 0f;
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    state = distToPlayer <= chaseRange ? CrawlerState.Chase : CrawlerState.Patrol;
                }
                break;

            case CrawlerState.Attacking:
                desiredMoveDir = 0f;
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    state = distToPlayer <= chaseRange ? CrawlerState.Chase : CrawlerState.Patrol;
                }
                break;

            case CrawlerState.Patrol:
            case CrawlerState.Chase:
                UpdateActiveBehavior(distToPlayer);
                break;
        }

        bool isMoving = (state == CrawlerState.Patrol || state == CrawlerState.Chase) && Mathf.Abs(desiredMoveDir) > 0.01f;
        animator.SetBool(HashIsMoving, isMoving);
    }

    private void FixedUpdate()
    {
        if (state == CrawlerState.HiddenPlant || state == CrawlerState.Revealing || state == CrawlerState.Attacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float speed = state == CrawlerState.Chase ? chaseSpeed : patrolSpeed;

        if (Mathf.Abs(desiredMoveDir) > 0.01f)
        {
            bool hasGround = IsGroundAhead(desiredMoveDir);
            bool hasWall = IsWallAhead(desiredMoveDir);

            if (!hasGround || hasWall)
            {
                if (state == CrawlerState.Patrol)
                {
                    facingDir = -facingDir;
                    desiredMoveDir = facingDir;
                    UpdateFacingVisuals();
                }
                else
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    animator.SetBool(HashIsMoving, false);
                    return;
                }
            }
        }

        rb.linearVelocity = new Vector2(desiredMoveDir * speed, rb.linearVelocity.y);
    }

    private void BeginRevealAmbush()
    {
        state = CrawlerState.Revealing;
        stateTimer = revealDuration;
        animator.SetBool(HashIsHidden, false);
        animator.SetTrigger(HashReveal);

        if (playerTransform != null)
        {
            FaceTowards(playerTransform.position.x);
        }
    }

    private void UpdateActiveBehavior(float distToPlayer)
    {
        if (playerTransform != null && distToPlayer <= attackRange)
        {
            FaceTowards(playerTransform.position.x);
            desiredMoveDir = 0f;

            if (attackCooldownTimer <= 0f)
            {
                PerformAttack();
            }
            return;
        }

        if (playerTransform != null && distToPlayer <= chaseRange)
        {
            state = CrawlerState.Chase;
            float dx = playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.1f)
            {
                FaceTowards(playerTransform.position.x);
                desiredMoveDir = facingDir;
            }
            else
            {
                desiredMoveDir = 0f;
            }
            return;
        }

        state = CrawlerState.Patrol;
        desiredMoveDir = facingDir;
    }

    private void PerformAttack()
    {
        state = CrawlerState.Attacking;
        stateTimer = attackDuration;
        attackCooldownTimer = attackCooldown;
        animator.SetTrigger(HashAttack);

        if (playerHealth != null && (playerDash == null || !playerDash.IsDashing))
        {
            playerHealth.TakeDamage(attackDamage);
        }
    }

    private void FaceTowards(float targetX)
    {
        float newDir = targetX >= transform.position.x ? 1f : -1f;
        if (!Mathf.Approximately(newDir, facingDir))
        {
            facingDir = newDir;
            UpdateFacingVisuals();
        }
    }

    private void UpdateFacingVisuals()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = facingDir < 0f;
        }
    }

    private bool IsGroundAhead(float dir)
    {
        Vector2 origin = new Vector2(
            transform.position.x + dir * groundCheckAhead,
            transform.position.y + 0.25f
        );
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, groundCheckDepth, groundLayer);
        return hit.collider != null;
    }

    private bool IsWallAhead(float dir)
    {
        float midY = capsuleCol != null ? capsuleCol.bounds.center.y : transform.position.y + 0.4f;
        Vector2 origin = new Vector2(transform.position.x, midY);
        RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(dir, 0f), wallCheckDistance, groundLayer);
        return hit.collider != null && !hit.collider.isTrigger;
    }

    private void OnDrawGizmosSelected()
    {
        if (startHiddenAsPlant)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, ambushRadius);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, chaseRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
