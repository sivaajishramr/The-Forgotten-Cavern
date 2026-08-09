using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 3f;
    public float jumpForce = 10f;

    [Header("Double Jump")]
    public int maxJumps = 2;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    private Rigidbody2D rb;
    private Animator animator;

    private int jumpCount = 0;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        // -------------------------
        // MOVEMENT
        // -------------------------

        float moveInput = 0f;

        if (Keyboard.current.aKey.isPressed ||
            Keyboard.current.leftArrowKey.isPressed)
        {
            moveInput = -1f;
        }

        if (Keyboard.current.dKey.isPressed ||
            Keyboard.current.rightArrowKey.isPressed)
        {
            moveInput = 1f;
        }

        rb.linearVelocity = new Vector2(
            moveInput * moveSpeed,
            rb.linearVelocity.y
        );

        // -------------------------
        // WALK ANIMATION
        // -------------------------

        animator.SetFloat(
            "Speed",
            Mathf.Abs(moveInput)
        );

        // -------------------------
        // PLAYER FLIP
        // -------------------------

        if (moveInput > 0)
        {
            transform.localScale = new Vector3(
                1f,
                1f,
                1f
            );
        }
        else if (moveInput < 0)
        {
            transform.localScale = new Vector3(
                -1f,
                1f,
                1f
            );
        }

        // -------------------------
        // RESET JUMPS WHEN GROUNDED
        // -------------------------

        if (IsGrounded())
        {
            jumpCount = 0;
        }

        // -------------------------
        // DOUBLE JUMP
        // -------------------------

        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            if (jumpCount < maxJumps)
            {
                rb.linearVelocity = new Vector2(
                    rb.linearVelocity.x,
                    jumpForce
                );

                jumpCount++;

                animator.SetTrigger("Jump");
            }
        }
    }

    // -------------------------
    // GROUND CHECK
    // -------------------------

    private bool IsGrounded()
    {
        return Physics2D.OverlapCircle(
            groundCheck.position,
            groundCheckRadius,
            groundLayer
        );
    }
}