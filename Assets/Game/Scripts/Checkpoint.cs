using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Updates the player's respawn checkpoint when entered.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Color activatedColor = new Color(0.4f, 1f, 0.7f, 1f);
    public UnityEvent OnActivated;

    private bool isActivated;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }

        if (!other.TryGetComponent<PlayerHealth>(out var playerHealth))
        {
            return;
        }

        playerHealth.SetCheckpoint(transform.position);

        if (isActivated)
        {
            return;
        }

        isActivated = true;

        if (TryGetComponent<SpriteRenderer>(out var sr))
        {
            sr.color = activatedColor;
        }

        OnActivated?.Invoke();
    }
}
