using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Scenario;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 6A: İki Aşamalı Deprem Senaryosu, 100 Puanlık Güvenlik Puanlaması ve Karşılaştırma Ekranını
    /// mevcut sahneye tahribatsız ve idempotent şekilde uygular. Sahneyi otomatik kaydetmez.
    /// </summary>
    public static class Day6ATwoStageScenarioApplicator
    {
        private const string MenuPath = "Deprem Simulasyonu/6A - Iki Asamali Senaryo ve Puanlamayi Uygula (Kaydetmeden)";
        private const string ScenarioRootName = "Scenario_Flow_Root";

        [MenuItem(MenuPath)]
        public static void ApplyDay6AMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Day6ATwoStageScenarioApplicator] Play Mode açıkken sahne kurulumu çalıştırılamaz.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[Day6ATwoStageScenarioApplicator] Geçerli bir açık sahne bulunamadı.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("6A - Iki Asamali Senaryo ve Puanlamayi Uygula");

            // Tekil Scenario_Flow_Root kurulumu (tekrarlı çalıştırmada yönetici çoğalmaz)
            ScenarioFlowManager existingFlow = Object.FindObjectOfType<ScenarioFlowManager>();
            GameObject scenarioRoot = existingFlow != null
                ? existingFlow.gameObject
                : GameObject.Find(ScenarioRootName);

            if (scenarioRoot == null)
            {
                scenarioRoot = new GameObject(ScenarioRootName);
                Undo.RegisterCreatedObjectUndo(scenarioRoot, "Create Scenario_Flow_Root");
            }

            EnsureComponent<ExperienceMetricsTracker>(scenarioRoot);
            EnsureComponent<ScoreManager>(scenarioRoot);
            EnsureComponent<ScoreHudController>(scenarioRoot);
            EnsureComponent<ComparisonResultController>(scenarioRoot);
            EnsureComponent<ScenarioFlowManager>(scenarioRoot);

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
                "[Day6ATwoStageScenarioApplicator] 6A İki Aşamalı Senaryo, Puanlama ve Karşılaştırma sistemi uygulandı (sahne otomatik kaydedilmedi). " +
                "Akış: 1/2 Hazırlıksız Deneyim -> 1. Sonuç Ekranı -> [İkinci Deneyime Geç] -> 2/2 Hazırlıklı & Puanlı Deneyim ([H] Hazırlığımı Tamamladım) -> Nihai Karşılaştırma ([Tekrar Oyna] / [F7]).");
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = Undo.AddComponent<T>(go);
            }
            return comp;
        }
    }
}
