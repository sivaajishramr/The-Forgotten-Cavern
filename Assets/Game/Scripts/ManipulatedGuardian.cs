using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls the ManipulatedGuardian (Root-Woven Keeper) multi-stage encounter:
/// ZoneA warning & attack lock, ZoneB pleading & URP blur/muffle, stone flashback,
/// transformation into a 100 HP chasing & telegraphed combat encounter, and Tamil-ready subtitle/audio slots.
/// </summary>
public class ManipulatedGuardian : MonoBehaviour, IDamageable
{
    public enum EncounterPhase
    {
        Idle,
        Warning,
        Pleading,
        Flashback,
        Transforming,
        Chasing,
        Defeated
    }

    [Header("Combat & Movement")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float attackRange = 2.2f;
    [SerializeField] private float stopDistance = 1.6f;
    [SerializeField] private float attackCooldown = 1.5f;
    [SerializeField] private float transformDuration = 0.50f;
    [SerializeField] private float hitFlashDuration = 0.08f;
    [SerializeField] private float knockbackResistance = 0.85f;
    [SerializeField] private Color hitFlashColor = new Color(0.6f, 0.95f, 1f, 1f);

    [Header("Walk Bob")]
    [SerializeField] private float walkBobFrequency = 8f;
    [SerializeField] private float walkBobAmplitude = 0.04f;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visualTransform;
    [SerializeField] private Collider2D combatHitbox;
    [SerializeField] private GameObject attackHitboxObject;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerAttack playerAttack;

    [Header("Audio")]
    [SerializeField] private AudioSource voiceAudioSource;
    [SerializeField] private AudioLowPassFilter lowPassFilter;
    [SerializeField] private AudioSource ambientMusicSource;
    [SerializeField] private float muffledCutoff = 500f;
    [SerializeField] private float clearCutoff = 22000f;
    [SerializeField, Range(0f, 1f)] private float ambientSilenceMultiplier = 0.08f;

    [Header("Voice Clips (Tamil .wav slots)")]
    [SerializeField] private AudioClip warningVoiceClip;
    [SerializeField] private AudioClip playerReplyClip;
    [SerializeField] private AudioClip pleadVoiceClip;
    [SerializeField] private AudioClip flashbackVoiceClip;
    [SerializeField] private AudioClip attackRoarClip;
    [SerializeField] private AudioClip defeatVoiceClip;

    [Header("Subtitle Placeholders")]
    [SerializeField] private CanvasGroup subtitleCanvasGroup;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private string warningSubtitle = "\"Hey stop, what are you doing here? Go back, it's dangerous.\"";
    [SerializeField] private string playerReplySubtitle = "\"I know how dangerous it is.\"";
    [SerializeField] private string pleadSubtitle = "\"Listen to me! Listen to me!\"";
    [SerializeField] private string flashbackSubtitle = "\"They manipulate you.\"";

    [Header("URP Volume")]
    [SerializeField] private Volume effectVolume;
    [SerializeField] private float pleadVignetteIntensity = 0.55f;
    [SerializeField] private Color normalVignetteColor = Color.black;
    [SerializeField] private Color flashbackCyanTint = new Color(0.18f, 0.78f, 0.88f, 1f);

    private static readonly int InPleadHash = Animator.StringToHash("InPlead");
    private static readonly int TransformHash = Animator.StringToHash("Transform");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");

    private EncounterPhase phase = EncounterPhase.Idle;
    private int currentHealth;
    private float attackCooldownTimer;
    private bool isAttacking;
    private float originalAmbientVolume = 1f;
    private Color originalSpriteColor = Color.white;
    private Rigidbody2D rb;

    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private DepthOfField depthOfField;
    private Coroutine flashRoutine;
    private Coroutine sequenceRoutine;

    private void Awake()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualTransform == null && animator != null) visualTransform = animator.transform;
        if (voiceAudioSource == null) voiceAudioSource = GetComponent<AudioSource>();
        if (lowPassFilter == null) lowPassFilter = GetComponent<AudioLowPassFilter>();

        if (spriteRenderer != null)
        {
            originalSpriteColor = spriteRenderer.color;
        }

        if (ambientMusicSource != null)
        {
            originalAmbientVolume = ambientMusicSource.volume;
        }

