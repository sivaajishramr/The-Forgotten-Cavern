using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Speaking melee/magic enemy AI for MothSilkOracle.
/// Opens with a typewriter warning dialogue above her head, then enters combat (glide walk +
/// telegraphed crescent slash attacks with Animation Events), barks short lines mid-fight,
/// takes damage from Player melee and Magic Bolt, and speaks a final line before fading out.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator), typeof(AudioSource))]
public class MothSilkOracleAI : MonoBehaviour, IDamageable
{
    public enum OracleState
    {
        Idle,
        Speaking,
        Combat,
        Dead
    }

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int IsSpeakingHash = Animator.StringToHash("IsSpeaking");
    private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");

    [Header("Health & Combat")]
    [SerializeField] private int maxHealth = 6;
    [SerializeField] private float speakRadius = 6.5f;
    [SerializeField] private float moveSpeed = 2.0f;
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackCooldown = 1.7f;
    [SerializeField] private float hitFlashDuration = 0.08f;
    [SerializeField] private float deathFadeDuration = 0.8f;

    [Header("References")]
    [SerializeField] private GameObject attackHitbox;
    [SerializeField] private Transform speechBubbleCanvas;
    [SerializeField] private CanvasGroup speechBubbleGroup;
    [SerializeField] private TMP_Text speechBubbleText;

    [Header("Dialogue Lines")]
    [SerializeField] private DialogueLineData scene2Dialogue;
    [SerializeField] private string[] attackLines = new[]
    {
        "Turn back!"
    };
    [SerializeField] private string[] hurtLines = new[]
    {
        "A sharp thread...",
        "Stubborn soul."
    };
    [SerializeField] private string deathLine = "You won't listen...";

    [Header("Dialogue Timing & Audio")]
    [SerializeField] private float charDelay = 0.04f;
    [SerializeField] private float lineHoldDuration = 1.8f;
    [SerializeField] private float barkHoldDuration = 1.1f;
    [SerializeField] private float bubbleFadeDuration = 0.25f;
    [SerializeField] private AudioClip voiceBlipClip;
    [SerializeField] private AudioClip[] customVoiceClips;

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private AudioSource audioSource;
    private Transform playerTransform;
    private PlayerHealth playerHealth;

    private OracleState state = OracleState.Idle;
    private int currentHealth;
    private float facingDir = 1f;
    private float attackHitboxBaseX = 1.3f;
    private float attackCooldownTimer;
    private bool isAttacking;
    private bool hasSpokenWarning;
    private Color originalColor = Color.white;
    private Coroutine dialogueRoutine;
    private Coroutine flashRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.panStereo = 0f;
        originalColor = spriteRenderer.color;
        currentHealth = maxHealth;

        if (attackHitbox != null)
        {
            attackHitboxBaseX = Mathf.Abs(attackHitbox.transform.localPosition.x);
            attackHitbox.SetActive(false);
        }

        if (speechBubbleGroup != null)
        {
            speechBubbleGroup.alpha = 0f;
            speechBubbleGroup.blocksRaycasts = false;
            speechBubbleGroup.interactable = false;
        }
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (state == OracleState.Dead || playerTransform == null)
        {
            return;
        }

        // Keep speech bubble scale strictly positive so text never mirrors backwards
        if (speechBubbleCanvas != null)
        {
            Vector3 bs = speechBubbleCanvas.localScale;
            if (bs.x < 0f)
            {
                bs.x = Mathf.Abs(bs.x);
                speechBubbleCanvas.localScale = bs;
            }
        }

        if (state == OracleState.Idle)
        {
            FacePlayer();
            if (!hasSpokenWarning && Vector2.Distance(transform.position, playerTransform.position) <= speakRadius)
            {
                hasSpokenWarning = true;
                StartWarningDialogue();
            }
            return;
        }

        if (state == OracleState.Speaking)
        {
            FacePlayer();
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // Combat state
        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        if (isAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            animator.SetBool(IsWalkingHash, false);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        FacePlayer();

        float dx = playerTransform.position.x - transform.position.x;
        float dist = Mathf.Abs(dx);

        if (dist <= attackRange)
        {
            animator.SetBool(IsWalkingHash, false);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (attackCooldownTimer <= 0f)
            {
                isAttacking = true;
                attackCooldownTimer = attackCooldown;
                animator.ResetTrigger(AttackTriggerHash);
                animator.SetTrigger(AttackTriggerHash);

                if (dialogueRoutine == null && attackLines != null && attackLines.Length > 0 && Random.value < 0.45f)
                {
                    if (VoiceManager.Instance != null)
                    {
                        VoiceManager.Instance.PlayLine("S2_Oracle_Atk_01");
                    }
                    ShowQuickBark(attackLines[Random.Range(0, attackLines.Length)]);
                }
            }
        }
        else
        {
            animator.SetBool(IsWalkingHash, true);
            rb.linearVelocity = new Vector2(Mathf.Sign(dx) * moveSpeed, rb.linearVelocity.y);
        }
    }

    private void FacePlayer()
    {
        if (playerTransform == null) return;
        float dx = playerTransform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f)
        {
            facingDir = dx >= 0f ? 1f : -1f;
            // Sprite artwork faces RIGHT (+X) by default
            spriteRenderer.flipX = facingDir < 0f;

            if (attackHitbox != null)
            {
                Vector3 lp = attackHitbox.transform.localPosition;
                lp.x = attackHitboxBaseX * facingDir;
                attackHitbox.transform.localPosition = lp;
            }
        }
    }

    private void StartWarningDialogue()
    {
        state = OracleState.Speaking;
        animator.SetBool(IsWalkingHash, false);
        animator.SetBool(IsSpeakingHash, true);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
        dialogueRoutine = StartCoroutine(WarningRoutine());
    }

