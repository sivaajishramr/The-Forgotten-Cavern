using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Manages the Blue Witch's unlockable Ancestral Dash ability, wall-safe CapsuleCast checks
/// in FixedUpdate, temporary gravity disable, dash invulnerability, and ghostly cyan afterimages.
/// </summary>
public class PlayerDash : MonoBehaviour
{
    [Header("Unlock & Dash Settings")]
    [SerializeField] private bool isUnlocked = false;
    [SerializeField] private float dashSpeed = 18f;
    [SerializeField] private float dashDuration = 0.18f;
    [SerializeField] private float dashCooldown = 1.2f;
    [SerializeField] private float manaCost = 15f;

    [Header("Collision Safety")]
    [SerializeField] private LayerMask wallGroundLayer;
    [SerializeField] private float wallCheckSkin = 0.06f;

    [Header("Afterimage Settings")]
    [SerializeField] private int afterimageCount = 5;
    [SerializeField] private float afterimageFadeDuration = 0.25f;
    [SerializeField] private Color afterimageColor = new Color(0.173f, 0.910f, 0.961f, 0.65f);

    [Header("Events")]
    public UnityEvent<float> OnDashCooldownChanged;
    public UnityEvent<bool> OnDashUnlocked;

    private Rigidbody2D rb;
    private CapsuleCollider2D capsuleCol;
    private SpriteRenderer spriteRenderer;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private PlayerAttack playerAttack;

    private bool isDashing;
    private bool stopDashRequested;
    private float dashDirection = 1f;
    private float cooldownRemaining;

    public bool IsUnlocked => isUnlocked;
    public bool IsDashing => isDashing;
    public float CooldownProgress => dashCooldown > 0f ? 1f - Mathf.Clamp01(cooldownRemaining / dashCooldown) : 1f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        capsuleCol = GetComponent<CapsuleCollider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealth>();
        playerAttack = GetComponent<PlayerAttack>();

        if (wallGroundLayer.value == 0)
        {
            int groundMask = LayerMask.GetMask("ground");
            wallGroundLayer = groundMask != 0 ? groundMask : LayerMask.GetMask("Default");
        }
    }

    private void Start()
    {
        OnDashUnlocked?.Invoke(isUnlocked);
        OnDashCooldownChanged?.Invoke(CooldownProgress);
    }

    private void Update()
    {
        if (cooldownRemaining > 0f)
        {
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            OnDashCooldownChanged?.Invoke(CooldownProgress);
        }

        if (!isUnlocked || isDashing || cooldownRemaining > 0f)
        {
            return;
        }

        if (IsDashPressed() && (playerAttack == null || playerAttack.TrySpendMana(manaCost)))
        {
            StartCoroutine(DashRoutine());
        }
    }

    private void FixedUpdate()
    {
        if (!isDashing || rb == null)
        {
            return;
        }

        if (IsWallAhead(dashDirection, dashSpeed * Time.fixedDeltaTime + wallCheckSkin))
        {
            rb.linearVelocity = Vector2.zero;
            stopDashRequested = true;
            return;
        }

        rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
    }

    /// <summary>
    /// Unlocks Ancestral Dash and notifies HUD listeners.
    /// </summary>
    public void UnlockDash()
    {
        if (isUnlocked)
        {
            return;
        }

        isUnlocked = true;
        cooldownRemaining = 0f;
        OnDashUnlocked?.Invoke(true);
        OnDashCooldownChanged?.Invoke(1f);
    }

    private bool IsWallAhead(float dir, float distance)
    {
        Vector2 direction = new Vector2(dir, 0f);

        if (capsuleCol != null)
        {
            Vector2 center = (Vector2)transform.position + Vector2.Scale(capsuleCol.offset, transform.lossyScale);
            Vector2 size = new Vector2(
                Mathf.Abs(capsuleCol.size.x * transform.lossyScale.x),
                Mathf.Max(0.1f, Mathf.Abs(capsuleCol.size.y * transform.lossyScale.y) - 0.12f)
            );
            RaycastHit2D hit = Physics2D.CapsuleCast(center, size, capsuleCol.direction, 0f, direction, distance, wallGroundLayer);
            return hit.collider != null && !hit.collider.isTrigger;
        }

        RaycastHit2D boxHit = Physics2D.BoxCast(transform.position, new Vector2(0.4f, 1.0f), 0f, direction, distance, wallGroundLayer);
        return boxHit.collider != null && !boxHit.collider.isTrigger;
    }

    private IEnumerator DashRoutine()
    {
        dashDirection = transform.localScale.x >= 0f ? 1f : -1f;

        // Abort immediately if already pressed flush against a wall
        if (IsWallAhead(dashDirection, wallCheckSkin))
        {
            yield break;
        }

        isDashing = true;
        stopDashRequested = false;
        cooldownRemaining = dashCooldown;
        OnDashCooldownChanged?.Invoke(0f);

        float originalGravity = rb != null ? rb.gravityScale : 2f;

        if (playerMovement != null)
        {
            playerMovement.enabled = false;
        }

        if (playerHealth != null)
        {
            playerHealth.SetExternalInvulnerability(true);
        }

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
        }

        float interval = dashDuration / Mathf.Max(1, afterimageCount);
        for (int i = 0; i < afterimageCount; i++)
        {
            if (stopDashRequested)
            {
                break;
            }

            SpawnAfterimage();
            yield return new WaitForSeconds(interval);
        }

        if (rb != null)
        {
            rb.gravityScale = originalGravity;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        if (playerHealth != null)
        {
            playerHealth.SetExternalInvulnerability(false);
        }

        if (playerMovement != null)
        {
            playerMovement.enabled = true;
        }

        isDashing = false;
        stopDashRequested = false;
    }

    private void SpawnAfterimage()
    {
        if (spriteRenderer == null || spriteRenderer.sprite == null)
        {
            return;
        }

        var ghostGo = new GameObject("DashAfterimage");
        ghostGo.transform.position = transform.position;
        ghostGo.transform.localScale = transform.localScale;

        var ghostSr = ghostGo.AddComponent<SpriteRenderer>();
        ghostSr.sprite = spriteRenderer.sprite;
        ghostSr.color = afterimageColor;
        ghostSr.sortingLayerID = spriteRenderer.sortingLayerID;
        ghostSr.sortingOrder = spriteRenderer.sortingOrder - 1;

        StartCoroutine(FadeAfterimageRoutine(ghostGo, ghostSr));
    }

    private IEnumerator FadeAfterimageRoutine(GameObject ghostGo, SpriteRenderer ghostSr)
    {
        float elapsed = 0f;
        Color startColor = ghostSr.color;

        while (elapsed < afterimageFadeDuration && ghostSr != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / afterimageFadeDuration);
            ghostSr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, t));
            yield return null;
        }

        if (ghostGo != null)
        {
            Destroy(ghostGo);
        }
    }

    private bool IsDashPressed()
    {
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            return true;
        }

        if (Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.wasPressedThisFrame ||
             Keyboard.current.kKey.wasPressedThisFrame ||
             Keyboard.current.xKey.wasPressedThisFrame))
        {
            return true;
        }

        try
        {
            if (Input.GetMouseButtonDown(1) ||
                Input.GetKeyDown(KeyCode.LeftShift) ||
                Input.GetKeyDown(KeyCode.K) ||
                Input.GetKeyDown(KeyCode.X))
            {
                return true;
            }
        }
        catch
        {
            // Legacy Input disabled
        }

        return false;
    }
}
