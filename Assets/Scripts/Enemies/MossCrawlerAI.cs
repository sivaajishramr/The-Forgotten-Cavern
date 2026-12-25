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
    [SerializeField] private float groundCheckDepth = 2.5f;
    [SerializeField] private float wallCheckDistance = 0.6f;
    [SerializeField] private float lowKneeHeightOffset = 0.15f;
    [SerializeField] private float highHeadHeightOffset = 0.25f;
    [SerializeField] private float stepHopVelocity = 7.5f;
    [SerializeField] private float maxClimbAngle = 50f;
    [SerializeField] private float stallSpeedThreshold = 0.3f;
    [SerializeField] private float stallHopDelay = 0.2f;
    [SerializeField] private float turnCooldown = 0.35f;
    [SerializeField] private float stuckCheckInterval = 0.6f;
    [SerializeField] private float stuckMinDistance = 0.05f;

    [Header("Combat")]
    [SerializeField] private float chaseRange = 6.0f;
    [SerializeField] private float attackRange = 1.35f;
    [SerializeField] private float maxAttackHeightDiff = 0.85f;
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
    private float nextTurnTime;
    private float stuckTimer;
    private float stuckLastX;
    private float stallTimer;
    private float prevFixedX;
    private bool hasAttemptedStallHop;
    private ContactFilter2D groundFilter;
    private readonly RaycastHit2D[] raycastHits = new RaycastHit2D[2];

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

        groundFilter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = groundLayer,
            useTriggers = false
        };

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
        {
            Physics2D.IgnoreLayerCollision(enemyLayer, enemyLayer, true);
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
            IgnorePlayerCollision(playerObj);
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
        stuckLastX = rb.position.x;
        prevFixedX = rb.position.x;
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
        float actualSpeed = Time.fixedDeltaTime > 0f
            ? Mathf.Abs(rb.position.x - prevFixedX) / Time.fixedDeltaTime
            : 0f;
        prevFixedX = rb.position.x;

        if (state == CrawlerState.HiddenPlant || state == CrawlerState.Revealing || state == CrawlerState.Attacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            ResetStuckTracker();
            return;
        }

        float speed = state == CrawlerState.Chase ? chaseSpeed : patrolSpeed;
        bool grounded = IsGrounded();

        if (Mathf.Abs(desiredMoveDir) > 0.01f)
        {
            bool hasGround = IsGroundAhead(desiredMoveDir);

            float kneeY = capsuleCol != null ? capsuleCol.bounds.min.y + lowKneeHeightOffset : transform.position.y + lowKneeHeightOffset;
            float headY = capsuleCol != null ? capsuleCol.bounds.max.y + highHeadHeightOffset : transform.position.y + 0.8f + highHeadHeightOffset;
            bool lowKneeHit = IsForwardRayHit(desiredMoveDir, kneeY, wallCheckDistance, out float kneeAngle);
            bool highHeadHit = IsForwardRayHit(desiredMoveDir, headY, wallCheckDistance, out _);

            // Low knee hits terrain while head is clear -> auto step-up / hop onto mound or ledge
            if (lowKneeHit && !highHeadHit && kneeAngle > maxClimbAngle)
            {
                if (grounded)
                {
                    rb.linearVelocity = new Vector2(desiredMoveDir * speed, stepHopVelocity);
                    return;
                }
            }

            bool tallWallAhead = lowKneeHit && highHeadHit;
            bool pitAhead = state == CrawlerState.Patrol && !hasGround;

            if (tallWallAhead || pitAhead)
            {
                if (state == CrawlerState.Patrol)
                {
                    if (Time.time >= nextTurnTime)
                    {
                        FlipDirection();
                    }
                    else
                    {
                        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                        return;
                    }
                }
                else
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    animator.SetBool(HashIsMoving, false);
                    ResetStuckTracker();
                    return;
                }
            }

            // Stall-recovery hop while grounded & trying to walk (clears curved tile lips before flipping)
            if (grounded && actualSpeed < stallSpeedThreshold)
            {
                stallTimer += Time.fixedDeltaTime;
                if (stallTimer >= stallHopDelay && !hasAttemptedStallHop)
                {
                    hasAttemptedStallHop = true;
                    stallTimer = 0f;
                    rb.linearVelocity = new Vector2(desiredMoveDir * speed, stepHopVelocity);
                    return;
                }
            }
            else
            {
                stallTimer = 0f;
                hasAttemptedStallHop = false;
            }

            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckCheckInterval)
            {
                if (Mathf.Abs(rb.position.x - stuckLastX) < stuckMinDistance)
                {
                    FlipDirection();
                }
                ResetStuckTracker();
            }
        }
        else
        {
            ResetStuckTracker();
        }

        if (grounded && rb.linearVelocity.y <= 0.1f && TryGetWalkableSlopeNormal(out Vector2 groundNormal, out float slopeAngle) && slopeAngle >= 5f)
        {
            Vector2 slopeTangent = Vector2.Perpendicular(groundNormal) * -desiredMoveDir;
            rb.linearVelocity = slopeTangent.normalized * speed;
        }
        else
        {
            rb.linearVelocity = new Vector2(desiredMoveDir * speed, rb.linearVelocity.y);
        }
    }

    private void BeginRevealAmbush()
    {
        state = CrawlerState.Revealing;
        stateTimer = revealDuration;
        animator.SetBool(HashIsHidden, false);
        animator.SetTrigger(HashReveal);

        if (playerTransform != null)
        {
            FaceTowards(playerTransform.position.x, ignoreCooldown: true);
        }
    }

    private void UpdateActiveBehavior(float distToPlayer)
    {
        if (playerTransform != null)
        {
            float heightDiff = Mathf.Abs(playerTransform.position.y - transform.position.y);
            if (distToPlayer <= attackRange && heightDiff <= maxAttackHeightDiff)
            {
                FaceTowards(playerTransform.position.x, ignoreCooldown: true);
                desiredMoveDir = 0f;

                if (attackCooldownTimer <= 0f)
                {
                    PerformAttack();
                }
                return;
            }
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
            else if (playerTransform.position.y > transform.position.y + 0.5f)
            {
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

    private void FaceTowards(float targetX, bool ignoreCooldown = false)
    {
        float newDir = targetX >= transform.position.x ? 1f : -1f;
        if (!Mathf.Approximately(newDir, facingDir))
        {
            if (!ignoreCooldown && Time.time < nextTurnTime)
            {
                return;
            }
            facingDir = newDir;
            nextTurnTime = Time.time + turnCooldown;
            UpdateFacingVisuals();
        }
    }

    private void FlipDirection()
    {
        facingDir = -facingDir;
        desiredMoveDir = facingDir;
        nextTurnTime = Time.time + turnCooldown;
        UpdateFacingVisuals();
        ResetStuckTracker();
    }

    private void ResetStuckTracker()
    {
        stuckTimer = 0f;
        stallTimer = 0f;
        hasAttemptedStallHop = false;
        if (rb != null)
        {
            stuckLastX = rb.position.x;
        }
    }

    private void IgnorePlayerCollision(GameObject playerObj)
    {
        if (capsuleCol == null || playerObj == null)
        {
            return;
        }

        foreach (Collider2D playerCol in playerObj.GetComponentsInChildren<Collider2D>())
        {
            if (playerCol != null && !playerCol.isTrigger)
            {
                Physics2D.IgnoreCollision(capsuleCol, playerCol, true);
            }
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
        Vector2 origin = capsuleCol != null
            ? new Vector2(capsuleCol.bounds.center.x + dir * (capsuleCol.bounds.extents.x + 0.05f), capsuleCol.bounds.min.y + 0.15f)
            : new Vector2(transform.position.x + dir * groundCheckAhead, transform.position.y + 0.15f);

        int hits = Physics2D.Raycast(origin, Vector2.down, groundFilter, raycastHits, groundCheckDepth);
        return hits > 0;
    }

    private bool TryGetWalkableSlopeNormal(out Vector2 groundNormal, out float slopeAngle)
    {
        Vector2 origin = capsuleCol != null
            ? new Vector2(capsuleCol.bounds.center.x, capsuleCol.bounds.min.y + 0.15f)
            : new Vector2(transform.position.x, transform.position.y + 0.15f);

        int hits = Physics2D.Raycast(origin, Vector2.down, groundFilter, raycastHits, 0.6f);
        if (hits > 0)
        {
            groundNormal = raycastHits[0].normal;
            slopeAngle = Vector2.Angle(groundNormal, Vector2.up);
            return slopeAngle <= maxClimbAngle;
        }

        groundNormal = Vector2.up;
        slopeAngle = 0f;
        return false;
    }

    private bool IsGrounded()
    {
        if (capsuleCol != null)
        {
            return capsuleCol.IsTouchingLayers(groundLayer);
        }

        return Physics2D.OverlapCircle(transform.position, 0.25f, groundLayer) != null;
    }

    private bool IsForwardRayHit(float dir, float originY, float distance, out float surfaceAngle)
    {
        float originX = capsuleCol != null
            ? capsuleCol.bounds.center.x + dir * (capsuleCol.bounds.extents.x + 0.02f)
            : transform.position.x + dir * 0.45f;

        int hits = Physics2D.Raycast(new Vector2(originX, originY), new Vector2(dir, 0f), groundFilter, raycastHits, distance);
        if (hits <= 0)
        {
            surfaceAngle = 0f;
            return false;
        }

        surfaceAngle = Vector2.Angle(raycastHits[0].normal, Vector2.up);
        return true;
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
