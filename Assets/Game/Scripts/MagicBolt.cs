using UnityEngine;

/// <summary>
/// Piercing Arcane Lance projectile that travels horizontally, animates a spiraling
/// energy helix, damages <see cref="IDamageable"/> targets, spawns a radial crystal
/// shatter + shockwave burst, and triggers a subtle hit-stop and micro camera shake.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class MagicBolt : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private float speed = 14f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 2f;

    [Header("Helix VFX")]
    [SerializeField] private LineRenderer helixLine;
    [SerializeField] private int helixPoints = 18;
    [SerializeField] private float helixLength = 0.85f;
    [SerializeField] private float helixRadius = 0.14f;
    [SerializeField] private float helixFrequency = 14f;
    [SerializeField] private float helixSpinSpeed = 24f;

    [Header("Impact VFX")]
    [SerializeField] private Sprite impactRingSprite;
    [SerializeField] private Material vfxMaterial;
    [SerializeField] private Material shardParticleMaterial;
    [SerializeField] private float enemyHitStopDuration = 0.03f;
    [SerializeField] private float enemyShakeDuration = 0.08f;
    [SerializeField] private float enemyShakeMagnitude = 0.09f;

    [Header("Hit Detection")]
    [SerializeField] private float sweepRadius = 0.24f;
    [SerializeField] private LayerMask enemyLayer;

    private static readonly Color CoreWhiteCyan = new Color(0.878f, 0.980f, 1.000f, 1f); // #E0FAFF
    private static readonly Color GlowCyan = new Color(0.173f, 0.910f, 0.961f, 1f);      // #2CE8F5

    private Rigidbody2D rb;
    private float direction = 1f;
    private bool hasImpacted;
    private float helixPhaseOffset;
    private Vector2 prevPosition;
    private readonly Collider2D[] overlapBuffer = new Collider2D[8];

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        helixPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
        prevPosition = rb.position;

        if (enemyLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Enemy");
            enemyLayer = mask != 0 ? mask : ~0;
        }

        if (helixLine == null)
        {
            Transform helixChild = transform.Find("ArcaneHelix");
            if (helixChild != null)
            {
                helixLine = helixChild.GetComponent<LineRenderer>();
            }
        }

        if (helixLine != null)
        {
            helixLine.useWorldSpace = false;
            helixLine.positionCount = helixPoints;
        }
    }

    private void Start()
    {
        ApplyVelocity();
        UpdateHelix();
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        UpdateHelix();
    }

    private void FixedUpdate()
    {
        if (hasImpacted)
        {
            return;
        }

        Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
        Vector2 midPos = (prevPosition + currentPos) * 0.5f;

        if (TrySweepEnemy(currentPos) || TrySweepEnemy(midPos))
        {
            return;
        }

        prevPosition = currentPos;
    }

    private bool TrySweepEnemy(Vector2 center)
    {
        ContactFilter2D filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = enemyLayer,
            useTriggers = true
        };

        int count = Physics2D.OverlapCircle(center, sweepRadius, filter, overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = overlapBuffer[i];
            if (hit == null || hit.CompareTag("Player"))
            {
                continue;
            }

            if (TryDamageTarget(hit))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sets horizontal travel direction (+1 right, -1 left) and flips the visual scale.
    /// </summary>
    public void SetDirection(float dir)
    {
        direction = dir >= 0f ? 1f : -1f;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * direction;
        transform.localScale = s;
        ApplyVelocity();
    }

    private void ApplyVelocity()
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(direction * speed, 0f);
        }
    }

    private void UpdateHelix()
    {
        if (helixLine == null || helixPoints < 2)
        {
            return;
        }

        float phase = Time.time * helixSpinSpeed + helixPhaseOffset;
        for (int i = 0; i < helixPoints; i++)
        {
            float t = (float)i / (helixPoints - 1);
            float x = -t * helixLength;
            float envelope = Mathf.Sin(t * Mathf.PI); // pinches smoothly at tip and tail
            float y = Mathf.Sin(t * helixFrequency - phase) * helixRadius * envelope;
            helixLine.SetPosition(i, new Vector3(x, y, 0f));
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasImpacted || other.CompareTag("Player"))
        {
            return;
        }

        if (TryDamageTarget(other))
        {
            return;
        }

        // Impact solid walls/ground (ignore non-solid trigger zones like checkpoints/hazards)
        if (!other.isTrigger)
        {
            hasImpacted = true;
            SpawnImpactBurst();
            DetachTrailsAndDestroy();
        }
    }

    private bool TryDamageTarget(Collider2D target)
    {
        EnemyHealth enemyHealth = target.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            hasImpacted = true;
            enemyHealth.TakeDamage(damage);
            SpawnImpactBurst();
            TriggerEnemyHitFeel();
            DetachTrailsAndDestroy();
            return true;
        }

        IDamageable damageable = target.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            hasImpacted = true;
            damageable.TakeDamage(damage);
            SpawnImpactBurst();
            TriggerEnemyHitFeel();
            DetachTrailsAndDestroy();
            return true;
        }

        return false;
    }

    private void TriggerEnemyHitFeel()
    {
        ArcaneVfxHelper.TriggerHitStop(enemyHitStopDuration);

        Camera mainCam = Camera.main;
        if (mainCam != null && mainCam.TryGetComponent<CameraFollow>(out var camFollow))
        {
            camFollow.Shake(enemyShakeDuration, enemyShakeMagnitude);
        }
    }

    private void DetachTrailsAndDestroy()
    {
        // Let existing trails fade out naturally instead of snapping away on impact
        foreach (var trail in GetComponentsInChildren<TrailRenderer>())
        {
            trail.emitting = false;
            trail.autodestruct = true;
            trail.transform.SetParent(null, true);
        }

        Destroy(gameObject);
    }

    private void SpawnImpactBurst()
    {
        Vector3 impactPos = transform.position;

        // 1. Expanding arcane shockwave ring
        ArcaneVfxHelper.SpawnExpandingRing(
            impactPos,
            impactRingSprite,
            vfxMaterial,
            startScale: 0.25f,
            endScale: 1.45f,
            duration: 0.16f,
            color: new Color(CoreWhiteCyan.r, CoreWhiteCyan.g, CoreWhiteCyan.b, 0.95f),
            sortingOrder: 11);

        // 2. Radial cyan crystal shatter burst (14 shards flying outward)
        var burstGo = new GameObject("MagicBoltImpactShatter");
        burstGo.transform.position = impactPos;

        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreWhiteCyan, GlowCyan);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.35f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var rend = burstGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 10;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.2f;
            rend.velocityScale = 0.08f;
            if (shardParticleMaterial != null)
            {
                rend.sharedMaterial = shardParticleMaterial;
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
        Destroy(burstGo, 0.6f);
    }
}
