using System;
using UnityEngine;

public enum GameLanguage
{
    English = 0,
    Tamil = 1
}

/// <summary>
/// Persistent bilingual (English / Tamil) language manager storing independent
/// AudioLanguage and SubtitleLanguage preferences in PlayerPrefs.
/// </summary>
public class LanguageManager : MonoBehaviour
{
    private const string AudioPrefKey = "AudioLanguage";
    private const string SubtitlePrefKey = "SubtitleLanguage";

    private static LanguageManager instance;
    public static LanguageManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<LanguageManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("LanguageManager");
                    instance = go.AddComponent<LanguageManager>();
                }
            }
            return instance;
        }
    }

    public static event Action<GameLanguage> OnAudioLanguageChanged;
    public static event Action<GameLanguage> OnSubtitleLanguageChanged;

    public GameLanguage AudioLanguage { get; private set; } = GameLanguage.English;
    public GameLanguage SubtitleLanguage { get; private set; } = GameLanguage.English;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }

        LoadPreferences();
    }

    private void LoadPreferences()
    {
        int audioVal = PlayerPrefs.GetInt(AudioPrefKey, (int)GameLanguage.English);
        int subVal = PlayerPrefs.GetInt(SubtitlePrefKey, (int)GameLanguage.English);

        AudioLanguage = System.Enum.IsDefined(typeof(GameLanguage), audioVal)
            ? (GameLanguage)audioVal
            : GameLanguage.English;

        SubtitleLanguage = System.Enum.IsDefined(typeof(GameLanguage), subVal)
            ? (GameLanguage)subVal
            : GameLanguage.English;
    }

    public void SetAudioLanguage(GameLanguage lang)
    {
        if (AudioLanguage == lang)
        {
            return;
        }

        AudioLanguage = lang;
        PlayerPrefs.SetInt(AudioPrefKey, (int)lang);
        PlayerPrefs.Save();
        OnAudioLanguageChanged?.Invoke(lang);
    }

    public void SetSubtitleLanguage(GameLanguage lang)
    {
        if (SubtitleLanguage == lang)
        {
            return;
        }

        SubtitleLanguage = lang;
        PlayerPrefs.SetInt(SubtitlePrefKey, (int)lang);
        PlayerPrefs.Save();
        OnSubtitleLanguageChanged?.Invoke(lang);
    }
}
