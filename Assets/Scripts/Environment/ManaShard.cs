using UnityEngine;

/// <summary>
/// Collectible cyan mana shard dropped by defeated enemies.
/// Restores mana to the Blue Witch on trigger contact.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class ManaShard : MonoBehaviour
{
    [SerializeField] private float manaAmount = 15f;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobFrequency = 3f;

    private Vector3 startPos;
    private Rigidbody2D rb;
    private bool collected;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        startPos = transform.position;
    }

    private void Update()
    {
        if (rb == null || rb.bodyType == RigidbodyType2D.Kinematic)
        {
            float yOffset = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            transform.position = startPos + new Vector3(0f, yOffset, 0f);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || !other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<PlayerAttack>(out var playerAttack))
        {
            collected = true;
            playerAttack.RestoreMana(manaAmount);
            Destroy(gameObject);
        }
    }
}
