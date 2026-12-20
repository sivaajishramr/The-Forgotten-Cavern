using UnityEngine;

/// <summary>
/// Switches the wounded brother's Animator state when the Player enters or exits trigger range.
/// </summary>
public class WoundedBrotherProximity : MonoBehaviour
{
    [SerializeField] private Animator targetAnimator;

    private static readonly int PlayerInRangeHash = Animator.StringToHash("PlayerInRange");

    private void Awake()
    {
        if (targetAnimator == null)
        {
            targetAnimator = GetComponentInChildren<Animator>();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (targetAnimator != null && other.CompareTag("Player"))
        {
            targetAnimator.SetBool(PlayerInRangeHash, true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (targetAnimator != null && other.CompareTag("Player"))
        {
            targetAnimator.SetBool(PlayerInRangeHash, false);
        }
    }
}
