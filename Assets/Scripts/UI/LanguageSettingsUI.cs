using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings panel row for toggling Audio Language (English / Tamil ONLY)
/// and optional Subtitle Language (pending Tamil font shaping).
/// </summary>
public class LanguageSettingsUI : MonoBehaviour
{
    [Header("Audio Language Buttons")]
    [SerializeField] private Button englishAudioButton;
    [SerializeField] private Button tamilAudioButton;
    [SerializeField] private Image englishAudioHighlight;
    [SerializeField] private Image tamilAudioHighlight;

    [Header("Subtitle Language (Optional / Pending Font)")]
    [SerializeField] private Button englishSubButton;
    [SerializeField] private Button tamilSubButton;
    [SerializeField] private bool enableSubtitleToggle = false;

    [Header("Feedback")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip confirmClickClip;

    private static readonly Color ActiveColor = new Color(0.28f, 0.72f, 0.52f, 1f);
    private static readonly Color InactiveColor = new Color(0.18f, 0.22f, 0.24f, 0.9f);

    private void Awake()
    {
        if (englishAudioButton != null)
            englishAudioButton.onClick.AddListener(() => SelectAudioLanguage(GameLanguage.English));
        if (tamilAudioButton != null)
            tamilAudioButton.onClick.AddListener(() => SelectAudioLanguage(GameLanguage.Tamil));

        if (englishSubButton != null)
        {
            englishSubButton.interactable = enableSubtitleToggle;
            englishSubButton.onClick.AddListener(() => SelectSubtitleLanguage(GameLanguage.English));
        }
        if (tamilSubButton != null)
        {
            tamilSubButton.interactable = enableSubtitleToggle;
            tamilSubButton.onClick.AddListener(() => SelectSubtitleLanguage(GameLanguage.Tamil));
        }
    }

    private void OnEnable()
    {
        RefreshVisuals();
    }

    public void SelectAudioLanguage(GameLanguage lang)
    {
        LanguageManager.Instance.SetAudioLanguage(lang);
        RefreshVisuals();
        PlayConfirmSound();
    }

    public void SelectSubtitleLanguage(GameLanguage lang)
    {
        if (!enableSubtitleToggle) return;
        LanguageManager.Instance.SetSubtitleLanguage(lang);
        RefreshVisuals();
        PlayConfirmSound();
    }

    private void RefreshVisuals()
    {
        GameLanguage audioLang = LanguageManager.Instance.AudioLanguage;
        if (englishAudioHighlight != null)
            englishAudioHighlight.color = audioLang == GameLanguage.English ? ActiveColor : InactiveColor;
        if (tamilAudioHighlight != null)
            tamilAudioHighlight.color = audioLang == GameLanguage.Tamil ? ActiveColor : InactiveColor;
    }

    private void PlayConfirmSound()
    {
        if (uiAudioSource != null && confirmClickClip != null)
        {
            uiAudioSource.PlayOneShot(confirmClickClip, 0.6f);
        }
    }
}
