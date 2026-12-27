using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Plays an ordered list of VoiceManager line IDs with per-line hold gaps,
/// click/Space/E skip support, and optional trigger-on-enter.
/// </summary>
public class SceneVoiceSequence : MonoBehaviour
{
    [Serializable]
    public struct LineStep
    {
        public string lineId;
        public float extraHoldSeconds;
    }

    [SerializeField] private bool triggerOnceOnPlayerEnter = true;
    [SerializeField] private List<LineStep> steps = new List<LineStep>();
    public UnityEvent onSequenceComplete;

    private bool hasTriggered;
    private Coroutine playRoutine;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!triggerOnceOnPlayerEnter || hasTriggered || !other.CompareTag("Player"))
        {
            return;
        }
        hasTriggered = true;
        PlaySequence();
    }

    public void PlaySequence()
    {
        if (playRoutine != null) StopCoroutine(playRoutine);
        playRoutine = StartCoroutine(RunSequence());
    }

    public void StopSequence()
    {
        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }
        if (VoiceManager.Instance != null)
        {
            VoiceManager.Instance.StopVoice();
        }
    }

    private IEnumerator RunSequence()
    {
        for (int i = 0; i < steps.Count; i++)
        {
            yield return VoiceManager.Instance.PlayAndWait(steps[i].lineId, steps[i].extraHoldSeconds);
        }
        playRoutine = null;
        onSequenceComplete?.Invoke();
    }
}
