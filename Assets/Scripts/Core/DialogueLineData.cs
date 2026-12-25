using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewDialogueSequence", menuName = "Forgotten Cavern/Dialogue Line Data")]
public class DialogueLineData : ScriptableObject
{
    [System.Serializable]
    public class DialogueEntry
    {
        public string lineId = "S1_Line_01";

        [Header("Speaker")]
        public string speakerNameEN = "Speaker";
        public string speakerNameTA = "Speaker";

        [Header("Text")]
        [TextArea(2, 5)] public string textEN;
        [TextArea(2, 5)] public string textTA;

        [Header("Voice Audio")]
        public AudioClip voiceClipEN;
        public AudioClip voiceClipTA;
        public AudioClip fallbackVoiceBlip;

        [Header("Timing")]
        public float extraHoldSeconds = 0.25f;

        public AudioClip GetVoiceClip(GameLanguage lang)
        {
            return lang == GameLanguage.Tamil ? voiceClipTA : voiceClipEN;
        }

        public string GetText(GameLanguage lang)
        {
            if (lang == GameLanguage.Tamil && !string.IsNullOrEmpty(textTA))
            {
                return textTA;
            }
            return textEN;
        }

        public string GetSpeaker(GameLanguage lang)
        {
            if (lang == GameLanguage.Tamil && !string.IsNullOrEmpty(speakerNameTA))
            {
                return speakerNameTA;
            }
            return speakerNameEN;
        }
    }

    public List<DialogueEntry> entries = new List<DialogueEntry>();
}
