using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float jumpForce = 10f;

    [Header("Double Jump")]
    public int maxJumps = 2;
    public float jumpCooldown = 0.1f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public Vector2 groundCheckSize = new Vector2(0.32f, 0.12f);
    public LayerMask groundLayer;

    public event System.Action OnJumped;

    private Rigidbody2D rb;
    private Animator animator;

    private int jumpCount = 0;
    private float jumpCooldownTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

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

        // 2. Fallback to Legacy Input (if enabled in project)
        if (Mathf.Approximately(moveInput, 0f))
        {
            try
            {
                float h = Input.GetAxisRaw("Horizontal");
                if (Mathf.Abs(h) > 0.1f)
                {
                    moveInput = Mathf.Sign(h);
                }
            }
            catch
            {
                // Old input system disabled; ignored
            }
        }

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
        // RESET JUMPS WHEN GROUNDED
        // -------------------------
        if (jumpCooldownTimer > 0f)
        {
            jumpCooldownTimer -= Time.deltaTime;
        }

        // Prevent immediate ground-reset right after jumping or while still moving upward
        bool canResetJumps = jumpCooldownTimer <= 0f && (rb == null || rb.linearVelocity.y <= 0.05f);
        if (canResetJumps && IsGrounded())
        {
            jumpCount = 0;
        }

        // -------------------------
        // JUMP (Space or W Key)
        // -------------------------
        bool jumpPressed = false;

        if (Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame))
        {
            jumpPressed = true;
        }

        if (!jumpPressed)
        {
            try
            {
                if (Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W))
                {
                    jumpPressed = true;
                }
            }
            catch
            {
                // Old input system disabled; ignored
            }
        }

        if (jumpPressed && jumpCount < maxJumps)
        {
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            }

            jumpCount++;
            jumpCooldownTimer = jumpCooldown;
            OnJumped?.Invoke();

            if (animator != null)
            {
                animator.SetTrigger("Jump");
            }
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