        if (lowPassFilter != null)
        {
            lowPassFilter.cutoffFrequency = clearCutoff;
        }

        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 0f;
        }

        if (combatHitbox != null)
        {
            combatHitbox.enabled = true;
        }

        if (attackHitboxObject != null)
        {
            attackHitboxObject.SetActive(false);
        }

        CacheVolumeOverrides();
        SetPostProcess(0f, 0f, false, normalVignetteColor);
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                playerTransform = p.transform;
                if (playerAttack == null) playerAttack = p.GetComponent<PlayerAttack>();
            }
        }
    }

    private void Update()
    {
        if (phase != EncounterPhase.Chasing || playerTransform == null) return;

        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        if (isAttacking) return;

        FacePlayer();

        float dx = playerTransform.position.x - transform.position.x;
        float distanceToPlayer = Mathf.Abs(dx);

        if (distanceToPlayer <= attackRange && attackCooldownTimer <= 0f)
        {
            StopHorizontalMovement();
            SetWalking(false);
            SetWalkBob(0f);
            StartCoroutine(PerformAttackRoutine());
            return;
        }

        if (distanceToPlayer > stopDistance)
        {
            float dir = Mathf.Sign(dx);
            MoveHorizontally(dir * moveSpeed);
            SetWalking(true);
        }
        else
        {
            StopHorizontalMovement();
            SetWalking(false);
        }
    }

    private void SetWalking(bool walking)
    {
        if (animator != null)
        {
            animator.SetBool(IsWalkingHash, walking);
        }
    }

    private void FacePlayer()
    {
        if (playerTransform == null) return;
        float dx = playerTransform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f)
        {
            // Guardian sprite artwork faces LEFT by default: positive scale = facing left, negative scale = facing right
            Vector3 s = transform.localScale;
            s.x = Mathf.Abs(s.x) * (dx < 0f ? 1f : -1f);
            transform.localScale = s;
        }
    }

    private void MoveHorizontally(float vx)
    {
        if (rb != null && rb.bodyType != RigidbodyType2D.Kinematic)
        {
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }
        else
        {
            transform.position += new Vector3(vx * Time.deltaTime, 0f, 0f);
        }
    }

    private void StopHorizontalMovement()
    {
        if (rb != null && rb.bodyType != RigidbodyType2D.Kinematic)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    private void SetWalkBob(float yOffset)
    {
        if (visualTransform == null) return;
        Vector3 lp = visualTransform.localPosition;
        lp.y = yOffset;
        visualTransform.localPosition = lp;
    }

    public void OnZoneEntered(GuardianTriggerZone.ZoneType zoneType)
    {
        if (zoneType == GuardianTriggerZone.ZoneType.ZoneA_Warning && phase == EncounterPhase.Idle)
        {
            phase = EncounterPhase.Warning;
            if (sequenceRoutine != null) StopCoroutine(sequenceRoutine);
            sequenceRoutine = StartCoroutine(WarningSequenceRoutine());
        }
        else if (zoneType == GuardianTriggerZone.ZoneType.ZoneB_PushPast &&
                 (phase == EncounterPhase.Idle || phase == EncounterPhase.Warning))
        {
            phase = EncounterPhase.Pleading;
            if (sequenceRoutine != null) StopCoroutine(sequenceRoutine);
            sequenceRoutine = StartCoroutine(PushPastAndTransformRoutine());
        }
    }

    private IEnumerator WarningSequenceRoutine()
    {
        SetPlayerAttackLocked(true);

        if (animator != null)
        {
            animator.SetBool(InPleadHash, false);
        }

        yield return ShowSubtitleAndAudio(warningSubtitle, warningVoiceClip, 2.6f);
        yield return ShowSubtitleAndAudio(playerReplySubtitle, playerReplyClip, 1.8f);
    }

    private IEnumerator PushPastAndTransformRoutine()
    {
        SetPlayerAttackLocked(true);

        if (animator != null)
        {
            animator.SetBool(InPleadHash, true);
        }

        if (lowPassFilter != null)
        {
            lowPassFilter.cutoffFrequency = muffledCutoff;
        }
        if (ambientMusicSource != null)
        {
            ambientMusicSource.volume = originalAmbientVolume * ambientSilenceMultiplier;
        }

        float ramp = 0.5f;
        float t = 0f;
        while (t < ramp)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / ramp);
            SetPostProcess(Mathf.Lerp(0f, pleadVignetteIntensity, p), Mathf.Lerp(0f, 0.35f, p), true, normalVignetteColor);
            yield return null;
        }

        yield return ShowSubtitleAndAudio(pleadSubtitle, pleadVoiceClip, 2.0f);

        // Stone Flashback
        phase = EncounterPhase.Flashback;
        SetPostProcess(0.65f, 0.55f, true, flashbackCyanTint);
        yield return ShowSubtitleAndAudio(flashbackSubtitle, flashbackVoiceClip, 1.8f);

        // Clear blur & audio muffle, then trigger Transform
        SetPostProcess(0f, 0f, false, normalVignetteColor);
        if (lowPassFilter != null)
        {
            lowPassFilter.cutoffFrequency = clearCutoff;
        }
        if (ambientMusicSource != null)
        {
            ambientMusicSource.volume = originalAmbientVolume;
        }

        phase = EncounterPhase.Transforming;
        if (animator != null)
        {
            animator.SetTrigger(TransformHash);
        }

        yield return new WaitForSeconds(transformDuration);

        if (animator != null)
        {
            animator.Play("Guardian_CombatIdle", 0, 0f);
        }

        if (combatHitbox != null)
        {
            combatHitbox.enabled = true;
        }

        SetPlayerAttackLocked(false);
        attackCooldownTimer = 0f;
        isAttacking = false;
        phase = EncounterPhase.Chasing;
    }

    private IEnumerator PerformAttackRoutine()
    {
        isAttacking = true;
        SetWalking(false);
        FacePlayer();

        if (animator != null)
        {
            animator.Play("Guardian_Attack", 0, 0f);
        }

        if (voiceAudioSource != null && attackRoarClip != null)
        {
            voiceAudioSource.PlayOneShot(attackRoarClip);
        }

        // Frame 0 wind-up (0.35s) + Frame 1 overhead swing (0.10s)
        yield return new WaitForSeconds(0.45f);

        // Frame 2 ground slam impact (0.45s - 0.62s)
        if (attackHitboxObject != null)
        {
            attackHitboxObject.SetActive(true);
        }
        yield return new WaitForSeconds(0.17f);
        if (attackHitboxObject != null)
        {
            attackHitboxObject.SetActive(false);
        }

        // Frame 3 recovery (0.62s - 0.85s)
        yield return new WaitForSeconds(0.23f);

        isAttacking = false;
        attackCooldownTimer = attackCooldown;
    }

    public void TakeDamage(int amount)
    {
        if (phase != EncounterPhase.Chasing) return;

        currentHealth -= Mathf.Max(1, amount);

        if (playerTransform != null && knockbackResistance < 1f)
        {
            float pushDir = Mathf.Sign(transform.position.x - playerTransform.position.x);
            transform.position += new Vector3(pushDir * (1f - knockbackResistance) * 0.15f, 0f, 0f);
        }

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());

        if (currentHealth <= 0)
        {
            phase = EncounterPhase.Defeated;
            isAttacking = false;
            SetWalking(false);
            StopHorizontalMovement();
            if (attackHitboxObject != null) attackHitboxObject.SetActive(false);
            if (combatHitbox != null) combatHitbox.enabled = false;
            StartCoroutine(DefeatRoutine());
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = hitFlashColor;
            yield return new WaitForSeconds(hitFlashDuration);
            spriteRenderer.color = originalSpriteColor;
        }
        flashRoutine = null;
    }

    private IEnumerator DefeatRoutine()
    {
        if (voiceAudioSource != null && defeatVoiceClip != null)
        {
            voiceAudioSource.PlayOneShot(defeatVoiceClip);
        }

        float fade = 0.8f;
        float t = 0f;
        while (t < fade)
        {
            t += Time.deltaTime;
            if (spriteRenderer != null)
            {
                Color c = originalSpriteColor;
                c.a = Mathf.Lerp(originalSpriteColor.a, 0f, Mathf.Clamp01(t / fade));
                spriteRenderer.color = c;
            }
            yield return null;
        }

        gameObject.SetActive(false);
    }

    private void SetPlayerAttackLocked(bool locked)
    {
        if (playerAttack != null)
        {
            playerAttack.enabled = !locked;
        }
    }

    private IEnumerator ShowSubtitleAndAudio(string text, AudioClip clip, float fallbackDuration)
    {
        if (subtitleText != null)
        {
            subtitleText.text = text;
        }

        float duration = fallbackDuration;
        if (voiceAudioSource != null && clip != null)
        {
            voiceAudioSource.PlayOneShot(clip);
            duration = Mathf.Max(0.6f, clip.length);
        }

        yield return FadeSubtitle(0f, 1f, 0.2f);
        yield return new WaitForSeconds(Mathf.Max(0.2f, duration - 0.4f));
        yield return FadeSubtitle(1f, 0f, 0.2f);
    }

    private IEnumerator FadeSubtitle(float from, float to, float duration)
    {
        if (subtitleCanvasGroup == null) yield break;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            subtitleCanvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        subtitleCanvasGroup.alpha = to;
    }

    private void CacheVolumeOverrides()
    {
        if (effectVolume == null || effectVolume.profile == null) return;

        effectVolume.profile.TryGet(out vignette);
        effectVolume.profile.TryGet(out chromaticAberration);
        effectVolume.profile.TryGet(out depthOfField);
    }

    private void SetPostProcess(float vignetteIntensity, float chromaticIntensity, bool enableBlur, Color vigColor)
    {
        if (vignette != null)
        {
            vignette.intensity.Override(vignetteIntensity);
            vignette.color.Override(vigColor);
        }

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.Override(chromaticIntensity);
        }

        if (depthOfField != null)
        {
            depthOfField.active = enableBlur;
        }

        if (effectVolume != null)
        {
            effectVolume.weight = (vignetteIntensity > 0.001f || chromaticIntensity > 0.001f || enableBlur) ? 1f : 0f;
        }
    }
}
