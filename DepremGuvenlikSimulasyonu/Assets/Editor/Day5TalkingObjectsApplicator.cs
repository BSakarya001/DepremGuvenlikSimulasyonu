using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Dialogue;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 5. Gün: Konuşan Nesneler ve Eğitici Diyalog Sistemini mevcut sahneye tahribatsız ve idempotent olarak uygular.
    /// Tekrar çalıştırıldığında yöneticiler, Canvas, EventSystem veya bileşenler çoğalmaz; sahne otomatik kaydedilmez.
    /// </summary>
    public static class Day5TalkingObjectsApplicator
    {
        private const string MenuPath = "Deprem Simulasyonu/5. Gun - Konusan Nesneler Sistemini Uygula (Kaydetmeden)";
        private const string DialogueRootName = "Dialogue_System_Root";

        [MenuItem(MenuPath)]
        public static void ApplyDay5TalkingObjectsMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Day5TalkingObjectsApplicator] Play Mode açıkken sahne kurulumu çalıştırılamaz.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[Day5TalkingObjectsApplicator] Geçerli bir açık sahne bulunamadı.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("5. Gun - Konusan Nesneler Sistemini Uygula");

            // 1. Tekil DialogueManager ve DialogueHudController kurulumu (yinelenen yönetici oluşturmaz)
            DialogueManager existingManager = Object.FindObjectOfType<DialogueManager>();
            GameObject dialogueRoot = existingManager != null
                ? existingManager.gameObject
                : GameObject.Find(DialogueRootName);

            if (dialogueRoot == null)
            {
                dialogueRoot = new GameObject(DialogueRootName);
                Undo.RegisterCreatedObjectUndo(dialogueRoot, "Create Dialogue_System_Root");
            }

            EnsureComponent<DialogueManager>(dialogueRoot);
            EnsureComponent<DialogueHudController>(dialogueRoot);

            // 2. EventSystem kontrolü (varsa yenisini eklemez)
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
                Undo.AddComponent<EventSystem>(esObj);
                Undo.AddComponent<StandaloneInputModule>(esObj);
            }

            // 3. Mevcut sahnedeki konuşan nesnelere DialogueInteractable ekle ve yapılandır
            int configuredCount = 0;

            string[] defaultRiskIds = new[] { "q_why_dangerous", "q_how_secure", "q_during_quake" };
            string[] defaultRiskQuestions = new[]
            {
                "Deprem sırasında neden tehlikelisin?",
                "Seni nasıl güvenli hâle getirebilirim?",
                "Deprem başladığında ne yapmalıyım?"
            };

            if (ConfigureTalkingObject(
                "Wardrobe_Bedroom", "wardrobe_bedroom", "Yatak Odası Gardırobu", "Wardrobe", "Yatak Odası",
                "Merhaba! Duvara sabitlenmezsem deprem sırasında devrilebilir ve yaralanmana neden olabilirim.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Monitor_Bedroom", "monitor_bedroom", "Çalışma Masası Monitörü", "Monitor", "Yatak Odası",
                "Merhaba! Masada sabitlenmeden duruyorum; güçlü sarsıntıda kayıp düşerek yaralanma riski oluşturabilirim.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Television_LivingRoom", "television_livingroom", "Salon Televizyonu", "Television", "Salon",
                "Merhaba! Sabitlenmemiş bir televizyonum. Deprem anında üniteden öne devrilebilir ve kırılabilirim.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Bookshelf_LivingRoom", "bookshelf_livingroom", "Salon Kitaplığı", "Bookshelf", "Salon",
                "Merhaba! Yüksek ve kitaplarla dolu bir kitaplığım. Duvara sabitlenmezsem depremde kolayca devrilebilirim.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Kitchen_UpperCabinet_West", "kitchen_upper_cabinet_west", "Mutfak Üst Dolabı (Batı)", "UpperCabinet", "Mutfak",
                "Merhaba! Baş hizasının üzerinde asılı bir mutfak dolabıyım. Sabitlenmezsem sarsıntıda tehlike oluşturabilirim.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Kitchen_UpperCabinet_SouthLeft", "kitchen_upper_cabinet_south_left", "Mutfak Üst Dolabı (Güney Sol)", "UpperCabinet", "Mutfak",
                "Merhaba! Üst mutfak dolabıyım; duvar bağlantılarım güçlendirilmezse deprem sırasında düşme riski taşırım.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            if (ConfigureTalkingObject(
                "Kitchen_UpperCabinet_SouthRight", "kitchen_upper_cabinet_south_right", "Mutfak Üst Dolabı (Güney Sağ)", "UpperCabinet", "Mutfak",
                "Merhaba! Üst mutfak dolabıyım; deprem öncesinde sabitlenmem ve kapaklarımın güvenceye alınması gerekir.",
                defaultRiskIds, defaultRiskQuestions))
            { configuredCount++; }

            string[] kitIds = new[] { "q_kit_contents", "q_how_secure", "q_during_quake" };
            string[] kitQuestions = new[]
            {
                "İçinde neler bulunmalı?",
                "Seni nasıl hazır tutmalıyım?",
                "Deprem başladığında ne yapmalıyım?"
            };

            if (ConfigureTalkingObject(
                "EarthquakeKit_Backpack", "earthquake_kit_backpack", "Deprem Çantası", "EarthquakeKit", "Giriş",
                "Merhaba! Ben acil durum deprem çantasıyım. Deprem öncesinde beni inceleyip hazırlamalısın; ancak sarsıntı anında benim için koşma!",
                kitIds, kitQuestions))
            { configuredCount++; }

            string[] doorIds = new[] { "q_evacuation", "q_how_secure", "q_during_quake" };
            string[] doorQuestions = new[]
            {
                "Deprem sonrası ne zaman tahliye olmalıyım?",
                "Çıkış yolunu nasıl güvenli tutabilirim?",
                "Deprem başladığında ne yapmalıyım?"
            };

            if (ConfigureTalkingObject(
                "Door_4_MainExit", "door_4_main_exit", "Ana Çıkış Kapısı", "MainExitDoor", "Giriş",
                "Merhaba! Ben ana çıkış kapısıyım. Sarsıntı sırasında dışarı koşmamalısın; önümü açık tut ve sarsıntı bitince güvenli şekilde tahliye ol.",
                doorIds, doorQuestions))
            { configuredCount++; }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);

            Debug.Log(string.Format(
                "[Day5TalkingObjectsApplicator] 5. Gün Konuşan Nesneler sistemi uygulandı (sahne otomatik kaydedilmedi). " +
                "Yapılandırılan konuşan nesne: {0}/9. Kontroller: [E] Etkileşim/Sabitleme, [F] Konuş, [ESC] Kapat, [F6] Deprem, [F7] Sıfırla.",
                configuredCount));
        }

        private static bool ConfigureTalkingObject(
            string sceneObjectName,
            string objectId,
            string displayName,
            string category,
            string roomName,
            string greeting,
            string[] questionIds,
            string[] questionTexts)
        {
            GameObject go = GameObject.Find(sceneObjectName);
            if (go == null)
            {
                Debug.LogWarning(string.Format("[Day5TalkingObjectsApplicator] Sahnede bulunamadı: {0}", sceneObjectName));
                return false;
            }

            DialogueInteractable comp = EnsureComponent<DialogueInteractable>(go);
            Undo.RecordObject(comp, "Configure DialogueInteractable");
            comp.ConfigureDialogueProfile(objectId, displayName, category, roomName, greeting, questionIds, questionTexts);
            EditorUtility.SetDirty(comp);
            return true;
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
