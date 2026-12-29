using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum VoiceLanguage
{
    Tamil = 0,
    English = 1
}

/// <summary>
/// Persistent singleton managing bilingual (Tamil default / English ready) voice-over clips,
/// unscaled PlayAndWait with click/Space/E skip, and selective cavern reverb for S1_Voice/Stone lines.
/// Auto-bootstraps from Resources/VoiceManager before any scene loads.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class VoiceManager : MonoBehaviour
{
    [Serializable]
    public class VoiceEntry
    {
        public string lineId;
        public AudioClip taClip;
        public AudioClip enClip;
    }

    private static VoiceManager instance;
    public static VoiceManager Instance
    {
        get
        {
            if (instance == null)
            {
                EnsureInitialized();
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapOnLoad()
    {
        EnsureInitialized();
    }

    private static void EnsureInitialized()
    {
        if (instance != null) return;

        instance = FindFirstObjectByType<VoiceManager>();
        if (instance != null) return;

        VoiceManager prefab = Resources.Load<VoiceManager>("VoiceManager");
        if (prefab != null)
        {
            instance = Instantiate(prefab);
            instance.name = "VoiceManager";
            DontDestroyOnLoad(instance.gameObject);
        }
        else
        {
            Debug.LogError("[VoiceManager] Resources/VoiceManager.prefab not found! Creating empty fallback.");
            GameObject go = new GameObject("VoiceManager");
            instance = go.AddComponent<VoiceManager>();
            DontDestroyOnLoad(go);
        }
    }

    [Header("Language Settings")]
    public VoiceLanguage currentLanguage = VoiceLanguage.Tamil;
    public bool fallbackToTamilIfMissing = true;
    public bool stopVoiceOnSceneLoad = true;

    [Header("Voice Clips")]
    [SerializeField] private List<VoiceEntry> entries = new List<VoiceEntry>();

    [Header("Cavern Reverb")]
    [SerializeField] private AudioReverbFilter reverbFilter;

    private AudioSource voiceSource;
    private readonly Dictionary<string, VoiceEntry> lookup = new Dictionary<string, VoiceEntry>(StringComparer.OrdinalIgnoreCase);
    private bool skipRequested;

    public bool IsPlaying => voiceSource != null && voiceSource.isPlaying;

    private static readonly HashSet<string> CavernReverbIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "S1_Voice_01",
        "S1_Stone_01",
        "S1_Stone_02"
    };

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

        voiceSource = GetComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.spatialBlend = 0f;
        voiceSource.panStereo = 0f;
        voiceSource.bypassEffects = false;

        if (reverbFilter == null)
        {
            reverbFilter = GetComponent<AudioReverbFilter>();
            if (reverbFilter == null)
            {
                reverbFilter = gameObject.AddComponent<AudioReverbFilter>();
            }
        }
        reverbFilter.reverbPreset = AudioReverbPreset.Cave;
        reverbFilter.enabled = false;

        RebuildLookup();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        LanguageManager.OnAudioLanguageChanged += HandleLanguageManagerChanged;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        LanguageManager.OnAudioLanguageChanged -= HandleLanguageManagerChanged;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (stopVoiceOnSceneLoad)
        {
            StopVoice();
        }
    }

    private void HandleLanguageManagerChanged(GameLanguage lang)
    {
        currentLanguage = lang == GameLanguage.Tamil ? VoiceLanguage.Tamil : VoiceLanguage.English;
    }

    private void RebuildLookup()
    {
        lookup.Clear();
        for (int i = 0; i < entries.Count; i++)
        {
            VoiceEntry e = entries[i];
            if (e != null && !string.IsNullOrEmpty(e.lineId) && !lookup.ContainsKey(e.lineId))
            {
                lookup.Add(e.lineId, e);
            }
        }
    }

    public AudioClip GetClip(string lineId)
    {
        if (string.IsNullOrEmpty(lineId))
        {
            Debug.LogError("[VoiceManager] GetClip called with empty lineId.");
            return null;
        }
        if (lookup.Count == 0 && entries.Count > 0) RebuildLookup();
        if (!lookup.TryGetValue(lineId, out VoiceEntry entry))
        {
            Debug.LogError($"[VoiceManager] Missing lineId '{lineId}' in entries (count={entries.Count}).");
            return null;
        }

        AudioClip clip = currentLanguage == VoiceLanguage.Tamil ? entry.taClip : entry.enClip;
        if (clip == null && fallbackToTamilIfMissing)
        {
            clip = entry.taClip;
        }
        if (clip == null)
        {
            Debug.LogError($"[VoiceManager] No AudioClip assigned for lineId '{lineId}' (lang={currentLanguage}).");
        }
        return clip;
    }

    /// <summary>
    /// Plays the clip for lineId non-blocking and returns its length in seconds (0 if missing).
    /// </summary>
    public float PlayLine(string lineId, float volume = 1f)
    {
        AudioClip clip = GetClip(lineId);
        if (clip == null || voiceSource == null)
        {
            return 0f;
        }

        if (reverbFilter != null)
        {
            reverbFilter.enabled = CavernReverbIds.Contains(lineId);
        }

        voiceSource.Stop();
        voiceSource.spatialBlend = 0f;
        voiceSource.panStereo = 0f;
        voiceSource.clip = clip;
        voiceSource.volume = Mathf.Clamp01(volume);
        voiceSource.Play();

        Debug.Log($"[VoiceManager] PLAY lineId={lineId} clip={clip.name} lang={currentLanguage} len={clip.length:F2}s source={voiceSource.gameObject.name} spatialBlend={voiceSource.spatialBlend}");
        return clip.length;
    }

    /// <summary>
    /// Plays lineId and waits (unscaled time) until finished + extraHoldSeconds, supporting Space/E/click skip.
    /// </summary>
    public IEnumerator PlayAndWait(string lineId, float extraHoldSeconds = 0.25f, float volume = 1f)
    {
        skipRequested = false;
        float len = PlayLine(lineId, volume);
        if (len <= 0f)
        {
            yield break;
        }

        yield return null;

        while (IsPlaying && !skipRequested)
        {
            if (WasSkipPressed())
            {
                skipRequested = true;
                break;
            }
            yield return null;
        }

        if (skipRequested)
        {
            StopVoice();
            yield break;
        }

        float hold = Mathf.Max(0f, extraHoldSeconds);
        float elapsed = 0f;
        while (elapsed < hold && !skipRequested)
        {
            if (WasSkipPressed())
            {
                skipRequested = true;
                break;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (reverbFilter != null)
        {
            reverbFilter.enabled = false;
        }
    }

    public void SkipCurrentLine()
    {
        skipRequested = true;
        StopVoice();
    }

    public void StopVoice()
    {
        if (voiceSource != null)
        {
            voiceSource.Stop();
        }
        if (reverbFilter != null)
        {
            reverbFilter.enabled = false;
        }
    }

    private static bool WasSkipPressed()
    {
        if (Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
        {
            return true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))
        {
            return true;
        }
#endif
        return false;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Load Clips From TA & EN Folders")]
    public void AutoLoadClipsFromFolders()
    {
        var map = new Dictionary<string, VoiceEntry>(StringComparer.OrdinalIgnoreCase);

        void ScanFolder(string folder, bool isTamil)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                string id = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!map.TryGetValue(id, out VoiceEntry entry))
                {
                    entry = new VoiceEntry { lineId = id };
                    map.Add(id, entry);
                }
                if (isTamil) entry.taClip = clip;
                else entry.enClip = clip;
            }
        }

        ScanFolder("Assets/Audio/Voice/TA", true);
        ScanFolder("Assets/Audio/Voice/EN", false);

        entries = new List<VoiceEntry>(map.Values);
        entries.Sort((a, b) => string.Compare(a.lineId, b.lineId, StringComparison.OrdinalIgnoreCase));
        RebuildLookup();
        EditorUtility.SetDirty(this);
    }
#endif
}
