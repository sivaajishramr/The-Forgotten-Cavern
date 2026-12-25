using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Drives DormantStoneGuardian's SadMouthOverlay Animator based on Player proximity,
/// with hysteresis to avoid boundary flickering, optional natural speaking pauses,
/// soft face Light2D brightening, and UnityEvent hooks for dialogue/subtitles.
/// </summary>
public class DormantStoneProximityTalk : MonoBehaviour
{
    private static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");

    [Header("Proximity Settings")]
    [SerializeField] private float talkRadius = 5.5f;
    [SerializeField] private float stopMargin = 0.6f;

    [Header("Speech Cadence")]
    [SerializeField] private bool useNaturalPauses = true;
    [SerializeField] private Vector2 burstDurationRange = new Vector2(0.8f, 1.6f);
    [SerializeField] private Vector2 pauseDurationRange = new Vector2(0.25f, 0.45f);

    [Header("References")]
    [SerializeField] private Animator mouthAnimator;
    [SerializeField] private Light2D faceLight;
    [SerializeField] private float idleLightIntensity = 0.35f;
    [SerializeField] private float talkLightIntensity = 0.70f;
    [SerializeField] private float lightFadeSpeed = 4.5f;

    [Header("Audio & Bilingual Whisper")]
    [SerializeField] private DialogueLineData whisperDialogue;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip whisperClip;

    [Header("Events")]
    public UnityEvent onPlayerEnterTalkRange;
    public UnityEvent onPlayerExitTalkRange;

    private Transform playerTransform;
    private bool inTalkRange;
    private bool isBurstSpeaking;
    private float cadenceTimer;

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }

        if (faceLight != null)
        {
            faceLight.intensity = idleLightIntensity;
        }

        SetMouthTalking(false);
    }

    private void OnDisable()
    {
        inTalkRange = false;
        isBurstSpeaking = false;
        SetMouthTalking(false);
        if (faceLight != null)
        {
            faceLight.intensity = idleLightIntensity;
        }
    }

    private void Update()
    {
        if (playerTransform == null)
        {
            return;
        }

        float dist = Vector2.Distance(
            new Vector2(transform.position.x, transform.position.y),
            new Vector2(playerTransform.position.x, playerTransform.position.y));

        if (!inTalkRange && dist <= talkRadius)
        {
            inTalkRange = true;
            isBurstSpeaking = true;
            cadenceTimer = Random.Range(burstDurationRange.x, burstDurationRange.y);
            if (whisperDialogue != null)
            {
                PlayWhisper();
            }
            else
            {
                SetMouthTalking(true);
                PlayWhisperIfAssigned();
            }
            onPlayerEnterTalkRange?.Invoke();
        }
        else if (inTalkRange && dist > talkRadius + stopMargin)
        {
            inTalkRange = false;
            isBurstSpeaking = false;
            if (whisperDialogue != null && DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying)
            {
                DialogueManager.Instance.StopDialogue();
            }
            SetMouthTalking(false);
            onPlayerExitTalkRange?.Invoke();
        }

        if (inTalkRange && whisperDialogue != null)
        {
            bool playingVoice = DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying;
            isBurstSpeaking = playingVoice;
            SetMouthTalking(playingVoice);
        }
        else if (inTalkRange && useNaturalPauses)
        {
            cadenceTimer -= Time.deltaTime;
            if (cadenceTimer <= 0f)
            {
                isBurstSpeaking = !isBurstSpeaking;
                cadenceTimer = isBurstSpeaking
                    ? Random.Range(burstDurationRange.x, burstDurationRange.y)
                    : Random.Range(pauseDurationRange.x, pauseDurationRange.y);

                SetMouthTalking(isBurstSpeaking);
                if (isBurstSpeaking)
                {
                    PlayWhisperIfAssigned();
                }
            }
        }

        if (faceLight != null)
        {
            float targetInt = (inTalkRange && isBurstSpeaking) ? talkLightIntensity : idleLightIntensity;
            faceLight.intensity = Mathf.MoveTowards(faceLight.intensity, targetInt, lightFadeSpeed * Time.deltaTime);
        }
    }

    /// <summary>
    /// Plays the assigned bilingual whisperDialogue via DialogueManager and syncs SadMouthOverlay.
    /// </summary>
    public void PlayWhisper()
    {
        if (whisperDialogue == null)
        {
            SetMouthTalking(true);
            PlayWhisperIfAssigned();
            return;
        }

        SetMouthTalking(true);
        DialogueManager.Instance.PlayWhisper(whisperDialogue, () =>
        {
            isBurstSpeaking = false;
            SetMouthTalking(false);
        });
    }

    private void SetMouthTalking(bool talking)
    {
        if (mouthAnimator != null)
        {
            mouthAnimator.SetBool(IsTalkingHash, talking);
        }
    }

    private void PlayWhisperIfAssigned()
    {
        if (audioSource != null && whisperClip != null)
        {
            audioSource.pitch = Random.Range(0.92f, 1.05f);
            audioSource.PlayOneShot(whisperClip, 0.55f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.75f, 0.92f, 1f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, talkRadius);
        Gizmos.color = new Color(0.75f, 0.92f, 1f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, talkRadius + stopMargin);
    }
}
