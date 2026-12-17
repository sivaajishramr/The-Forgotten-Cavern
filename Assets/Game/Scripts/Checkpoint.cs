using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Updates the player's respawn checkpoint when entered and optionally displays
/// a glowing cyan "CHECKPOINT" notification on the HUD canvas.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Color activatedColor = new Color(0.4f, 1f, 0.7f, 1f);
    [SerializeField] private bool showNotification = true;
    [SerializeField] private bool isStartingCheckpoint = false;

    [Header("Notification Timing")]
    [SerializeField] private float fadeInDuration = 0.25f;
    [SerializeField] private float holdDuration = 1.5f;
    [SerializeField] private float fadeOutDuration = 0.5f;

    public UnityEvent OnActivated;

    private static readonly Color CoreWhiteCyan = new Color(0.878f, 0.980f, 1.000f, 1f); // #E0FAFF
    private static readonly Color GlowCyan = new Color(0.173f, 0.910f, 0.961f, 0.85f);   // #2CE8F5

    private static Checkpoint activeCheckpoint;
    private static TextMeshProUGUI notificationText;
    private static CanvasGroup notificationCanvasGroup;
    private static Coroutine notificationCoroutine;

    private bool isActivated;

    private void Start()
    {
        if (isStartingCheckpoint)
        {
            isActivated = true;
            activeCheckpoint = this;

            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null && playerObj.TryGetComponent<PlayerHealth>(out var playerHealth))
            {
                playerHealth.SetCheckpoint(transform.position);
            }
        }
    }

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

        if (activeCheckpoint == this)
        {
            return;
        }

        activeCheckpoint = this;
        playerHealth.SetCheckpoint(transform.position);

        if (isActivated)
        {
            if (showNotification)
            {
                ShowCheckpointNotification();
            }
            return;
        }

        isActivated = true;

        if (TryGetComponent<SpriteRenderer>(out var sr) && sr.enabled && sr.color.a > 0f)
        {
            sr.color = activatedColor;
        }

        if (showNotification)
        {
            ShowCheckpointNotification();
        }

        OnActivated?.Invoke();
    }

    private void ShowCheckpointNotification()
    {
        EnsureNotificationUI();
        if (notificationText == null || notificationCanvasGroup == null)
        {
            return;
        }

        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }

        notificationCoroutine = StartCoroutine(AnimateNotificationRoutine());
    }

    private static void EnsureNotificationUI()
    {
        if (notificationText != null && notificationCanvasGroup != null)
        {
            return;
        }

        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            return;
        }

        var go = new GameObject("CheckpointNotificationText", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas.transform, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.78f);
        rect.anchorMax = new Vector2(0.5f, 0.78f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(520f, 90f);
        rect.anchoredPosition = Vector2.zero;

        notificationCanvasGroup = go.GetComponent<CanvasGroup>();
        notificationCanvasGroup.alpha = 0f;
        notificationCanvasGroup.blocksRaycasts = false;
        notificationCanvasGroup.interactable = false;

        notificationText = go.AddComponent<TextMeshProUGUI>();
        notificationText.text = "CHECKPOINT";
        notificationText.alignment = TextAlignmentOptions.Center;
        notificationText.fontSize = 44f;
        notificationText.fontStyle = FontStyles.Bold;
        notificationText.characterSpacing = 8f;
        notificationText.color = CoreWhiteCyan;
        notificationText.outlineWidth = 0.22f;
        notificationText.outlineColor = GlowCyan;
        notificationText.raycastTarget = false;
    }

    private IEnumerator AnimateNotificationRoutine()
    {
        notificationText.gameObject.SetActive(true);
        notificationCanvasGroup.alpha = 0f;

        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            notificationCanvasGroup.alpha = fadeInDuration > 0f ? Mathf.Clamp01(elapsed / fadeInDuration) : 1f;
            yield return null;
        }
        notificationCanvasGroup.alpha = 1f;

        yield return new WaitForSecondsRealtime(holdDuration);

        elapsed = 0f;
        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            notificationCanvasGroup.alpha = fadeOutDuration > 0f ? 1f - Mathf.Clamp01(elapsed / fadeOutDuration) : 0f;
            yield return null;
        }
        notificationCanvasGroup.alpha = 0f;
        notificationCoroutine = null;
    }
}
