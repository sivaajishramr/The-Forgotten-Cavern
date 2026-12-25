using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically enforces lean Mono Vorbis (70% quality, CompressedInMemory)
/// on all voice clips imported under Assets/Audio/Voice/EN/ or Assets/Audio/Voice/TA/.
/// </summary>
public class VoiceClipImportPostprocessor : AssetPostprocessor
{
    private const string VoiceFolderPrefix = "Assets/Audio/Voice/";

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(VoiceFolderPrefix))
        {
            return;
        }

        AudioImporter importer = (AudioImporter)assetImporter;
        importer.forceToMono = true;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.70f;
        importer.defaultSampleSettings = settings;
    }

    [MenuItem("Tools/Voice Audio/Reimport All Voice Clips (Mono Vorbis 70%)")]
    public static void ReimportAllVoiceClips()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Voice" });
        int count = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) continue;

            importer.forceToMono = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.70f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            count++;
        }
        Debug.Log($"[VoiceClipImportPostprocessor] Reimported {count} voice clips as Mono Vorbis 70%.");
    }
}
