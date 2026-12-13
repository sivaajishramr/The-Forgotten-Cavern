using System.Collections;
using UnityEngine;

/// <summary>
/// Contract for any target that can receive damage from player attacks.
/// </summary>
public interface IDamageable
{
    void TakeDamage(int amount);
}

/// <summary>
/// Simple enemy health with white hit-flash and a cyan/dark dissolve burst on defeat.
/// </summary>
public class EnemyHealth : MonoBehaviour, IDamageable
{
    [Header("Health Settings")]
    [SerializeField] private int maxHealth = 3;

    private int currentHealth;
    private SpriteRenderer spriteRenderer;
    private Color originalColor = Color.white;
    private Coroutine flashCoroutine;

    private void Awake()
    {
        currentHealth = maxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || currentHealth <= 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);

        if (currentHealth <= 0)
        {
            SpawnDissolveBurst();
            Destroy(gameObject);
            return;
        }

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(2f, 2f, 2f, 1f);
            yield return new WaitForSeconds(0.08f);
            spriteRenderer.color = originalColor;
        }
        flashCoroutine = null;
    }

    private void SpawnDissolveBurst()
    {
        var burstGo = new GameObject("EnemyDissolveBurst");
        burstGo.transform.position = transform.position;

        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.17f, 0.91f, 0.96f, 1f),
            new Color(0.12f, 0.14f, 0.22f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;

        var rend = burstGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 10;
            var mat = new Material(Shader.Find("Sprites/Default"));
            rend.material = mat;
        }

        ps.Play();
        Destroy(burstGo, 1f);
    }
}
