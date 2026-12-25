using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Final boss AI for the 8-frame sprite-sheet Blighted Fungal Overlord.
/// Supports aggro BossHealthBar reveal, horizontal stalking with distance-scaled
/// walk tremors + stomp dust, heavy Club Slam with hit-stop + layered impact VFX +
/// dual shockwave crests, Phase 2 (<50% HP) speed-up and spore orbs, and onBossDefeated.
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(Animator), typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D), typeof(AudioSource))]
public class FungalOverlordAI : MonoBehaviour, IDamageable
{
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    [Header("Boss Stats")]
    public string bossDisplayName = "BLIGHTED FUNGAL OVERLORD";
    public int maxHP = 30;
    public int damage = 1;
    [Range(0.1f, 0.9f)] public float phase2Threshold = 0.5f;
    public float moveSpeed = 2.0f;
    public float aggroRange = 12.0f;
    public float attackRange = 3.8f;
    public float attackCooldown = 2.0f;
    public float phase2CooldownMultiplier = 0.72f;
    public float phase2OrbInterval = 3.4f;

    [Header("Walk Vibration & Slam VFX Tuning")]
    public float walkShakeIntensity = 0.18f;
    public float walkShakeDuration = 0.16f;
    public float slamShakeIntensity = 0.48f;
    public float slamShakeDuration = 0.32f;
    public float slamHitstopDuration = 0.045f;
    public float shockwaveSpeedPhase1 = 7.5f;
    public float shockwaveSpeedPhase2 = 9.5f;
    public Vector2 groundImpactOffset = new Vector2(2.3f, 0f);
    public float footstepOffsetX = 0.65f;

    [Header("VFX Prefabs")]
    [SerializeField] private GameObject footstepDustPrefab;
    [SerializeField] private GameObject slamImpactPrefab;
    [SerializeField] private GameObject shockwaveCrestPrefab;

    [Header("References")]
    [SerializeField] private GameObject attackHitbox;
    [SerializeField] private FungalOverlordHitbox hitboxScript;
    [SerializeField] private Light2D sporeLight;
    [SerializeField] private GameObject sporeProjectilePrefab;
    [SerializeField] private BossHealthBarUI bossHealthBar;

    [Header("Audio")]
    [SerializeField] private AudioClip footstepThudClip;
    [SerializeField] private AudioClip slamImpactClip;
    [SerializeField] private AudioClip hurtClip;

    [Header("Events")]
    public UnityEvent onBossDefeated;

    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private AudioSource audioSource;
    private Transform playerTransform;
    private PlayerHealth playerHealth;

    private int currentHP;
    private bool isAggro;
    private bool isPhase2;
    private bool isAttacking;
    private bool isDead;
    private float facingDir = 1f;
    private float hitboxBaseX = 2.3f;
    private float lightBaseX = 0.0f;
    private float attackCooldownTimer;
    private float phase2OrbTimer;
    private float lightFlareTimer;
    private float lightFlareIntensity = 2.6f;
    private Color originalColor = Color.white;
    private Color phase1LightColor = new Color(0xB6 / 255f, 1f, 0x42 / 255f, 1f);
    private Color phase2LightColor = new Color(0.95f, 1f, 0.25f, 1f);
    private Coroutine flashRoutine;
    private Coroutine hitstopRoutine;
    private bool hitstopActive;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        audioSource = GetComponent<AudioSource>();

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        audioSource.playOnAwake = false;
        animator.applyRootMotion = false;
        originalColor = spriteRenderer.color;
        currentHP = maxHP;

        if (attackHitbox != null)
        {
            hitboxBaseX = Mathf.Abs(attackHitbox.transform.localPosition.x);
            if (hitboxScript == null) hitboxScript = attackHitbox.GetComponent<FungalOverlordHitbox>();
            if (hitboxScript != null) hitboxScript.damage = damage;
            attackHitbox.SetActive(false);
        }

        if (sporeLight != null)
        {
            lightBaseX = sporeLight.transform.localPosition.x;
            sporeLight.color = phase1LightColor;
        }

