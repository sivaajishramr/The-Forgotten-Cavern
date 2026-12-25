using UnityEngine;

/// <summary>
/// Horizontal ground shockwave crest spawned by FungalOverlord's Club Slam.
/// Pops up cleanly, travels along the arena floor, deals 1 damage + knockback once,
/// and fades/shrinks out at max lifetime or when hitting a wall.
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class FO_ShockwaveWave : MonoBehaviour
{
    [Header("Wave Settings")]
    public float moveDirection = 1f;
    public float moveSpeed = 7.5f;
    public float lifetime = 1.1f;
    public float popDuration = 0.08f;
    public float fadeDuration = 0.22f;
    public int damage = 1;
    public float knockbackForce = 7f;
    public LayerMask wallLayers;

    private SpriteRenderer spriteRenderer;
    private BoxCollider2D triggerCollider;
    private float elapsed;
    private bool hasHitPlayer;
    private bool isFading;
    private Color baseColor = Color.white;
    private Vector3 targetScale = Vector3.one;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        triggerCollider = GetComponent<BoxCollider2D>();
        triggerCollider.isTrigger = true;
        baseColor = spriteRenderer.color;
        targetScale = transform.localScale;
    }

    public void Initialize(float direction, float customSpeed = -1f)
    {
        moveDirection = direction >= 0f ? 1f : -1f;
        if (customSpeed > 0f)
        {
            moveSpeed = customSpeed;
        }

        if (spriteRenderer != null)
        {
            // FO_ShockwaveCrest artwork faces RIGHT (+X) by default.
            spriteRenderer.flipX = moveDirection < 0f;
        }

        elapsed = 0f;
        hasHitPlayer = false;
        isFading = false;
        transform.localScale = new Vector3(targetScale.x, targetScale.y * 0.3f, targetScale.z);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;

        // Pop-up scale Y: 0.3 -> 1.0 over popDuration
        if (elapsed < popDuration)
        {
            float t = Mathf.Clamp01(elapsed / popDuration);
            float yScale = Mathf.Lerp(0.3f, 1.0f, t);
            transform.localScale = new Vector3(targetScale.x, targetScale.y * yScale, targetScale.z);
        }
        else if (!isFading)
        {
            transform.localScale = targetScale;
        }

        // Move horizontally along the floor
        if (!isFading)
        {
            float step = moveSpeed * dt;
            // Check for solid wall ahead before moving through it
            if (wallLayers != 0)
            {
                Vector2 rayOrigin = (Vector2)transform.position + new Vector2(0f, 0.8f);
                RaycastHit2D wallHit = Physics2D.Raycast(rayOrigin, new Vector2(moveDirection, 0f), step + 0.35f, wallLayers);
                if (wallHit.collider != null && !wallHit.collider.isTrigger)
                {
                    StartFade();
                }
            }

            transform.position += new Vector3(moveDirection * step, 0f, 0f);
        }

        if (!isFading && elapsed >= lifetime - fadeDuration)
        {
            StartFade();
        }

        if (isFading)
        {
            float fadeElapsed = elapsed - (lifetime - fadeDuration);
            float t = Mathf.Clamp01(fadeElapsed / Mathf.Max(0.01f, fadeDuration));
            if (spriteRenderer != null)
            {
                spriteRenderer.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);
            }
            transform.localScale = new Vector3(targetScale.x * (1f - t * 0.25f), targetScale.y * (1f - t * 0.7f), targetScale.z);

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }

    private void StartFade()
    {
        if (isFading) return;
        isFading = true;
        if (triggerCollider != null) triggerCollider.enabled = false;
        elapsed = Mathf.Max(elapsed, lifetime - fadeDuration);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHitPlayer || isFading || !other.CompareTag("Player"))
        {
            return;
        }

        hasHitPlayer = true;
        if (other.TryGetComponent<PlayerHealth>(out var playerHealth))
        {
            playerHealth.TakeDamage(damage);
        }

        if (other.TryGetComponent<Rigidbody2D>(out var playerRb))
        {
            playerRb.linearVelocity = new Vector2(moveDirection * knockbackForce, Mathf.Max(playerRb.linearVelocity.y, 4.5f));
        }
    }
}
