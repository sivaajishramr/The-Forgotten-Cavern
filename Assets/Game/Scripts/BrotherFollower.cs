using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls the Brother companion to follow the Player smoothly using
/// hysteresis, behind-player slotting, and jump-point breadcrumbs.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(SpriteRenderer))]
public class BrotherFollower : MonoBehaviour
{
    private struct Breadcrumb
    {
        public Vector2 position;
        public bool isJump;
    }

    [Header("Player to Follow")]
    [Tooltip("Target player. If left empty, automatically finds the Player in the scene.")]
    public Transform playerTarget;

    [Header("Follow Settings")]
    [Tooltip("How far behind the Player the Brother stands.")]
    public float followOffset = 1.4f;
    [Tooltip("How far from his slot before he starts moving.")]
    public float startFollowDistance = 0.9f;
    [Tooltip("How close to his slot before he stops.")]
    public float stopThreshold = 0.25f;
    [Tooltip("Movement speed when following.")]
    public float moveSpeed = 4.8f;
    [Tooltip("Smoothness of horizontal acceleration.")]
    public float acceleration = 20f;

    [Header("Jump Settings")]
    public float jumpForce = 10f;
    public Transform groundCheck;
    public float groundCheckRadius = 0.15f;
    public LayerMask groundLayer;

    [Header("Pathing & Safety")]
    [Tooltip("Distance the Player moves before recording a new breadcrumb.")]
    public float breadcrumbSpacing = 0.4f;
    [Tooltip("Backup raycast distance to hop over small steps.")]
    public float obstacleRayDistance = 0.65f;
    [Tooltip("Teleport to Player if separated by this distance.")]
    public float maxDistanceBeforeTeleport = 16f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int JumpHash = Animator.StringToHash("Jump");

    private const float JumpCooldown = 0.35f;
    private const int MaxBreadcrumbs = 30;

    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private PlayerMovement playerMovement;

    private readonly Queue<Breadcrumb> path = new();
    private Vector2 lastRecordedPos;
    private bool isGrounded;
    private bool isFollowing;
    private float lastJumpTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (groundCheck == null)
        {
            Transform found = transform.Find("groundCheck");
            if (found != null)
            {
                groundCheck = found;
            }
        }
    }

    private void Start()
    {
        FindPlayer();
    }

    private void OnDestroy()
    {
        if (playerMovement != null)
        {
            playerMovement.OnJumped -= HandlePlayerJumped;
        }
    }

    private void FixedUpdate()
    {
        if (playerTarget == null)
        {
            FindPlayer();
            if (playerTarget == null) return;
        }

        CheckGrounded();
        RecordBreadcrumbs();

        // Safe teleport if stranded far behind
        if (Vector2.Distance(transform.position, playerTarget.position) > maxDistanceBeforeTeleport)
        {
            rb.position = playerTarget.position;
            rb.linearVelocity = Vector2.zero;
            path.Clear();
            lastRecordedPos = playerTarget.position;
            isFollowing = false;
            return;
        }

        // Hysteresis around the slot behind the Player
        float playerFacing = Mathf.Sign(playerTarget.localScale.x);
        float desiredX = playerTarget.position.x - (playerFacing * followOffset);
        float deltaToSlotX = desiredX - transform.position.x;
        float absDeltaToSlotX = Mathf.Abs(deltaToSlotX);

        if (absDeltaToSlotX > startFollowDistance)
        {
            isFollowing = true;
        }
        else if (absDeltaToSlotX < stopThreshold && path.Count == 0)
        {
            isFollowing = false;
        }

        float targetVelocityX = 0f;

        if (isFollowing)
        {
            float targetX = GetNextTargetX(desiredX);
            float deltaX = targetX - transform.position.x;

            if (Mathf.Abs(deltaX) > 0.1f)
            {
                float direction = Mathf.Sign(deltaX);
                targetVelocityX = direction * moveSpeed;

                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = direction < 0f;
                }

                // Backup step-up jump if blocked by a wall
                if (isGrounded && Time.time - lastJumpTime > JumpCooldown && HasWallAhead(direction))
                {
                    DoJump();
                }
            }
            else if (absDeltaToSlotX < stopThreshold)
            {
                isFollowing = false;
                path.Clear();
            }
        }
        else
        {
            if (path.Count > 0)
            {
                path.Clear();
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = playerFacing < 0f;
            }
        }

        float newVx = Mathf.MoveTowards(rb.linearVelocity.x, targetVelocityX, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(newVx, rb.linearVelocity.y);

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, isFollowing ? Mathf.Abs(newVx) : 0f);
        }
    }

    private float GetNextTargetX(float fallbackSlotX)
    {
        while (path.Count > 0)
        {
            Breadcrumb next = path.Peek();
            float dx = Mathf.Abs(next.position.x - transform.position.x);

            if (next.isJump && dx < 0.45f)
            {
                if (isGrounded && Time.time - lastJumpTime > JumpCooldown)
                {
                    DoJump();
                }
                path.Dequeue();
                continue;
            }

            if (!next.isJump && dx < 0.3f)
            {
                path.Dequeue();
                continue;
            }

            return next.position.x;
        }

        return fallbackSlotX;
    }

    private void RecordBreadcrumbs()
    {
        if (!isFollowing)
        {
            lastRecordedPos = playerTarget.position;
            return;
        }

        if (Vector2.Distance(playerTarget.position, lastRecordedPos) >= breadcrumbSpacing)
        {
            EnqueueBreadcrumb(playerTarget.position, false);
            lastRecordedPos = playerTarget.position;
        }
    }

    private void HandlePlayerJumped()
    {
        if (playerTarget == null) return;
        EnqueueBreadcrumb(playerTarget.position, true);
        lastRecordedPos = playerTarget.position;
    }

    private void EnqueueBreadcrumb(Vector2 pos, bool isJump)
    {
        if (path.Count >= MaxBreadcrumbs)
        {
            path.Dequeue();
        }
        path.Enqueue(new Breadcrumb { position = pos, isJump = isJump });
    }

    private void DoJump()
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        lastJumpTime = Time.time;

        if (animator != null)
        {
            animator.SetTrigger(JumpHash);
        }
    }

    private void CheckGrounded()
    {
        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        }
        else
        {
            isGrounded = Physics2D.Raycast(transform.position, Vector2.down, 0.6f, groundLayer);
        }
    }

    private bool HasWallAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + Vector2.up * 0.1f;
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.right * dir, obstacleRayDistance, groundLayer);
        return hit.collider != null;
    }

    private void FindPlayer()
    {
        playerMovement = FindFirstObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            playerTarget = playerMovement.transform;
            if (groundLayer.value == 0)
            {
                groundLayer = playerMovement.groundLayer;
            }
            playerMovement.OnJumped -= HandlePlayerJumped;
            playerMovement.OnJumped += HandlePlayerJumped;
            lastRecordedPos = playerTarget.position;
            IgnorePlayerCollision();
            return;
        }

        GameObject go = GameObject.FindWithTag("Player");
        if (go != null)
        {
            playerTarget = go.transform;
            lastRecordedPos = playerTarget.position;
            IgnorePlayerCollision();
        }
    }

    private void IgnorePlayerCollision()
    {
        if (playerTarget == null) return;

        Collider2D myCol = GetComponent<Collider2D>();
        Collider2D playerCol = playerTarget.GetComponent<Collider2D>();
        if (myCol != null && playerCol != null)
        {
            Physics2D.IgnoreCollision(myCol, playerCol, true);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
