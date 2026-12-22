using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float jumpForce = 10.5f;

    [Header("Triple Jump")]
    public int maxJumps = 3;
    public float jumpCooldown = 0.1f;

    [Header("Jump Feel")]
    public float coyoteTime = 0.11f;
    public float jumpBufferTime = 0.11f;
    public float fallGravityMultiplier = 1.4f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public Vector2 groundCheckSize = new Vector2(0.32f, 0.12f);
    public LayerMask groundLayer;

    public event System.Action OnJumped;

    private Rigidbody2D rb;
    private Animator animator;
    private PlayerDash playerDash;
    private PlayerGrapple playerGrapple;

    private int jumpsRemaining = 0;
    private float jumpCooldownTimer = 0f;
    private float coyoteTimer = 0f;
    private float jumpBufferTimer = 0f;
    private float baseGravityScale = 2f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        playerDash = GetComponent<PlayerDash>();
        playerGrapple = GetComponent<PlayerGrapple>();

        if (rb != null)
        {
            baseGravityScale = rb.gravityScale;
        }

        jumpsRemaining = maxJumps;

        if (groundCheck == null)
        {
            // Auto-find child named groundCheck if unassigned
            Transform found = transform.Find("groundCheck");
            if (found != null) groundCheck = found;
        }
    }

    private void Update()
    {
        // -------------------------
        // MOVEMENT INPUT (New + Legacy Support)
        // -------------------------
        float moveInput = 0f;

        // 1. New Input System Keyboard
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
            {
                moveInput = -1f;
            }
            else if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
            {
                moveInput = 1f;
            }
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        // 2. Fallback to Legacy Input (only compiled when Legacy Input Manager is enabled)
        if (Mathf.Approximately(moveInput, 0f))
        {
            float h = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(h) > 0.1f)
            {
                moveInput = Mathf.Sign(h);
            }
        }
#endif

        // -------------------------
        // VELOCITY
        // -------------------------
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(
                moveInput * moveSpeed,
                rb.linearVelocity.y
            );
        }

        // -------------------------
        // ANIMATION SPEED
        // -------------------------
        if (animator != null)
        {
            animator.SetFloat("Speed", Mathf.Abs(moveInput));
        }

        // -------------------------
        // PLAYER FLIP
        // -------------------------
        if (moveInput > 0f)
        {
            transform.localScale = new Vector3(1f, 1f, 1f);
        }
        else if (moveInput < 0f)
        {
            transform.localScale = new Vector3(-1f, 1f, 1f);
        }

        // -------------------------
        // RESET JUMPS & COYOTE TIME WHEN GROUNDED
        // -------------------------
        bool inSpecialMovement =
            (playerDash != null && playerDash.IsDashing) ||
            (playerGrapple != null && playerGrapple.IsGrappling);

        if (jumpCooldownTimer > 0f)
        {
            jumpCooldownTimer -= Time.deltaTime;
        }

        // Prevent immediate ground-reset right after jumping or while still moving upward
        bool canResetJumps = jumpCooldownTimer <= 0f && (rb == null || rb.linearVelocity.y <= 0.05f);
        bool grounded = canResetJumps && IsGrounded();

        if (grounded)
        {
            jumpsRemaining = maxJumps;
            coyoteTimer = coyoteTime;
        }
        else if (coyoteTimer > 0f)
        {
            coyoteTimer -= Time.deltaTime;
        }

        // -------------------------
        // JUMP INPUT (Space / W / Up Arrow)
        // -------------------------
        bool jumpPressed = false;

        if (Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame ||
             Keyboard.current.wKey.wasPressedThisFrame ||
             Keyboard.current.upArrowKey.wasPressedThisFrame))
        {
            jumpPressed = true;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        if (!jumpPressed &&
            (Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space) ||
             Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)))
        {
            jumpPressed = true;
        }
#endif

        if (jumpPressed)
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        // Execute fixed-height ground/coyote jump or mid-air jump
        if (jumpBufferTimer > 0f && !inSpecialMovement)
        {
            bool canCoyoteJump = coyoteTimer > 0f;
            bool canAirJump = !canCoyoteJump && jumpsRemaining > 0;

            if (canCoyoteJump || canAirJump)
            {
                if (rb != null)
                {
                    if (!canCoyoteJump)
                    {
                        // Reset vertical velocity before applying jumpForce so mid-air jumps always feel snappy
                        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
                    }

                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                }

                if (canCoyoteJump)
                {
                    jumpsRemaining = Mathf.Max(0, maxJumps - 1);
                    coyoteTimer = 0f;
                }
                else
                {
                    jumpsRemaining--;
                }

                jumpBufferTimer = 0f;
                jumpCooldownTimer = jumpCooldown;
                OnJumped?.Invoke();

                if (animator != null)
                {
                    animator.SetTrigger("Jump");
                }
            }
        }

        // Consistent gravity with crisp descent (never overrides dash/grapple zero-gravity)
        if (!inSpecialMovement && rb != null)
        {
            rb.gravityScale = rb.linearVelocity.y < 0f
                ? baseGravityScale * fallGravityMultiplier
                : baseGravityScale;
        }
    }

    // -------------------------
    // GROUND CHECK
    // -------------------------
    private bool IsGrounded()
    {
        if (groundCheck != null)
        {
            return Physics2D.OverlapBox(
                groundCheck.position,
                groundCheckSize,
                0f,
                groundLayer
            );
        }

        // Fallback: check 0.6 units below center
        return Physics2D.Raycast(transform.position, Vector2.down, 0.6f, groundLayer);
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }
    }
}