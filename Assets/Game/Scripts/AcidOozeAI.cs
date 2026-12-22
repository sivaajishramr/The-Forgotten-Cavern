using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Ceiling- or wall-clinging head-latch enemy. Drops/lunges onto the Player's head,
/// triggers the HeadCover wrap/loop animation, obscures vision with AcidSmokeOverlayController,
/// slows movement, and can be shaken off (3 Jump/Dash/Attack presses) or auto-expires.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator))]
public class AcidOozeAI : MonoBehaviour
{
    public enum MountMode
    {
        Ceiling,
        LeftWall,
        RightWall
    }

    public enum OozeState
    {
        Clinging,
        Dropping,
        LatchedOnHead,
        Escaping
    }

    private static readonly int DropTriggerHash = Animator.StringToHash("Drop");
    private static readonly int LatchTriggerHash = Animator.StringToHash("Latch");

    [Header("Mount & Detection")]
    [SerializeField] private MountMode mountMode = MountMode.Ceiling;
    [SerializeField] private float detectHalfWidth = 1.6f;
    [SerializeField] private float detectDistance = 6.5f;
    [SerializeField] private float dropGravityScale = 3.0f;
    [SerializeField] private float wallLungeSpeed = 7.5f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Latch Settings")]
    [SerializeField] private Vector3 headTopOffset = new Vector3(0f, 0.35f, 0f);
    [SerializeField] private int latchDamage = 1;
    [SerializeField, Range(0.2f, 1f)] private float slowSpeedMultiplier = 0.6f;
    [SerializeField] private int pressesToEscape = 3;
    [SerializeField] private float autoEscapeDuration = 4.0f;

    [Header("Smoke Vision Overlay")]
    [SerializeField] private AcidSmokeOverlayController smokeOverlay;
    [SerializeField] private float smokeFadeIn = 0.25f;
    [SerializeField] private float smokeFadeOut = 0.6f;

    private Rigidbody2D rb;
    private CircleCollider2D col;
    private SpriteRenderer spriteRenderer;
    private Animator animator;

    private Transform playerTransform;
    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private float savedMoveSpeed;
    private bool modifiedMoveSpeed;

    private OozeState state = OozeState.Clinging;
    private int escapePressCount;
    private float latchedTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<CircleCollider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();

        if (groundLayer.value == 0)
        {
            groundLayer = LayerMask.GetMask("ground", "Ground");
        }

        if (smokeOverlay == null)
        {
            smokeOverlay = FindFirstObjectByType<AcidSmokeOverlayController>();
        }

