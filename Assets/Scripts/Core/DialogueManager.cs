using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

/// <summary>
/// Plays bilingual (English / Tamil) DialogueLineData sequences with a dedicated 2D Voice AudioSource,
/// live mid-line language switching, voice-synced typewriter text, Space/E skip, and optional Player input locking.
/// </summary>
public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("Audio")]
    [SerializeField] private AudioSource voiceAudioSource;
    [SerializeField] private AudioMixerGroup voiceMixerGroup;
    [Range(0f, 1f)] [SerializeField] private float voiceVolume = 1f;

    [Header("Dialogue UI (Optional for Voice-Only Whispers)")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private GameObject advancePrompt;

    [Header("Typewriter Settings")]
    [SerializeField] private float defaultCharsPerSecond = 34f;
    [SerializeField] private float blipInterval = 0.065f;

    public bool IsPlaying { get; private set; }

    private Coroutine sequenceRoutine;
    private DialogueLineData.DialogueEntry activeEntry;
    private bool skipRequested;
    private bool languageSwitchedMidLine;
    private bool isPlayerLocked;

    private PlayerMovement playerMovement;
    private PlayerAttack playerAttack;
    private PlayerDash playerDash;
    private PlayerGrapple playerGrapple;
    private Rigidbody2D playerRb;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (voiceAudioSource == null)
        {
            voiceAudioSource = gameObject.AddComponent<AudioSource>();
        }
        voiceAudioSource.spatialBlend = 0f;
        voiceAudioSource.playOnAwake = false;
        voiceAudioSource.volume = voiceVolume;
        if (voiceMixerGroup != null)
        {
            voiceAudioSource.outputAudioMixerGroup = voiceMixerGroup;
        }

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        LanguageManager.OnAudioLanguageChanged += HandleAudioLanguageChanged;
    }

    private void OnDisable()
    {
        LanguageManager.OnAudioLanguageChanged -= HandleAudioLanguageChanged;
        if (isPlayerLocked)
        {
            SetPlayerLocked(false);
        }
    }

    private void Update()
    {
        if (!IsPlaying)
        {
            return;
        }

        bool advancePressed = false;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame)
            {
                advancePressed = true;
            }
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!advancePressed && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)))
        {
            advancePressed = true;
        }