    private IEnumerator WarningRoutine()
    {
        if (scene2Dialogue != null && DialogueManager.Instance != null)
        {
            bool done = false;
            DialogueManager.Instance.PlaySequence(scene2Dialogue, lockPlayerInput: false, showUI: true, () => done = true);
            while (!done && state == OracleState.Speaking)
            {
                yield return null;
            }
        }
        else if (VoiceManager.Instance != null)
        {
            yield return VoiceManager.Instance.PlayAndWait("S2_Oracle_01", 0.15f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Sister_01", 0.25f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Oracle_02", 0.25f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Sister_02", 0.25f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Oracle_03", 0.25f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Sister_03", 0.25f);
            yield return VoiceManager.Instance.PlayAndWait("S2_Oracle_04", 0.25f);
        }

        animator.SetBool(IsSpeakingHash, false);
        if (state == OracleState.Speaking)
        {
            state = OracleState.Combat;
            attackCooldownTimer = 0.6f;
        }
        dialogueRoutine = null;
    }

    private void ShowQuickBark(string line)
    {
        if (dialogueRoutine != null || state == OracleState.Dead)
        {
            return;
        }
        dialogueRoutine = StartCoroutine(QuickBarkRoutine(line));
    }

    private IEnumerator QuickBarkRoutine(string line)
    {
        yield return TypeDialogueRoutine(line, barkHoldDuration);
        dialogueRoutine = null;
    }

    private IEnumerator TypeDialogueRoutine(string line, float holdDuration)
    {
        if (speechBubbleGroup == null || speechBubbleText == null)
        {
            yield break;
        }

        speechBubbleText.text = "";
        yield return FadeBubble(0f, 1f, bubbleFadeDuration);

        for (int i = 0; i < line.Length; i++)
        {
            speechBubbleText.text = line.Substring(0, i + 1);
            char c = line[i];
            if (voiceBlipClip != null && !char.IsWhiteSpace(c) && i % 2 == 0)
            {
                audioSource.pitch = Random.Range(0.92f, 1.12f);
                audioSource.PlayOneShot(voiceBlipClip, 0.35f);
            }
            yield return new WaitForSeconds(charDelay);
        }

        audioSource.pitch = 1f;
        yield return new WaitForSeconds(holdDuration);
        yield return FadeBubble(1f, 0f, bubbleFadeDuration);
    }

    private IEnumerator FadeBubble(float from, float to, float duration)
    {
        if (speechBubbleGroup == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            speechBubbleGroup.alpha = duration > 0f ? Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)) : to;
            yield return null;
        }
        speechBubbleGroup.alpha = to;
    }

    // -------------------------
    // ANIMATION EVENTS
    // -------------------------
    public void EnableAttackHitbox()
    {
        if (attackHitbox != null && state != OracleState.Dead)
        {
            attackHitbox.SetActive(true);
        }
    }

    public void DisableAttackHitbox()
    {
        if (attackHitbox != null)
        {
            attackHitbox.SetActive(false);
        }
    }

    public void OnAttackComplete()
    {
        if (attackHitbox != null)
        {
            attackHitbox.SetActive(false);
        }
        isAttacking = false;
    }

    // -------------------------
    // DAMAGE & DEATH
    // -------------------------
    public void TakeDamage(int amount)
    {
        if (state == OracleState.Dead || amount <= 0)
        {
            return;
        }

        currentHealth -= amount;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());

        if (currentHealth <= 0)
        {
            BeginDeath();
            return;
        }

        // If attacked during Idle/Speaking, snap straight into Combat
        if (state == OracleState.Idle || state == OracleState.Speaking)
        {
            if (dialogueRoutine != null)
            {
                StopCoroutine(dialogueRoutine);
                dialogueRoutine = null;
            }
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying)
            {
                DialogueManager.Instance.StopDialogue();
            }
            if (VoiceManager.Instance != null)
            {
                VoiceManager.Instance.StopVoice();
            }
            animator.SetBool(IsSpeakingHash, false);
            state = OracleState.Combat;
        }

        if (hurtLines != null && hurtLines.Length > 0 && Random.value < 0.5f)
        {
            ShowQuickBark(hurtLines[Random.Range(0, hurtLines.Length)]);
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = new Color(1f, 1f, 1f, 1f);
        MaterialPropertyBlock mpb = null;
        // Brief bright cyan-white tint flash
        spriteRenderer.color = new Color(0.85f, 1f, 1f, 1f);
        yield return new WaitForSeconds(hitFlashDuration);
        if (state != OracleState.Dead)
        {
            spriteRenderer.color = originalColor;
        }
        flashRoutine = null;
        _ = mpb;
    }

    private void BeginDeath()
    {
        state = OracleState.Dead;
        isAttacking = false;
        DisableAttackHitbox();

        if (bodyCollider != null) bodyCollider.enabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;

        animator.SetBool(IsWalkingHash, false);
        animator.SetBool(IsSpeakingHash, false);

        if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying)
        {
            DialogueManager.Instance.StopDialogue();
        }
        if (VoiceManager.Instance != null)
        {
            VoiceManager.Instance.StopVoice();
            VoiceManager.Instance.PlayLine("S2_Oracle_Death_01");
        }
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        if (speechBubbleGroup != null && speechBubbleText != null && !string.IsNullOrEmpty(deathLine))
        {
            yield return TypeDialogueRoutine(deathLine, 1.0f);
        }

        float elapsed = 0f;
        Color startColor = spriteRenderer.color;
        while (elapsed < deathFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / deathFadeDuration);
            spriteRenderer.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, t));
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.85f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, speakRadius);
        Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
