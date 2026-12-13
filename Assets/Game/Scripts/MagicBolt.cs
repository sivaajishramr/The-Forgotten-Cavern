using UnityEngine;

/// <summary>
/// Glowing cyan Magic Bolt projectile that travels horizontally, damages <see cref="IDamageable"/>
/// targets, spawns a hit-spark burst, and self-destructs on impact or lifetime expiry.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class MagicBolt : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private float speed = 14f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifetime = 2f;

    private Rigidbody2D rb;
    private float direction = 1f;
    private bool hasImpacted;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        ApplyVelocity();
        Destroy(gameObject, lifetime);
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

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasImpacted || other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<IDamageable>(out var damageable))
        {
            hasImpacted = true;
            damageable.TakeDamage(damage);
            SpawnHitSpark();
            Destroy(gameObject);
            return;
        }

        // Impact solid walls/ground (ignore non-solid trigger zones like checkpoints/hazards)
        if (!other.isTrigger)
        {
            hasImpacted = true;
            SpawnHitSpark();
            Destroy(gameObject);
        }
    }

    private void SpawnHitSpark()
    {
        var sparkGo = new GameObject("MagicBoltHitSpark");
        sparkGo.transform.position = transform.position;

        var ps = sparkGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new Color(0.173f, 0.910f, 0.961f, 1f); // #2CE8F5
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;

        var rend = sparkGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 10;
            rend.material = new Material(Shader.Find("Sprites/Default"));
        }

        ps.Play();
        Destroy(sparkGo, 0.5f);
    }
}
