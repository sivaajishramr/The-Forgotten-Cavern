using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sleek boss health bar overlay with smooth fill lerp and CanvasGroup fade in/out.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BossHealthBarUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text bossNameText;
    [SerializeField] private float fillLerpSpeed = 5f;
    [SerializeField] private float fadeDuration = 0.35f;

    private float targetFill = 1f;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    private void Update()
    {
        if (fillImage != null && !Mathf.Approximately(fillImage.fillAmount, targetFill))
        {
            fillImage.fillAmount = Mathf.Lerp(fillImage.fillAmount, targetFill, Time.deltaTime * fillLerpSpeed);
        }
    }

    public void Show(string bossName, float normalizedHealth)
    {
        if (bossNameText != null && !string.IsNullOrEmpty(bossName))
        {
            bossNameText.text = bossName;
        }
        targetFill = Mathf.Clamp01(normalizedHealth);
        if (fillImage != null) fillImage.fillAmount = targetFill;
        StartFade(1f);
    }

    public void UpdateHealth(float normalizedHealth)
    {
        targetFill = Mathf.Clamp01(normalizedHealth);
    }

    public void Hide()
    {
        StartFade(0f);
    }

    private void StartFade(float targetAlpha)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha));
    }

    private IEnumerator FadeRoutine(float targetAlpha)
    {
        float start = canvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }
        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }
}