        if (bossHealthBar == null)
        {
            bossHealthBar = FindFirstObjectByType<BossHealthBarUI>();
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

    private void OnDisable()
    {
        DisableAttackHitbox();
        RestoreTimeScaleIfHitstopped();
    }

    private void OnDestroy()
    {
        RestoreTimeScaleIfHitstopped();
    }

    private void RestoreTimeScaleIfHitstopped()
    {
        if (hitstopActive)
        {
            Time.timeScale = 1f;
            hitstopActive = false;
        }
        if (hitstopRoutine != null)
        {
            StopCoroutine(hitstopRoutine);
            hitstopRoutine = null;
        }
    }

    private void Update()
    {
        if (isDead || playerTransform == null)
        {
            return;
        }

        UpdateSporeLight();

        float dx = playerTransform.position.x - transform.position.x;
        float absDx = Mathf.Abs(dx);

        if (!isAggro)
        {
            if (absDx <= aggroRange && (playerHealth == null || !playerHealth.IsDead))
            {
                isAggro = true;
                if (bossHealthBar != null)
                {
                    bossHealthBar.Show(bossDisplayName, (float)currentHP / maxHP);
                }
            }
            return;
        }

        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        if (isPhase2 && !isAttacking && (playerHealth == null || !playerHealth.IsDead))
        {
            phase2OrbTimer -= Time.deltaTime;
            if (phase2OrbTimer <= 0f)
            {
                phase2OrbTimer = phase2OrbInterval;
                LobSporeOrbs();
            }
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

        SetFacing(dx >= 0f ? 1f : -1f);

        if (absDx <= attackRange)
        {
            animator.SetBool(IsWalkingHash, false);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (attackCooldownTimer <= 0f)
            {
                isAttacking = true;
                if (hitboxScript != null) hitboxScript.damage = damage;
                animator.ResetTrigger(AttackHash);
                animator.SetTrigger(AttackHash);
            }
        }
        else
        {
            float spd = isPhase2 ? moveSpeed * 1.2f : moveSpeed;
            animator.SetBool(IsWalkingHash, true);
            rb.linearVelocity = new Vector2(facingDir * spd, rb.linearVelocity.y);
        }
    }

    private void UpdateSporeLight()
    {
        if (sporeLight == null) return;
        if (lightFlareTimer > 0f)
        {
            lightFlareTimer -= Time.deltaTime;
            sporeLight.intensity = lightFlareIntensity;
            return;
        }
        float baseInt = isPhase2 ? 1.65f : 1.05f;
        float pulseSpd = isPhase2 ? 4.2f : 2.0f;
        sporeLight.intensity = baseInt + Mathf.Sin(Time.time * pulseSpd) * 0.25f;
    }

    private void SetFacing(float dir)
    {
        facingDir = dir >= 0f ? 1f : -1f;
        // All 3 8-frame sheets face RIGHT (+X) by default
        spriteRenderer.flipX = facingDir < 0f;

        if (attackHitbox != null)
        {
            Vector3 lp = attackHitbox.transform.localPosition;
            lp.x = hitboxBaseX * facingDir;
            attackHitbox.transform.localPosition = lp;
        }

        if (sporeLight != null)
        {
            Vector3 llp = sporeLight.transform.localPosition;
            llp.x = lightBaseX * facingDir;
            sporeLight.transform.localPosition = llp;
        }
    }

    // -------------------------
    // ANIMATION EVENTS
    // -------------------------
    public void OnFootstep()
    {
        if (isDead) return;

        CameraShake.Instance?.Shake(walkShakeIntensity, walkShakeDuration, transform.position, 18f);

        if (footstepDustPrefab != null)
        {
            Vector3 footPos = transform.position + new Vector3(facingDir * footstepOffsetX, 0f, 0f);
            Instantiate(footstepDustPrefab, footPos, Quaternion.identity);
        }

        if (footstepThudClip != null)
        {
            audioSource.pitch = Random.Range(0.90f, 1.05f);
            audioSource.PlayOneShot(footstepThudClip, 0.75f);
        }

        lightFlareIntensity = isPhase2 ? 2.1f : 1.45f;
        lightFlareTimer = 0.08f;
    }

    public void EnableAttackHitbox()
    {
        if (!isDead && attackHitbox != null)
        {
            attackHitbox.SetActive(true);
        }
    }

    public void OnSlamImpact()
    {
        if (isDead) return;

        Vector3 impactPos = transform.position + new Vector3(groundImpactOffset.x * facingDir, groundImpactOffset.y, 0f);

        // 1. Brief heavy hit-stop only when Player is within arena radius
        if (slamHitstopDuration > 0f && playerTransform != null &&
            Vector2.Distance(playerTransform.position, transform.position) <= 18f)
        {
            if (hitstopRoutine != null) StopCoroutine(hitstopRoutine);
            hitstopRoutine = StartCoroutine(SlamHitstopRoutine());
        }

        // 2. Strong distance-scaled camera shake
        CameraShake.Instance?.Shake(slamShakeIntensity, slamShakeDuration, impactPos, 22f);

        // 3. Layered SlamImpact VFX at exact club ground impact point
        if (slamImpactPrefab != null)
        {
            Instantiate(slamImpactPrefab, impactPos, Quaternion.identity);
        }

        // 4. Dual horizontal ShockwaveCrest waves (-1 left, +1 right)
        if (shockwaveCrestPrefab != null)
        {
            float waveSpd = isPhase2 ? shockwaveSpeedPhase2 : shockwaveSpeedPhase1;
            SpawnShockwave(impactPos, -1f, waveSpd);
            SpawnShockwave(impactPos, 1f, waveSpd);
        }

        // 5. Audio + brighter Phase 2 chest spore flare
        if (slamImpactClip != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(slamImpactClip);
        }

        lightFlareIntensity = isPhase2 ? 3.5f : 2.6f;
        lightFlareTimer = 0.22f;
    }

    private void SpawnShockwave(Vector3 origin, float dir, float speed)
    {
        GameObject waveObj = Instantiate(shockwaveCrestPrefab, origin, Quaternion.identity);
        if (waveObj.TryGetComponent<FO_ShockwaveWave>(out var wave))
        {
            wave.damage = damage;
            wave.Initialize(dir, speed);
        }
    }

    private IEnumerator SlamHitstopRoutine()
    {
        hitstopActive = true;
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(slamHitstopDuration);
        Time.timeScale = 1f;
        hitstopActive = false;
        hitstopRoutine = null;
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
        DisableAttackHitbox();
        isAttacking = false;
        attackCooldownTimer = isPhase2 ? attackCooldown * phase2CooldownMultiplier : attackCooldown;
    }

    // -------------------------
    // PHASE 2, DAMAGE & DEATH
    // -------------------------
    private void LobSporeOrbs()
    {
        if (sporeProjectilePrefab == null) return;
        Vector3 origin = transform.position + new Vector3(0f, 3.6f, 0f);
        for (int i = 0; i < 3; i++)
        {
            float vx = (i - 1) * 3.0f + facingDir * 1.5f;
            float vy = 5.2f + (i == 1 ? 1.4f : 0f);
            GameObject orb = Instantiate(sporeProjectilePrefab, origin, Quaternion.identity);
            if (orb.TryGetComponent<EmberProjectile>(out var proj))
            {
                proj.Launch(new Vector2(vx, vy));
            }
            if (orb.TryGetComponent<SpriteRenderer>(out var orbSr))
            {
                orbSr.color = phase1LightColor;
            }
        }
        SpawnSporeParticles(origin, phase2LightColor, 14);
    }

    public void TakeDamage(int amount)
    {
        if (isDead || amount <= 0)
        {
            return;
        }

        currentHP = Mathf.Max(0, currentHP - amount);
        if (hurtClip != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(hurtClip, 0.6f);
        }

        if (!isAggro)
        {
            isAggro = true;
            if (bossHealthBar != null) bossHealthBar.Show(bossDisplayName, (float)currentHP / maxHP);
        }
        else if (bossHealthBar != null)
        {
            bossHealthBar.UpdateHealth((float)currentHP / maxHP);
        }

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());

        if (currentHP <= 0)
        {
            BeginDeath();
            return;
        }

        if (!isPhase2 && (float)currentHP / maxHP <= phase2Threshold)
        {
            isPhase2 = true;
            animator.speed = 1.2f;
            if (sporeLight != null) sporeLight.color = phase2LightColor;
            phase2OrbTimer = 1.0f;
            lightFlareIntensity = 3.2f;
            lightFlareTimer = 0.25f;
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = Color.white;
        yield return new WaitForSeconds(0.08f);
        if (!isDead) spriteRenderer.color = originalColor;
        flashRoutine = null;
    }

    private void BeginDeath()
    {
        isDead = true;
        isAttacking = false;
        DisableAttackHitbox();
        RestoreTimeScaleIfHitstopped();

        if (bodyCollider != null) bodyCollider.enabled = false;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;

        animator.speed = 1f;
        animator.SetBool(IsWalkingHash, false);

        if (bossHealthBar != null) bossHealthBar.Hide();

        SpawnSporeParticles(transform.position + new Vector3(0f, 3.0f, 0f), phase1LightColor, 34);
        onBossDefeated?.Invoke();
        StartCoroutine(DeathFadeRoutine());
    }

    private IEnumerator DeathFadeRoutine()
    {
        float elapsed = 0f;
        const float dur = 1.2f;
        Color startColor = spriteRenderer.color;
        float startLight = sporeLight != null ? sporeLight.intensity : 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            spriteRenderer.color = new Color(startColor.r, startColor.g, startColor.b, 1f - t);
            if (sporeLight != null) sporeLight.intensity = Mathf.Lerp(startLight, 0f, t);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void SpawnSporeParticles(Vector3 pos, Color color, int count)
    {
        GameObject go = new GameObject("FungalSporeBurst");
        go.transform.position = pos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
        main.startColor = color;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = spriteRenderer.sortingOrder + 2;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) rend.material = new Material(shader);
        }

        ps.Emit(count);
        Destroy(go, 1.5f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 1f, 0.25f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
