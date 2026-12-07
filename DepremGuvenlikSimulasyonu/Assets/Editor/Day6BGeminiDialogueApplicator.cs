using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Dialogue;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 6B: DialogueManager bileşenini yerel localhost Gemini ara sunucusuna bağlar.
    /// API anahtarı Unity içinde saklanmaz; yalnızca yerel ara sunucunun GEMINI_API_KEY ortam değişkeninden okunur.
    /// </summary>
    public static class Day6BGeminiDialogueApplicator
    {
        private const string MenuPath = "Deprem Simulasyonu/6B - Gemini Yerel LLM Baglantisini Uygula (Kaydetmeden)";
        private const string DefaultLocalProxyUrl = "http://127.0.0.1:5088/api/dialogue";

        [MenuItem(MenuPath)]
        public static void ApplyDay6BGeminiMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Day6BGeminiDialogueApplicator] Play Mode açıkken çalıştırılamaz.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[Day6BGeminiDialogueApplicator] Geçerli bir açık sahne bulunamadı.");
                return;
            }

            DialogueManager dm = Object.FindObjectOfType<DialogueManager>();
            if (dm == null)
            {
                Debug.LogWarning("[Day6BGeminiDialogueApplicator] Sahnede DialogueManager bulunamadı. Önce 5. Gün menüsünü çalıştırın.");
                return;
            }

            Undo.RecordObject(dm, "Configure 6B Gemini Local Proxy");
            dm.ConfigureLocalGeminiProxy(true, DefaultLocalProxyUrl, 10, 12);
            EditorUtility.SetDirty(dm);
            EditorSceneManager.MarkSceneDirty(activeScene);

            Debug.Log(
                "[Day6BGeminiDialogueApplicator] 6B yerel Gemini ara sunucu bağlantısı yapılandırıldı (http://127.0.0.1:5088/api/dialogue). " +
                "API anahtarı Unity'de saklanmaz; sunucuyu başlatmadan önce GEMINI_API_KEY ortam değişkenini tanımlayın. Sunucu kapalıysa otomatik olarak OfflineDialogueService devreye girer.");
        }
    }
}