#endif
        if (advancePressed)
        {
            skipRequested = true;
        }
    }

    public void SetVoiceVolume(float volume)
    {
        voiceVolume = Mathf.Clamp01(volume);
        if (voiceAudioSource != null)
        {
            voiceAudioSource.volume = voiceVolume;
        }
    }

    public void PlaySequence(DialogueLineData data, bool lockPlayerInput = true, bool showUI = true, Action onComplete = null)
    {
        if (data == null || data.entries == null || data.entries.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        StopDialogue();
        sequenceRoutine = StartCoroutine(RunSequenceRoutine(data, lockPlayerInput, showUI, onComplete));
    }

    public void PlayWhisper(DialogueLineData data, Action onComplete = null)
    {
        PlaySequence(data, false, false, onComplete);
    }

    public void StopDialogue()
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        if (voiceAudioSource != null)
        {
            voiceAudioSource.Stop();
        }

        activeEntry = null;
        IsPlaying = false;
        skipRequested = false;

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }

        if (isPlayerLocked)
        {
            SetPlayerLocked(false);
        }
    }

    private void HandleAudioLanguageChanged(GameLanguage newLang)
    {
        if (!IsPlaying || activeEntry == null || voiceAudioSource == null)
        {
            return;
        }

        voiceAudioSource.Stop();
        AudioClip newClip = activeEntry.GetVoiceClip(newLang);
        if (newClip != null)
        {
            voiceAudioSource.clip = newClip;
            voiceAudioSource.Play();
        }
        languageSwitchedMidLine = true;
    }

    private IEnumerator RunSequenceRoutine(DialogueLineData data, bool lockPlayerInput, bool showUI, Action onComplete)
    {
        IsPlaying = true;
        if (lockPlayerInput) SetPlayerLocked(true);
        if (showUI && dialoguePanel != null) dialoguePanel.SetActive(true);

        for (int i = 0; i < data.entries.Count; i++)
        {
            DialogueLineData.DialogueEntry entry = data.entries[i];
            activeEntry = entry;
            skipRequested = false;
            languageSwitchedMidLine = false;

            GameLanguage audioLang = LanguageManager.Instance.AudioLanguage;
            GameLanguage subLang = LanguageManager.Instance.SubtitleLanguage;

            string speaker = entry.GetSpeaker(subLang);
            string fullText = entry.GetText(subLang) ?? string.Empty;

            if (showUI)
            {
                if (speakerText != null) speakerText.text = speaker;
                if (bodyText != null) bodyText.text = string.Empty;
                if (advancePrompt != null) advancePrompt.SetActive(false);
            }

            AudioClip clip = entry.GetVoiceClip(audioLang);
            if (clip == null && VoiceManager.Instance != null && !string.IsNullOrEmpty(entry.lineId))
            {
                clip = VoiceManager.Instance.GetClip(entry.lineId);
            }
            bool hasVoiceClip = clip != null;
            if (hasVoiceClip)
            {
                voiceAudioSource.clip = clip;
                voiceAudioSource.Play();
            }

            // Typewriter synced softly to clip length (or fixed char/sec with blips if unvoiced)
            float textDuration = fullText.Length > 0
                ? (hasVoiceClip ? Mathf.Max(0.4f, clip.length * 0.85f) : fullText.Length / Mathf.Max(1f, defaultCharsPerSecond))
                : 0f;

            float elapsed = 0f;
            float blipTimer = 0f;

            if (showUI && bodyText != null && fullText.Length > 0)
            {
                while (elapsed < textDuration && !skipRequested)
                {
                    elapsed += Time.deltaTime;
                    int charCount = Mathf.Clamp(Mathf.FloorToInt((elapsed / textDuration) * fullText.Length), 0, fullText.Length);
                    bodyText.text = fullText.Substring(0, charCount);

                    if (!hasVoiceClip && entry.fallbackVoiceBlip != null)
                    {
                        blipTimer -= Time.deltaTime;
                        if (blipTimer <= 0f)
                        {
                            blipTimer = blipInterval;
                            voiceAudioSource.PlayOneShot(entry.fallbackVoiceBlip, 0.35f * voiceVolume);
                        }
                    }
                    yield return null;
                }
                bodyText.text = fullText;
            }
            else if (!hasVoiceClip && entry.fallbackVoiceBlip != null)
            {
                voiceAudioSource.PlayOneShot(entry.fallbackVoiceBlip, 0.45f * voiceVolume);
            }

            // Wait for voice clip completion (handles mid-line language switch cleanly)
            while (!skipRequested && voiceAudioSource.isPlaying)
            {
                yield return null;
            }

            if (languageSwitchedMidLine)
            {
                languageSwitchedMidLine = false;
                while (!skipRequested && voiceAudioSource.isPlaying)
                {
                    yield return null;
                }
            }

            if (showUI && advancePrompt != null) advancePrompt.SetActive(true);

            // Brief hold after voice/text finishes (or skip immediately)
            float holdTimer = 0f;
            float holdDur = Mathf.Max(0f, entry.extraHoldSeconds);
            while (!skipRequested && holdTimer < holdDur)
            {
                holdTimer += Time.deltaTime;
                yield return null;
            }

            voiceAudioSource.Stop();
        }

        activeEntry = null;
        IsPlaying = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (lockPlayerInput) SetPlayerLocked(false);

        sequenceRoutine = null;
        onComplete?.Invoke();
    }

    private void SetPlayerLocked(bool locked)
    {
        isPlayerLocked = locked;
        if (playerMovement == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                playerMovement = p.GetComponent<PlayerMovement>();
                playerAttack = p.GetComponent<PlayerAttack>();
                playerDash = p.GetComponent<PlayerDash>();
                playerGrapple = p.GetComponent<PlayerGrapple>();
                playerRb = p.GetComponent<Rigidbody2D>();
            }
        }

        if (playerMovement != null) playerMovement.enabled = !locked;
        if (playerAttack != null) playerAttack.enabled = !locked;
        if (playerDash != null) playerDash.enabled = !locked;
        if (playerGrapple != null) playerGrapple.enabled = !locked;

        if (locked && playerRb != null)
        {
            playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
        }
    }
}
