using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Manages player health, brief invulnerability flashing, camera shake on hit/death,
/// velocity-clamped knockback in FixedUpdate, full death-to-fade-to-respawn sequence,
/// checkpoint respawning, and UI notifications.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private int maxHealth = 4;
    [SerializeField] private float invulnerabilityDuration = 1.2f;

    [Header("Feedback & Physics Safety")]
    [SerializeField] private float hitShakeDuration = 0.08f;
    [SerializeField] private float hitShakeMagnitude = 0.15f;
    [SerializeField] private Vector2 knockbackVelocity = new Vector2(4f, 6f);
    [SerializeField] private float maxFallSpeed = 22f;
    [SerializeField] private float maxHorizontalSpeed = 20f;

    [Header("Death & Respawn Sequence")]
    [SerializeField] private Image deathFadeOverlay;
    [SerializeField] private float deathShakeDuration = 0.30f;
    [SerializeField] private float deathShakeMagnitude = 0.30f;
    [SerializeField] private float postShakeHold = 0.15f;
    [SerializeField] private float fadeOutDuration = 0.45f;
    [SerializeField] private float blackHoldDuration = 0.25f;
    [SerializeField] private float fadeInDuration = 0.45f;

    [Header("Events")]
    public UnityEvent<int, int> OnHealthChanged;
    public event System.Action OnDied;
    public event System.Action OnRespawned;

    private int currentHealth;
    private Vector3 respawnPoint;
    private Vector3 initialScale;
    private bool isDead;
    private bool isInvulnerable;
    private bool externalInvulnerable;
    private bool pendingKnockback;
    private float pendingKnockbackDir;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private RigidbodyType2D originalBodyType = RigidbodyType2D.Dynamic;
    private float originalGravityScale = 2f;
    private Animator animator;
    private PlayerMovement playerMovement;
    private PlayerDash playerDash;
    private PlayerGrapple playerGrapple;
    private PlayerAttack playerAttack;
    private CameraFollow cameraFollow;
    private Color originalColor = Color.white;
    private Coroutine flashCoroutine;
    private Coroutine deathCoroutine;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;
    public Vector3 ActiveCheckpointPosition => respawnPoint;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        playerMovement = GetComponent<PlayerMovement>();
        playerDash = GetComponent<PlayerDash>();
        playerGrapple = GetComponent<PlayerGrapple>();
        playerAttack = GetComponent<PlayerAttack>();

        if (rb != null)
        {
            originalBodyType = rb.bodyType;
            originalGravityScale = rb.gravityScale;
        }

        if (Camera.main != null)
        {
            cameraFollow = Camera.main.GetComponent<CameraFollow>();
        }

        if (deathFadeOverlay == null)
        {
            GameObject overlayObj = GameObject.Find("DeathFadeOverlay");
            if (overlayObj != null)
            {
                deathFadeOverlay = overlayObj.GetComponent<Image>();
            }
        }

        if (deathFadeOverlay != null)
        {
            SetFadeAlpha(0f);
            deathFadeOverlay.raycastTarget = false;
        }

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        initialScale = transform.localScale;
        currentHealth = maxHealth;
        respawnPoint = transform.position;
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void FixedUpdate()
    {
        if (rb == null || isDead)
        {
            return;
        }

        if (pendingKnockback)
        {
            pendingKnockback = false;
            rb.linearVelocity = new Vector2(
                pendingKnockbackDir * knockbackVelocity.x,
                knockbackVelocity.y
            );
        }

        // Clamp maximum fall and horizontal velocity to prevent tunneling through thin tiles
        Vector2 vel = rb.linearVelocity;
        vel.x = Mathf.Clamp(vel.x, -maxHorizontalSpeed, maxHorizontalSpeed);
        vel.y = Mathf.Clamp(vel.y, -maxFallSpeed, 26f);
        rb.linearVelocity = vel;
    }

    public void SetExternalInvulnerability(bool active)
    {
        externalInvulnerable = active;
    }

    /// <summary>
    /// Applies damage if not invulnerable, triggers a 0.08s camera shake,
    /// queues velocity-based knockback, or respawns at the checkpoint when health reaches 0.
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (isDead || isInvulnerable || externalInvulnerable || amount <= 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            TriggerDeathSequence();
            return;
        }

        if (cameraFollow != null)
        {
            cameraFollow.Shake(hitShakeDuration, hitShakeMagnitude);
        }

        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;
        pendingKnockbackDir = -facingDir;
        pendingKnockback = true;

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(InvulnerabilityFlashRoutine());
    }

    /// <summary>
    /// Restores health up to <see cref="maxHealth"/> and notifies listeners.
    /// </summary>
    public void Heal(int amount)
    {
        if (amount <= 0 || currentHealth >= maxHealth)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>
    /// Updates the position where the player will respawn when health reaches zero.
    /// </summary>
    public void SetCheckpoint(Vector3 pos)
    {
        respawnPoint = pos;
    }

    /// <summary>
    /// Respawns the player immediately at the last activated checkpoint and restores full health.
    /// </summary>
    public void RespawnAtCheckpoint()
    {
        if (deathCoroutine != null)
        {
            StopCoroutine(deathCoroutine);
            deathCoroutine = null;
        }

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        isInvulnerable = false;
        pendingKnockback = false;
        isDead = false;

        RestorePlayerStateAtCheckpoint();
        SetFadeAlpha(0f);
        SetPlayerInputEnabled(true);
        OnRespawned?.Invoke();
    }

    /// <summary>
    /// Triggers the full instant-death sequence (shake -> fade out -> checkpoint respawn -> fade in).
    /// Safe to call from instant-kill hazards; ignored while already dead.
    /// </summary>
    public void TriggerDeathSequence()
    {
        if (isDead)
        {
            return;
        }

        currentHealth = 0;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (deathCoroutine != null)
        {
            StopCoroutine(deathCoroutine);
        }

        deathCoroutine = StartCoroutine(DeathSequenceRoutine());
    }

    private IEnumerator DeathSequenceRoutine()
    {
        isDead = true;
        isInvulnerable = false;
        pendingKnockback = false;

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        // Disable movement, jump, dash, and attack input
        SetPlayerInputEnabled(false);

        // Freeze velocity/gravity so player does not keep falling/sliding during death feedback
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        OnDied?.Invoke();

        // Punchy death camera shake
        if (cameraFollow != null)
        {
            cameraFollow.Shake(deathShakeDuration, deathShakeMagnitude);
        }

        // Brief hold (overlaps tail end of camera shake) before fading to black
        if (postShakeHold > 0f)
        {
            yield return new WaitForSecondsRealtime(postShakeHold);
        }

        // Smooth fade out to pure black using unscaled time
        yield return FadeOverlayRoutine(0f, 1f, fadeOutDuration);

        // Hold fully black while resetting player, hearts, physics, and animation
        RestorePlayerStateAtCheckpoint();

        if (blackHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(blackHoldDuration);
        }

        // Smooth fade back in from black
        yield return FadeOverlayRoutine(1f, 0f, fadeInDuration);

        SetPlayerInputEnabled(true);
        isDead = false;
        deathCoroutine = null;
        OnRespawned?.Invoke();
    }

    private void RestorePlayerStateAtCheckpoint()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.color = originalColor;
        }

        transform.localScale = new Vector3(Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);

        if (rb != null)
        {
            rb.position = respawnPoint;
            rb.bodyType = originalBodyType;
            rb.gravityScale = originalGravityScale;
            rb.linearVelocity = Vector2.zero;
        }

        transform.position = respawnPoint;

        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }

        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void SetPlayerInputEnabled(bool enabledState)
    {
        if (playerMovement != null) playerMovement.enabled = enabledState;
        if (playerDash != null) playerDash.enabled = enabledState;
        if (playerGrapple != null) playerGrapple.enabled = enabledState;
        if (playerAttack != null) playerAttack.enabled = enabledState;
    }

    private IEnumerator FadeOverlayRoutine(float fromAlpha, float toAlpha, float duration)
    {
        if (deathFadeOverlay == null)
        {
            yield break;
        }

        SetFadeAlpha(fromAlpha);

        if (duration <= 0f)
        {
            SetFadeAlpha(toAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetFadeAlpha(Mathf.Lerp(fromAlpha, toAlpha, t));
            yield return null;
        }

        SetFadeAlpha(toAlpha);
    }

    private void SetFadeAlpha(float alpha)
    {
        if (deathFadeOverlay == null)
        {
            return;
        }

        Color c = Color.black;
        c.a = Mathf.Clamp01(alpha);
        deathFadeOverlay.color = c;
    }

    private IEnumerator InvulnerabilityFlashRoutine()
    {
        isInvulnerable = true;
        float elapsed = 0f;
        const float flashInterval = 0.1f;
        bool dimmed = false;

        while (elapsed < invulnerabilityDuration)
        {
            if (spriteRenderer != null)
            {
                dimmed = !dimmed;
                spriteRenderer.color = dimmed
                    ? new Color(originalColor.r, originalColor.g, originalColor.b, 0.35f)
                    : originalColor;
            }

            yield return new WaitForSeconds(flashInterval);
            elapsed += flashInterval;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        isInvulnerable = false;
        flashCoroutine = null;
    }
}
