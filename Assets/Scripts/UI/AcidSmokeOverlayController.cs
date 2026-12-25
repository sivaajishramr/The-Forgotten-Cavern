using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Animates drifting, expanding, rotating toxic smoke clouds across the screen when an AcidOoze
/// is latched onto the Player's head. Zero allocations in Update() and skips work when hidden.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class AcidSmokeOverlayController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform[] smokePuffs;

    [Header("Motion Settings")]
    [SerializeField] private float driftAmplitude = 28f;
    [SerializeField] private float scalePulseAmount = 0.12f;
    [SerializeField] private float maxRotationSpeed = 14f;
    [SerializeField] private float alphaFlickerAmount = 0.06f;

    private Vector2[] basePositions;
    private Vector3[] baseScales;
    private float[] phaseOffsets;
    private float[] driftSpeeds;
    private float[] rotSpeeds;
    private float currentTargetAlpha;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        CachePuffs();
        ResetImmediate();
    }

    public void CachePuffs()
    {
        if (smokePuffs == null || smokePuffs.Length == 0)
        {
            Transform container = transform.Find("SmokeClouds");
            if (container != null)
            {
                int count = container.childCount;
                smokePuffs = new RectTransform[count];
                for (int i = 0; i < count; i++)
                {
                    smokePuffs[i] = container.GetChild(i) as RectTransform;
                }
            }
        }

        int n = smokePuffs != null ? smokePuffs.Length : 0;
        basePositions = new Vector2[n];
        baseScales = new Vector3[n];
        phaseOffsets = new float[n];
        driftSpeeds = new float[n];
        rotSpeeds = new float[n];

        for (int i = 0; i < n; i++)
        {
            if (smokePuffs[i] == null) continue;
            basePositions[i] = smokePuffs[i].anchoredPosition;
            baseScales[i] = smokePuffs[i].localScale;
            phaseOffsets[i] = (i * 1.37f) % (Mathf.PI * 2f);
            driftSpeeds[i] = 0.55f + (i % 5) * 0.16f;
            float sign = (i % 2 == 0) ? 1f : -1f;
            rotSpeeds[i] = sign * (maxRotationSpeed * (0.35f + (i % 4) * 0.2f));
        }
    }

    private void Update()
    {
        if (canvasGroup == null || canvasGroup.alpha <= 0.001f || smokePuffs == null)
        {
            return;
        }

        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < smokePuffs.Length; i++)
        {
            RectTransform rt = smokePuffs[i];
            if (rt == null) continue;

            float ph = phaseOffsets[i];
            float sp = driftSpeeds[i];

            float dx = Mathf.Sin(t * sp + ph) * driftAmplitude;
            float dy = Mathf.Cos(t * (sp * 0.78f) + ph * 1.3f) * (driftAmplitude * 0.65f);
            rt.anchoredPosition = new Vector2(basePositions[i].x + dx, basePositions[i].y + dy);

            float scaleFactor = 1f + Mathf.Sin(t * (sp * 0.9f) + ph) * scalePulseAmount;
            rt.localScale = baseScales[i] * scaleFactor;

            rt.Rotate(0f, 0f, rotSpeeds[i] * dt);
        }

        // Subtle living flicker while fully shown (not during fade coroutine)
        if (fadeRoutine == null && currentTargetAlpha > 0.5f)
        {
            float flicker = Mathf.Sin(t * 2.6f) * alphaFlickerAmount;
            canvasGroup.alpha = Mathf.Clamp01(currentTargetAlpha + flicker);
        }
    }

    public void ShowSmoke(float fadeIn = 0.25f)
    {
        currentTargetAlpha = 1f;
        StartFade(1f, fadeIn);
    }

    public void HideSmoke(float fadeOut = 0.6f)
    {
        currentTargetAlpha = 0f;
        StartFade(0f, fadeOut);
    }

    public void ResetImmediate()
    {
        currentTargetAlpha = 0f;
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        SetChildrenActive(false);
    }

    private void SetChildrenActive(bool active)
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.activeSelf != active)
            {
                child.SetActive(active);
            }
        }
    }

    private void StartFade(float targetAlpha, float duration)
    {
        if (canvasGroup == null) return;
        if (targetAlpha > 0.001f)
        {
            SetChildrenActive(true);
        }
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }
        fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha, duration));
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration)
    {
        float startAlpha = canvasGroup.alpha;
        if (duration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            if (targetAlpha <= 0.001f) SetChildrenActive(false);
            fadeRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        if (targetAlpha <= 0.001f) SetChildrenActive(false);
        fadeRoutine = null;
    }
}
