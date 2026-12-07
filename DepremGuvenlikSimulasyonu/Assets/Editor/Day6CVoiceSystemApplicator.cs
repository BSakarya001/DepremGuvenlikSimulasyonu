using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Dialogue;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 6C: Türkçe Mikrofon (STT) ve Sesli Konuşan Nesneler (TTS) sistemini mevcut Dialogue_System_Root
    /// üzerine tahribatsız ve idempotent olarak ekler. AudioSource, yönetici, Canvas veya EventSystem çoğalmaz.
    /// </summary>
    public static class Day6CVoiceSystemApplicator
    {
        private const string MenuPath = "Deprem Simulasyonu/6C - Mikrofon ve Sesli Konusma Sistemini Uygula (Kaydetmeden)";
        private const string TranscribeUrl = "http://127.0.0.1:5088/api/speech/transcribe";
        private const string SynthesizeUrl = "http://127.0.0.1:5088/api/speech/synthesize";

        [MenuItem(MenuPath)]
        public static void ApplyDay6CVoiceMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Day6CVoiceSystemApplicator] Play Mode açıkken çalıştırılamaz.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[Day6CVoiceSystemApplicator] Geçerli bir açık sahne bulunamadı.");
                return;
            }

            DialogueManager dm = Object.FindObjectOfType<DialogueManager>();
            if (dm == null)
            {
                Debug.LogWarning("[Day6CVoiceSystemApplicator] Sahnede DialogueManager bulunamadı. Önce 5. Gün menüsünü çalıştırın.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("6C - Mikrofon ve Sesli Konusma Sistemini Uygula");

            // Tekil GeminiSpeechService ve tekil AudioSource kurulumu
            GeminiSpeechService speech = Object.FindObjectOfType<GeminiSpeechService>();
            if (speech == null)
            {
                speech = Undo.AddComponent<GeminiSpeechService>(dm.gameObject);
            }

            AudioSource src = speech.GetComponent<AudioSource>();
            if (src == null)
            {
                src = Undo.AddComponent<AudioSource>(speech.gameObject);
            }
            Undo.RecordObject(src, "Configure Speech AudioSource");
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 0.92f;
            EditorUtility.SetDirty(src);

            Undo.RecordObject(speech, "Configure GeminiSpeechService");
            speech.ConfigureEndpoints(TranscribeUrl, SynthesizeUrl);
            EditorUtility.SetDirty(speech);

            // EventSystem tekilliğini koru
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
                Undo.AddComponent<EventSystem>(esObj);
                Undo.AddComponent<StandaloneInputModule>(esObj);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);

            Debug.Log(
                "[Day6CVoiceSystemApplicator] 6C Mikrofon ve Sesli Konuşma sistemi uygulandı (sahne otomatik kaydedilmedi). " +
                "Uç noktalar: /api/speech/transcribe (3 RPM) ve /api/speech/synthesize (3 RPM + önbellek). " +
                "Not: 1. deneyimde kapalı, 2. deneyimde etkindir.");
        }
    }
}
