using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Manages player health, brief invulnerability flashing, 0.08s camera shake on hit,
/// velocity-clamped knockback in FixedUpdate, checkpoint respawning, and UI notifications.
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

    [Header("Events")]
    public UnityEvent<int, int> OnHealthChanged;

    private int currentHealth;
    private Vector3 respawnPoint;
    private bool isInvulnerable;
    private bool externalInvulnerable;
    private bool pendingKnockback;
    private float pendingKnockbackDir;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private CameraFollow cameraFollow;
    private Color originalColor = Color.white;
    private Coroutine flashCoroutine;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();

        if (Camera.main != null)
        {
            cameraFollow = Camera.main.GetComponent<CameraFollow>();
        }

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        currentHealth = maxHealth;
        respawnPoint = transform.position;
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void FixedUpdate()
    {
        if (rb == null)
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
        if (isInvulnerable || externalInvulnerable || amount <= 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (cameraFollow != null)
        {
            cameraFollow.Shake(hitShakeDuration, hitShakeMagnitude);
        }

        if (currentHealth <= 0)
        {
            RespawnAtCheckpoint();
            return;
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
    /// Respawns the player at the last activated checkpoint and restores full health.
    /// </summary>
    public void RespawnAtCheckpoint()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        isInvulnerable = false;
        pendingKnockback = false;

        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = respawnPoint;
        }
        else
        {
            transform.position = respawnPoint;
        }

        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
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
