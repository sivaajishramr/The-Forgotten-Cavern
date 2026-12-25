using System.Collections;
using UnityEngine;

/// <summary>
/// Disguised mushroom mimic trap that triggers a 6-frame swinging ambush animation,
/// hides/disables the player at Frame 3/4 with a cyan spore burst, respawns the player
/// at the active checkpoint, and resets back to Idle (Frame 0).
/// </summary>
[RequireComponent(typeof(Animator), typeof(Collider2D))]
public class MimicShroomTrap : MonoBehaviour
{
    private static readonly int TriggerAmbushHash = Animator.StringToHash("TriggerAmbush");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");

    [Header("VFX")]
    [SerializeField] private ParticleSystem sporeParticles;
    [SerializeField] private ParticleSystem smokeFX;

    [Header("Timing")]
    [SerializeField] private float eatDelay = 0.35f;
    [SerializeField] private float hitFlashDuration = 0.08f;
    [SerializeField] private float respawnWait = 0.35f;
    [SerializeField] private float rearmCooldown = 0.25f;

    [Header("Fallback")]
    [SerializeField] private string defaultCheckpointName = "Checkpoint_0";

    private Animator animator;
    private bool isTriggered;

    private void Awake()
    {
        animator = GetComponent<Animator>();

        Collider2D col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isTriggered || !other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<PlayerHealth>(out var playerHealth) && playerHealth.IsDead)
        {
            return;
        }

        if (smokeFX != null)
        {
            smokeFX.Play();
        }

        StartCoroutine(AmbushRoutine(other.gameObject));
    }

    private IEnumerator AmbushRoutine(GameObject player)
    {
        isTriggered = true;

        animator.ResetTrigger(TriggerAmbushHash);
        animator.SetTrigger(TriggerAmbushHash);

        var movement = player.GetComponent<PlayerMovement>();
        var dash = player.GetComponent<PlayerDash>();
        var grapple = player.GetComponent<PlayerGrapple>();
        var attack = player.GetComponent<PlayerAttack>();
        var rb = player.GetComponent<Rigidbody2D>();
        var playerSprite = player.GetComponent<SpriteRenderer>();
        var playerHealth = player.GetComponent<PlayerHealth>();
        var playerAnimator = player.GetComponent<Animator>();

        // Wait until Frame 3/4 (~0.35s) when the maw lunges forward
        if (eatDelay > 0f)
        {
            yield return new WaitForSeconds(eatDelay);
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            animator.ResetTrigger(TriggerAmbushHash);
            animator.Play(IdleStateHash, 0, 0f);
            isTriggered = false;
            yield break;
        }

        // Brief crisp flash on the player sprite right before hiding
        if (playerSprite != null && hitFlashDuration > 0f)
        {
            Color prevColor = playerSprite.color;
            playerSprite.color = Color.white;
            yield return new WaitForSecondsRealtime(hitFlashDuration);
            playerSprite.color = prevColor;
        }

        if (movement != null) movement.enabled = false;
        if (dash != null) dash.enabled = false;
        if (grapple != null) grapple.enabled = false;
        if (attack != null) attack.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (playerAnimator != null) playerAnimator.SetFloat("Speed", 0f);
        if (playerSprite != null) playerSprite.enabled = false;

        if (sporeParticles != null)
        {
            sporeParticles.Play();
        }

        // Brief pause while Chomp finishes, then run shared Death -> Shake -> Fade -> Respawn -> Fade In
        if (respawnWait > 0f)
        {
            yield return new WaitForSeconds(respawnWait);
        }

        if (playerHealth != null)
        {
            playerHealth.TriggerDeathSequence();
            while (playerHealth.IsDead)
            {
                yield return null;
            }
        }
        else
        {
            RespawnPlayer(player, null, rb);
            if (playerSprite != null) playerSprite.enabled = true;
            if (movement != null) movement.enabled = true;
            if (dash != null) dash.enabled = true;
            if (grapple != null) grapple.enabled = true;
            if (attack != null) attack.enabled = true;
        }

        // Reset trap back to Disguised state (Frame 0) after short cooldown
        animator.ResetTrigger(TriggerAmbushHash);
        animator.Play(IdleStateHash, 0, 0f);

        if (rearmCooldown > 0f)
        {
            yield return new WaitForSeconds(rearmCooldown);
        }

        isTriggered = false;
    }

    private void RespawnPlayer(GameObject player, PlayerHealth playerHealth, Rigidbody2D rb)
    {
        if (playerHealth != null)
        {
            playerHealth.RespawnAtCheckpoint();
            return;
        }

        GameObject fallback = GameObject.Find(defaultCheckpointName);
        Vector3 targetPos = fallback != null ? fallback.transform.position : Vector3.zero;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = targetPos;
        }
        else
        {
            player.transform.position = targetPos;
        }
    }
}
