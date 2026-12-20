using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the Blue Witch's Magic Bolt ranged attack, mana pool, passive regeneration,
/// cast muzzle flash, subtle staff recoil, and notifies UI listeners via
/// <see cref="OnManaChanged"/> and <see cref="OnBoltFired"/>.
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    [Header("Attack Settings")]
    [SerializeField] private GameObject magicBoltPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float fireCooldown = 0.35f;
    [SerializeField] private float boltHeightAboveFeet = 0.45f;

    [Header("Melee Staff Attack")]
    [SerializeField] private float meleeCooldown = 0.35f;
    [SerializeField] private float meleeRadius = 1.4f;
    [SerializeField] private float meleeForwardOffset = 0.9f;
    [SerializeField] private float meleeVerticalOffset = -0.35f;
    [SerializeField] private int meleeDamage = 1;
    [SerializeField] private float meleeKnockbackX = 4.5f;
    [SerializeField] private float meleeKnockbackY = 2.0f;
    [SerializeField] private float meleeHitStopDuration = 0.03f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Cast VFX & Feel")]
    [SerializeField] private Sprite castRingSprite;
    [SerializeField] private Material vfxMaterial;
    [SerializeField] private Material sparkParticleMaterial;
    [SerializeField] private float staffRecoilOffset = 0.12f;

    [Header("Mana Settings")]
    [SerializeField] private float maxMana = 100f;
    [SerializeField] private float manaCostPerShot = 20f;
    [SerializeField] private float passiveManaRegen = 12f;

    [Header("Events")]
    public UnityEvent<float, float> OnManaChanged;
    public UnityEvent OnBoltFired;

    private static readonly Color CoreWhiteCyan = new Color(0.878f, 0.980f, 1.000f, 1f); // #E0FAFF
    private static readonly Color GlowCyan = new Color(0.173f, 0.910f, 0.961f, 1f);      // #2CE8F5

    private float currentMana;
    private float cooldownTimer;
    private float meleeCooldownTimer;
    private Vector3 firePointRestLocalPos;
    private Coroutine recoilCoroutine;
    private Collider2D playerCollider;

    public float MaxMana => maxMana;
    public float CurrentMana => currentMana;
    public float ManaCostPerShot => manaCostPerShot;

    public bool TrySpendMana(float amount)
    {
        if (amount <= 0f)
        {
            return true;
        }

        if (currentMana < amount)
        {
            return false;
        }

        currentMana = Mathf.Max(0f, currentMana - amount);
        OnManaChanged?.Invoke(currentMana, maxMana);
        return true;
    }

    public void RestoreMana(float amount)
    {
        if (amount <= 0f || currentMana >= maxMana)
        {
            return;
        }

        currentMana = Mathf.Min(maxMana, currentMana + amount);
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    private void Awake()
    {
        currentMana = maxMana;
        playerCollider = GetComponent<Collider2D>();

        if (enemyLayer.value == 0)
        {
            enemyLayer = LayerMask.GetMask("Enemy");
        }

        if (firePoint == null)
        {
            Transform found = transform.Find("FirePoint");
            if (found != null)
            {
                firePoint = found;
            }
        }

        if (firePoint != null)
        {
            firePointRestLocalPos = firePoint.localPosition;
        }
    }

    private void Start()
    {
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (meleeCooldownTimer > 0f)
        {
            meleeCooldownTimer -= Time.deltaTime;
        }

        if (currentMana < maxMana)
        {
            currentMana = Mathf.Min(maxMana, currentMana + passiveManaRegen * Time.deltaTime);
            OnManaChanged?.Invoke(currentMana, maxMana);
        }

        if (IsAttackPressed() && cooldownTimer <= 0f && currentMana >= manaCostPerShot)
        {
            FireMagicBolt();
        }

        if (IsMeleePressed() && meleeCooldownTimer <= 0f)
        {
            PerformMeleeSlash();
        }
    }

    private void FireMagicBolt()
    {
        if (magicBoltPrefab == null)
        {
            return;
        }

        currentMana = Mathf.Max(0f, currentMana - manaCostPerShot);
        cooldownTimer = fireCooldown;
        OnManaChanged?.Invoke(currentMana, maxMana);
        OnBoltFired?.Invoke();

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        if (playerCollider != null)
        {
            spawnPos.y = playerCollider.bounds.min.y + boltHeightAboveFeet;
        }
        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;

        GameObject boltObj = Instantiate(magicBoltPrefab, spawnPos, Quaternion.identity);
        if (boltObj.TryGetComponent<MagicBolt>(out var bolt))
        {
            bolt.SetDirection(facingDir);
        }

        SpawnCastMuzzleFlash(spawnPos, facingDir);
        TriggerStaffRecoil();
    }

    private void PerformMeleeSlash()
    {
        meleeCooldownTimer = meleeCooldown;
        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;

        Vector2 hitOrigin = new Vector2(
            transform.position.x + facingDir * meleeForwardOffset,
            transform.position.y + meleeVerticalOffset
        );

        Collider2D[] hits = Physics2D.OverlapCircleAll(hitOrigin, meleeRadius, enemyLayer);
        var hitEnemies = new HashSet<EnemyHealth>();
        bool hitAny = false;

        foreach (Collider2D hit in hits)
        {
            if (hit == null || hit.CompareTag("Player"))
            {
                continue;
            }

            EnemyHealth enemyHealth = hit.GetComponentInParent<EnemyHealth>();
            if (enemyHealth != null && hitEnemies.Add(enemyHealth))
            {
                enemyHealth.TakeDamage(meleeDamage);
                hitAny = true;

                if (enemyHealth.TryGetComponent<Rigidbody2D>(out var enemyRb))
                {
                    enemyRb.linearVelocity = new Vector2(facingDir * meleeKnockbackX, Mathf.Max(enemyRb.linearVelocity.y, meleeKnockbackY));
                }
            }
            else if (enemyHealth == null)
            {
                IDamageable damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    damageable.TakeDamage(meleeDamage);
                    hitAny = true;
                }
            }
        }

        if (hitAny)
        {
            ArcaneVfxHelper.TriggerHitStop(meleeHitStopDuration);
        }

        Vector3 arcOrigin = firePoint != null ? firePoint.position : transform.position;
        SpawnMeleeCrescentVfx(arcOrigin, facingDir);
        TriggerStaffSwingPunch();
    }

    private void SpawnMeleeCrescentVfx(Vector3 origin, float facingDir)
    {
        var slashGo = new GameObject("ArcaneStaffSlash");
        slashGo.transform.position = origin;

        LineRenderer outerGlow = slashGo.AddComponent<LineRenderer>();
        var coreGo = new GameObject("CoreArc");
        coreGo.transform.SetParent(slashGo.transform, false);
        LineRenderer coreArc = coreGo.AddComponent<LineRenderer>();

        Material lineMat = vfxMaterial != null ? vfxMaterial : new Material(Shader.Find("Sprites/Default"));
        ConfigureSlashLine(outerGlow, lineMat, 0.24f, GlowCyan, 8);
        ConfigureSlashLine(coreArc, lineMat, 0.10f, CoreWhiteCyan, 9);

        StartCoroutine(AnimateCrescentSlash(slashGo, outerGlow, coreArc, facingDir, 0.18f));
        SpawnMeleeSparks(origin + new Vector3(facingDir * 0.45f, -0.15f, 0f), facingDir);
    }

    private void ConfigureSlashLine(LineRenderer lr, Material mat, float width, Color color, int sortingOrder)
    {
        lr.useWorldSpace = false;
        lr.positionCount = 14;
        lr.startWidth = width;
        lr.endWidth = width * 0.35f;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;
        lr.sortingOrder = sortingOrder;
        lr.sharedMaterial = mat;
        lr.startColor = color;
        lr.endColor = new Color(color.r, color.g, color.b, 0.2f);
    }

    private IEnumerator AnimateCrescentSlash(GameObject slashGo, LineRenderer outerGlow, LineRenderer coreArc, float facingDir, float duration)
    {
        float elapsed = 0f;
        const int segments = 14;
        float radius = meleeRadius * 0.85f;

        while (elapsed < duration && slashGo != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = 1f - t;

            // Sweep arc downward/forward from +65 deg to -55 deg
            float sweepEnd = Mathf.Lerp(15f, -65f, t);
            float sweepStart = sweepEnd + 95f;

            for (int i = 0; i < segments; i++)
            {
                float frac = (float)i / (segments - 1);
                float angleDeg = Mathf.Lerp(sweepStart, sweepEnd, frac);
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pt = new Vector3(Mathf.Cos(rad) * radius * facingDir, Mathf.Sin(rad) * radius - 0.15f, 0f);
                outerGlow.SetPosition(i, pt);
                coreArc.SetPosition(i, pt);
            }

            outerGlow.startColor = new Color(GlowCyan.r, GlowCyan.g, GlowCyan.b, alpha * 0.85f);
            outerGlow.endColor = new Color(GlowCyan.r, GlowCyan.g, GlowCyan.b, alpha * 0.15f);
            coreArc.startColor = new Color(CoreWhiteCyan.r, CoreWhiteCyan.g, CoreWhiteCyan.b, alpha);
            coreArc.endColor = new Color(CoreWhiteCyan.r, CoreWhiteCyan.g, CoreWhiteCyan.b, alpha * 0.25f);

            yield return null;
        }

        if (slashGo != null)
        {
            Destroy(slashGo);
        }
    }

    private void SpawnMeleeSparks(Vector3 position, float facingDir)
    {
        var sparkGo = new GameObject("MeleeSlashSparks");
        sparkGo.transform.position = position;
        sparkGo.transform.rotation = Quaternion.Euler(0f, facingDir >= 0f ? 0f : 180f, -25f);

        var ps = sparkGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 6.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreWhiteCyan, GlowCyan);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(0f, 90f, 0f);

        var rend = sparkGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 9;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 1.6f;
            rend.sharedMaterial = sparkParticleMaterial != null
                ? sparkParticleMaterial
                : (vfxMaterial != null ? vfxMaterial : new Material(Shader.Find("Sprites/Default")));
        }

        ps.Play();
        Destroy(sparkGo, 0.4f);
    }

    private void TriggerStaffSwingPunch()
    {
        if (recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
        }

        recoilCoroutine = StartCoroutine(StaffSwingPunchRoutine());
    }

    private IEnumerator StaffSwingPunchRoutine()
    {
        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(s.x, 0.92f, s.z);

        if (firePoint != null)
        {
            firePoint.localPosition = firePointRestLocalPos + new Vector3(0.16f, -0.14f, 0f);
        }

        yield return new WaitForSeconds(0.06f);

        s = transform.localScale;
        transform.localScale = new Vector3(s.x, 1f, s.z);

        if (firePoint != null)
        {
            firePoint.localPosition = firePointRestLocalPos;
        }

        recoilCoroutine = null;
    }

    private void SpawnCastMuzzleFlash(Vector3 position, float facingDir)
    {
        // 1. Expanding glowing cyan rune-ring flash at staff tip
        ArcaneVfxHelper.SpawnExpandingRing(
            position,
            castRingSprite,
            vfxMaterial,
            startScale: 0.14f,
            endScale: 0.78f,
            duration: 0.14f,
            color: new Color(CoreWhiteCyan.r, CoreWhiteCyan.g, CoreWhiteCyan.b, 0.95f),
            sortingOrder: 9);

        // 2. 8-10 tiny forward-shooting sparks
        var flashGo = new GameObject("MagicCastSparks");
        flashGo.transform.position = position;
        // Rotate emitter toward facingDir (+X right, -X left)
        flashGo.transform.rotation = Quaternion.Euler(0f, facingDir >= 0f ? 0f : 180f, 0f);

        var ps = flashGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreWhiteCyan, GlowCyan);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 9) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.04f;
        // Align Cone's +Z emission axis along local +X
        shape.rotation = new Vector3(0f, 90f, 0f);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var rend = flashGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 9;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 1.8f;
            rend.velocityScale = 0.06f;
            if (sparkParticleMaterial != null)
            {
                rend.sharedMaterial = sparkParticleMaterial;
            }
            else if (vfxMaterial != null)
            {
                rend.sharedMaterial = vfxMaterial;
            }
            else
            {
                rend.material = new Material(Shader.Find("Sprites/Default"));
            }
        }

        ps.Play();
        Destroy(flashGo, 0.45f);
    }

    private void TriggerStaffRecoil()
    {
        if (recoilCoroutine != null)
        {
            StopCoroutine(recoilCoroutine);
        }

        recoilCoroutine = StartCoroutine(StaffRecoilRoutine());
    }

    private IEnumerator StaffRecoilRoutine()
    {
        // Subtle 1-frame staff kickback + vertical squash/stretch punch (preserves localScale.x facing)
        Vector3 s = transform.localScale;
        transform.localScale = new Vector3(s.x, 1.07f, s.z);

        if (firePoint != null)
        {
            firePoint.localPosition = firePointRestLocalPos + new Vector3(-staffRecoilOffset, 0f, 0f);
        }

        yield return null;

        s = transform.localScale;
        transform.localScale = new Vector3(s.x, 1f, s.z);

        if (firePoint != null)
        {
            firePoint.localPosition = firePointRestLocalPos;
        }

        recoilCoroutine = null;
    }

    private bool IsMeleePressed()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return false;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        try
        {
            if (Input.GetMouseButtonDown(0))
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

    private bool IsAttackPressed()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            return true;
        }

        try
        {
            if (Input.GetKeyDown(KeyCode.F))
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
