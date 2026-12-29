using UnityEngine;

/// <summary>
/// Switches the wounded brother's Animator state when the Player enters or exits trigger range,
/// and triggers the Scene 1 Brother + Sister opening voice dialogue once.
/// </summary>
public class WoundedBrotherProximity : MonoBehaviour
{
    [SerializeField] private Animator targetAnimator;
    [SerializeField] private DialogueLineData brotherOpeningDialogue;

    private static readonly int PlayerInRangeHash = Animator.StringToHash("PlayerInRange");
    private bool hasPlayedOpeningDialogue;

    private void Awake()
    {
        if (targetAnimator == null)
        {
            targetAnimator = GetComponentInChildren<Animator>();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        if (targetAnimator != null)
        {
            targetAnimator.SetBool(PlayerInRangeHash, true);
        }

        if (!hasPlayedOpeningDialogue && brotherOpeningDialogue != null && DialogueManager.Instance != null)
        {
            hasPlayedOpeningDialogue = true;
            DialogueManager.Instance.PlaySequence(brotherOpeningDialogue, lockPlayerInput: false, showUI: true);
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