        ApplyMountRotation();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        col.isTrigger = true;
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
            playerMovement = playerObj.GetComponent<PlayerMovement>();
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDied -= HandlePlayerDied;
        }
        RestorePlayerMovement();
    }

    private void ApplyMountRotation()
    {
        switch (mountMode)
        {
            case MountMode.Ceiling:
                transform.localRotation = Quaternion.identity;
                break;
            case MountMode.LeftWall:
                transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                break;
            case MountMode.RightWall:
                transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                break;
        }
    }

    private void Update()
    {
        if (state == OozeState.Clinging)
        {
            CheckDetection();
        }
        else if (state == OozeState.LatchedOnHead)
        {
            UpdateLatched();
        }
    }

    private void CheckDetection()
    {
        if (playerTransform == null || (playerHealth != null && playerHealth.IsDead))
        {
            return;
        }

        Vector2 delta = playerTransform.position - transform.position;
        bool detected = false;

        switch (mountMode)
        {
            case MountMode.Ceiling:
                detected = Mathf.Abs(delta.x) <= detectHalfWidth && delta.y <= 0.2f && delta.y >= -detectDistance;
                break;
            case MountMode.LeftWall:
                detected = delta.x >= -0.2f && delta.x <= detectDistance && Mathf.Abs(delta.y) <= detectHalfWidth;
                break;
            case MountMode.RightWall:
                detected = delta.x <= 0.2f && delta.x >= -detectDistance && Mathf.Abs(delta.y) <= detectHalfWidth;
                break;
        }

        if (detected)
        {
            BeginDropOrLunge();
        }
    }

    private void BeginDropOrLunge()
    {
        state = OozeState.Dropping;
        animator.SetTrigger(DropTriggerHash);

        rb.bodyType = RigidbodyType2D.Dynamic;
        if (mountMode == MountMode.Ceiling)
        {
            rb.gravityScale = dropGravityScale;
            rb.linearVelocity = new Vector2(0f, -2.5f);
        }
        else
        {
            rb.gravityScale = 0.6f;
            Vector2 dir = ((Vector2)playerTransform.position - rb.position).normalized;
            rb.linearVelocity = dir * wallLungeSpeed;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (state != OozeState.Dropping && state != OozeState.Clinging)
        {
            return;
        }

        if (other.CompareTag("Player"))
        {
            if (playerHealth == null) playerHealth = other.GetComponent<PlayerHealth>();
            if (playerHealth != null && playerHealth.IsDead) return;

            LatchOntoPlayer(other.transform);
            return;
        }

        if (state == OozeState.Dropping && (((1 << other.gameObject.layer) & groundLayer.value) != 0))
        {
            Destroy(gameObject);
        }
    }

    private void LatchOntoPlayer(Transform targetPlayer)
    {
        state = OozeState.LatchedOnHead;
        escapePressCount = 0;
        latchedTimer = 0f;

        col.enabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;

        transform.SetParent(targetPlayer, false);
        transform.localPosition = headTopOffset;
        transform.localRotation = Quaternion.identity;

        // Render dome cleanly in front of Player's head/face
        if (targetPlayer.TryGetComponent<SpriteRenderer>(out var playerSr))
        {
            spriteRenderer.sortingLayerID = playerSr.sortingLayerID;
            spriteRenderer.sortingOrder = playerSr.sortingOrder + 2;
        }

        // Player's localScale.x already mirrors child sprite when Player flips
        spriteRenderer.flipX = false;

        animator.ResetTrigger(DropTriggerHash);
        animator.SetTrigger(LatchTriggerHash);

        if (playerMovement == null) playerMovement = targetPlayer.GetComponent<PlayerMovement>();
        if (playerMovement != null && !modifiedMoveSpeed)
        {
            savedMoveSpeed = playerMovement.moveSpeed;
            playerMovement.moveSpeed = savedMoveSpeed * slowSpeedMultiplier;
            modifiedMoveSpeed = true;
        }

        if (playerHealth != null)
        {
            playerHealth.OnDied -= HandlePlayerDied;
            playerHealth.OnDied += HandlePlayerDied;
            if (!playerHealth.IsDead)
            {
                playerHealth.TakeDamage(latchDamage);
            }
        }

        if (state == OozeState.LatchedOnHead && smokeOverlay != null)
        {
            smokeOverlay.ShowSmoke(smokeFadeIn);
        }
    }

    private void UpdateLatched()
    {
        if (playerHealth != null && playerHealth.IsDead)
        {
            HandlePlayerDied();
            return;
        }

        latchedTimer += Time.deltaTime;
        if (latchedTimer >= autoEscapeDuration)
        {
            ShakeOffAndDestroy();
            return;
        }

        if (WasShakeOffInputPressed())
        {
            escapePressCount++;
            if (escapePressCount >= pressesToEscape)
            {
                ShakeOffAndDestroy();
            }
        }
    }

    private bool WasShakeOffInputPressed()
    {
        bool pressed = false;
        if (Keyboard.current != null)
        {
            pressed =
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.wKey.wasPressedThisFrame ||
                Keyboard.current.upArrowKey.wasPressedThisFrame ||
                Keyboard.current.leftShiftKey.wasPressedThisFrame ||
                Keyboard.current.kKey.wasPressedThisFrame ||
                Keyboard.current.xKey.wasPressedThisFrame ||
                Keyboard.current.fKey.wasPressedThisFrame;
        }

        if (!pressed && Mouse.current != null)
        {
            pressed =
                Mouse.current.leftButton.wasPressedThisFrame ||
                Mouse.current.rightButton.wasPressedThisFrame;
        }

        return pressed;
    }

    private void ShakeOffAndDestroy()
    {
        if (state == OozeState.Escaping)
        {
            return;
        }

        state = OozeState.Escaping;
        RestorePlayerMovement();
        if (playerHealth != null)
        {
            playerHealth.OnDied -= HandlePlayerDied;
        }

        if (smokeOverlay != null)
        {
            smokeOverlay.HideSmoke(smokeFadeOut);
        }

        transform.SetParent(null, true);
        Destroy(gameObject);
    }

    private void HandlePlayerDied()
    {
        if (state == OozeState.Escaping)
        {
            return;
        }

        state = OozeState.Escaping;
        RestorePlayerMovement();
        if (playerHealth != null)
        {
            playerHealth.OnDied -= HandlePlayerDied;
        }

        if (smokeOverlay != null)
        {
            smokeOverlay.ResetImmediate();
        }

        transform.SetParent(null, true);
        Destroy(gameObject);
    }

    private void RestorePlayerMovement()
    {
        if (modifiedMoveSpeed && playerMovement != null)
        {
            playerMovement.moveSpeed = savedMoveSpeed;
            modifiedMoveSpeed = false;
        }
    }
}
