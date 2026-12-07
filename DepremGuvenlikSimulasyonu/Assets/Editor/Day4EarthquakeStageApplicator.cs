using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 4. Gün: Deprem Simülasyonu, Mobilya Sabitleme, Kontrollü Fizik, Çök-Kapan-Tutun,
    /// Tahliye Tetikleyicisi ve HUD Bilgi Şeridini mevcut sahneye tahribatsız (kaydetmeden) uygular.
    /// </summary>
    [InitializeOnLoad]
    public static class Day4EarthquakeStageApplicator
    {
        private const string MenuPath = "Deprem Simulasyonu/4. Gun - Deprem Sistemini Uygula (Kaydetmeden)";
        private const string SimulationRootName = "Earthquake_Simulation_Root";
        private const string EvacuationRootName = "Evacuation_System_Root";
        private const string TargetSceneName = "SampleScene";

        private static readonly Vector3 BedroomCenter = new Vector3(-3.2f, 0f, 1.4f);
        private static readonly Vector3 LivingRoomCenter = new Vector3(3.0f, 0f, 1.4f);
        private static readonly Vector3 KitchenCenter = new Vector3(-2.6f, 0f, -1.6f);
        private static readonly Vector3 HallwayCenter = new Vector3(0.0f, 0f, -0.4f);
        private static readonly Vector3 EntranceCenter = new Vector3(2.2f, 0f, -1.8f);

        static Day4EarthquakeStageApplicator()
        {
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += TryAutoSyncCurrentScene;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += TryAutoSyncCurrentScene;
        }

        private static void TryAutoSyncCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.name != TargetSceneName)
            {
                return;
            }

            // Zaten güncel dış mekân ve fizik güncellemesiyle kuruluysa sahneyi gereksiz yere kirletme
            GameObject hallwayArt = GameObject.Find("Hallway_WallArt_Frame");
            bool hasExpandedPhysics = hallwayArt == null || hallwayArt.GetComponent<EarthquakePhysicsBody>() != null;
            if (GameObject.Find(SimulationRootName) != null &&
                GameObject.Find(EvacuationRootName) != null &&
                GameObject.Find("Exterior_GardenLawn") != null &&
                hasExpandedPhysics)
            {
                return;
            }

            ApplyDay4EarthquakeSystem(false);
        }

        [MenuItem(MenuPath)]
        public static void ApplyDay4Menu()
        {
            ApplyDay4EarthquakeSystem(true);
        }

        public static void ApplyDay4EarthquakeSystem(bool logSummary)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Day4EarthquakeStageApplicator] Play Mode açıkken sahne kurulumu çalıştırılamaz.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[Day4EarthquakeStageApplicator] Geçerli bir açık sahne bulunamadı.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("4. Gun - Deprem Sistemini Uygula");

            int securableCount = 0;
            int physicsBodyCount = 0;

            // 1. Merkezi Deprem, SafeZone ve HUD Yöneticileri
            GameObject simRoot = GameObject.Find(SimulationRootName);
            if (simRoot == null)
            {
                simRoot = new GameObject(SimulationRootName);
                Undo.RegisterCreatedObjectUndo(simRoot, "Create Earthquake_Simulation_Root");
            }

            EnsureComponent<EarthquakeManager>(simRoot);
            EnsureComponent<SafeZoneManager>(simRoot);
            EnsureComponent<EarthquakeHudController>(simRoot);

            // 2. Oyuncu Kamerasına EarthquakeCameraShake ekle
            Camera playerCam = Camera.main;
            if (playerCam == null)
            {
                playerCam = Object.FindObjectOfType<Camera>();
            }
            if (playerCam != null)
            {
                EnsureComponent<EarthquakeCameraShake>(playerCam.gameObject);
            }
            else
            {
                Debug.LogWarning("[Day4EarthquakeStageApplicator] Sahnede aktif Camera bulunamadı; EarthquakeCameraShake eklenemedi.");
            }

            // 3. Sabitlenebilir Riskli Mobilyalar (SecurableObject + EarthquakePhysicsBody)
            if (ConfigureSecurableFurniture(
                "Wardrobe_Bedroom", "Yatak Odası Gardırobu",
                "Gardırop yüksek ve ağır olduğu için depremde devrilerek çıkış yolunu kapatabilir. Duvara sabitlemek için tekrar [E] tuşuna bas.",
                "Yatak Odası Gardırobu duvara güvenli şekilde sabitlendi! Deprem sarsıntısında devrilmeyecek.",
                BedroomCenter, 1.4f, 2.5f, 1.65f, 1.65f, 65f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Monitor_Bedroom", "Çalışma Masası Monitörü",
                "Bilgisayar monitörü sabitlenmezse sarsıntıda masadan devrilerek yaralanmaya yol açabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Çalışma Masası Monitörü güvenli şekilde sabitlendi!",
                BedroomCenter, 0.9f, 2.2f, 1.10f, 1.10f, 6f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Bookshelf_LivingRoom", "Salon Kitaplığı",
                "Yüksek kitaplık sabitlenmezse depremde öne devrilerek ciddi tehlike oluşturur. Duvara sabitlemek için tekrar [E] tuşuna bas.",
                "Salon Kitaplığı duvara güvenli şekilde sabitlendi! Deprem sarsıntısında devrilmeyecek.",
                LivingRoomCenter, 1.8f, 2.6f, 1.75f, 1.60f, 45f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Television_LivingRoom", "Salon Televizyonu",
                "Televizyon sabitlenmezse ünite üzerinden devrilip kırılabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Salon Televizyonu güvenli şekilde sabitlendi!",
                LivingRoomCenter, 1.2f, 2.3f, 1.35f, 1.35f, 16f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "WallPainting_LivingRoom", "Salon Duvar Tablosu",
                "Ağır çerçeveli beyaz at tablosu kapalı kanca ile sabitlenmezse sarsıntıda eğilip düşebilir. Güvenli sabitleme için tekrar [E] tuşuna bas.",
                "Salon Duvar Tablosu güvenli askı ile sabitlendi!",
                LivingRoomCenter, 2.2f, 2.3f, 1.15f, 1.15f, 4.5f, EarthquakeMotionMode.WallHanging))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Hallway_WallArt_Frame", "Koridor Geyik Tablosu",
                "Koridordaki çerçeveli tablo sabitlenmezse sarsıntıda eğilip kaçış yoluna düşebilir. Güvenli sabitleme için tekrar [E] tuşuna bas.",
                "Koridor Geyik Tablosu güvenli askı ile sabitlendi!",
                HallwayCenter, 2.6f, 2.2f, 1.10f, 1.10f, 4.0f, EarthquakeMotionMode.WallHanging))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Entrance_WallMirror", "Giriş Duvar Aynası",
                "Girişteki duvar aynası sabitlenmezse sarsıntıda düşerek tahliye yolunda tehlike oluşturabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Giriş Duvar Aynası güvenli şekilde sabitlendi!",
                EntranceCenter, 1.9f, 2.3f, 1.20f, 1.25f, 6.5f, EarthquakeMotionMode.WallHanging))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Refrigerator_Kitchen", "Mutfak Buzdolabı",
                "Buzdolabı ağır ve yüksek bir beyaz eşyadır; sabitlenmezse sarsıntıda öne kayıp devrilebilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Mutfak Buzdolabı duvara güvenli şekilde sabitlendi!",
                KitchenCenter, 2.2f, 2.3f, 1.45f, 1.55f, 80f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "RangeHood_Kitchen", "Mutfak Davlumbazı",
                "Davlumbaz bağlantıları gevşek kalırsa sarsıntıda yerinden oynayabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Mutfak Davlumbazı güvenli şekilde sabitlendi!",
                KitchenCenter, 3.1f, 2.0f, 0.95f, 1.25f, 14f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Kitchen_UpperCabinet_West", "Batı Üst Mutfak Dolabı",
                "Üst mutfak dolapları yeterince sabitlenmezse sarsıntıda yerinden kurtulma riski taşır. Sabitlemek için tekrar [E] tuşuna bas.",
                "Batı Üst Mutfak Dolabı güvenli şekilde sabitlendi!",
                KitchenCenter, 3.6f, 2.1f, 1.05f, 1.30f, 24f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Kitchen_UpperCabinet_SouthLeft", "Güney Sol Üst Dolap",
                "Üst mutfak dolabı sabitlenmezse sarsıntıda tehlike oluşturabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Güney Sol Üst Dolap güvenli şekilde sabitlendi!",
                KitchenCenter, 4.0f, 2.1f, 1.05f, 1.30f, 22f))
            { securableCount++; physicsBodyCount++; }

            if (ConfigureSecurableFurniture(
                "Kitchen_UpperCabinet_SouthRight", "Güney Sağ Üst Dolap",
                "Üst mutfak dolabı sabitlenmezse sarsıntıda tehlike oluşturabilir. Sabitlemek için tekrar [E] tuşuna bas.",
                "Güney Sağ Üst Dolap güvenli şekilde sabitlendi!",
                KitchenCenter, 4.4f, 2.1f, 1.05f, 1.30f, 22f))
            { securableCount++; physicsBodyCount++; }

            // 4. Hafif Zemin Mobilyaları (Kontrollü kayma / hafif eğilme; güvenli masalara ve SafeZone'lara dokunulmaz)
            if (ConfigureSlideFurniture("Chair_Bedroom", "Yatak Odası Sandalyesi", BedroomCenter, 0.7f, 2.9f, 0.85f, 8.5f, "ContactShadow_Chair")) physicsBodyCount++;
            if (ConfigureSlideFurniture("CoffeeTable_LivingRoom", "Salon Sehpası", LivingRoomCenter, 1.3f, 2.4f, 0.12f, 13.0f, "ContactShadow_CoffeeTable")) physicsBodyCount++;
            if (ConfigureSlideFurniture("DiningChair_East_North_LivingRoom", "Salon Yemek Sandalyesi (Kuzey)", LivingRoomCenter, 1.7f, 2.6f, 0.55f, 6.5f, "ContactShadow_DiningChair_East_North_LivingRoom")) physicsBodyCount++;
            if (ConfigureSlideFurniture("DiningChair_East_South_LivingRoom", "Salon Yemek Sandalyesi (Güney)", LivingRoomCenter, 2.5f, 2.5f, 0.55f, 6.5f, "ContactShadow_DiningChair_East_South_LivingRoom")) physicsBodyCount++;
            if (ConfigureSlideFurniture("DiningChair_East_North_Kitchen", "Mutfak Sandalyesi (Kuzey)", KitchenCenter, 1.5f, 2.6f, 0.50f, 6.0f, "ContactShadow_DiningChair_East_North_Kitchen")) physicsBodyCount++;
            if (ConfigureSlideFurniture("DiningChair_East_South_Kitchen", "Mutfak Sandalyesi (Güney)", KitchenCenter, 2.9f, 2.5f, 0.50f, 6.0f, "ContactShadow_DiningChair_East_South_Kitchen")) physicsBodyCount++;

            // 5. Küçük Masa / Raf / Tezgâh Üstü Eşyalar (Gerçekçi titreşim, kayma ve kenardan düşme)
            GameObject bedsideLamp = EnsureBedsideLampRoot();
            if (bedsideLamp != null && ConfigureSmallPropObject(bedsideLamp, "Gece Lambası", BedroomCenter, 0.55f, 3.2f, 1.25f, 1.1f)) physicsBodyCount++;

            if (ConfigureSmallProp("Bookshelf_BookCluster_Top", "Üst Raf Kitapları", LivingRoomCenter, 0.65f, 3.5f, 1.15f, 1.4f)) physicsBodyCount++;
            if (ConfigureSmallProp("Bookshelf_BookCluster_Mid", "Orta Raf Kitapları", LivingRoomCenter, 1.35f, 3.2f, 0.95f, 1.6f)) physicsBodyCount++;
            if (ConfigureSmallProp("Bookshelf_BookCluster_Low", "Alt Raf Kitapları", LivingRoomCenter, 2.15f, 2.9f, 0.80f, 1.8f)) physicsBodyCount++;

            if (ConfigureSmallProp("Kitchen_Glass_North", "Mutfak Bardağı (Kuzey)", KitchenCenter, 0.85f, 3.7f, 1.15f, 0.45f)) physicsBodyCount++;
            if (ConfigureSmallProp("Kitchen_Glass_South", "Mutfak Bardağı (Güney)", KitchenCenter, 1.45f, 3.6f, 1.10f, 0.45f)) physicsBodyCount++;
            if (ConfigureSmallProp("Kitchen_PlateStack", "Mutfak Tabakları", KitchenCenter, 1.10f, 3.3f, 0.85f, 1.5f)) physicsBodyCount++;
            if (ConfigureSmallProp("Kitchen_CookingPot", "Mutfak Tenceresi", KitchenCenter, 2.10f, 2.5f, 0.40f, 2.2f)) physicsBodyCount++;
            if (ConfigureSmallProp("Kitchen_Kettle", "Su Isıtıcısı", KitchenCenter, 2.65f, 2.8f, 0.55f, 1.7f)) physicsBodyCount++;

            // Giriş: Alınmamış deprem çantası ayakkabılık üzerinden kayabilir/düşebilir (alındıysa fizik çalışmaz)
            if (ConfigureSmallProp("EarthquakeKit_Backpack", "Deprem Çantası", EntranceCenter, 1.75f, 3.1f, 0.75f, 3.2f)) physicsBodyCount++;

            // 5. Ana Çıkış Kapısı Tahliye Tetikleyicisi ve Dış Güvenlik Sınırı (ev dışına düşmeyi önler)
            SetupEvacuationExitTriggerAndBoundary();

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);

            if (logSummary)
            {
                Debug.Log(string.Format(
                    "[Day4EarthquakeStageApplicator] 4. Gün Deprem Simülasyonu uygulandı (sahne otomatik kaydedilmedi). " +
                    "Sabitlenebilir mobilya: {0}, Deprem fizik nesnesi: {1}. Test: [F6] Deprem Başlat, [E] Sabitle/Kapı, [C/Ctrl]+[T] Çök-Kapan-Tutun, [F7] Sıfırla.",
                    securableCount, physicsBodyCount));
            }
        }

        private static bool ConfigureSecurableFurniture(
            string objectName,
            string title,
            string riskMsg,
            string securedMsg,
            Vector3 roomCenter,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float dangerRadius,
            float fallbackMass,
            EarthquakeMotionMode motionMode = EarthquakeMotionMode.ToppleFurniture)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null)
            {
                return false;
            }

            // Varsa düz InteractableObject bileşenini kaldır ki PlayerInteraction doğrudan SecurableObject'i bulsun
            InteractableObject[] interactables = go.GetComponents<InteractableObject>();
            for (int i = 0; i < interactables.Length; i++)
            {
                if (interactables[i] != null && interactables[i].GetType() == typeof(InteractableObject))
                {
                    Undo.DestroyObjectImmediate(interactables[i]);
                }
            }

            EnsureSimpleBoxCollider(go);

            SecurableObject sec = EnsureComponent<SecurableObject>(go);
            Undo.RecordObject(sec, "Configure SecurableObject");
            sec.ConfigureSecurable(title, riskMsg, securedMsg);
            EditorUtility.SetDirty(sec);

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = Undo.AddComponent<Rigidbody>(go);
                rb.mass = fallbackMass;
                rb.drag = 0.20f;
                rb.angularDrag = 0.30f;
            }
            Undo.RecordObject(rb, "Configure Furniture Rigidbody");
            rb.isKinematic = true;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            EditorUtility.SetDirty(rb);

            Vector3 dirToRoom = roomCenter - go.transform.position;
            dirToRoom.y = 0f;
            if (dirToRoom.sqrMagnitude < 0.01f)
            {
                dirToRoom = Vector3.back;
            }
            else
            {
                dirToRoom.Normalize();
            }

            EarthquakePhysicsBody body = EnsureComponent<EarthquakePhysicsBody>(go);
            Undo.RecordObject(body, "Configure EarthquakePhysicsBody");
            body.ConfigurePhysicsBodyAdvanced(
                title, motionMode, false, dirToRoom, delaySeconds, horizAccel, torqueFactor,
                motionMode == EarthquakeMotionMode.WallHanging ? 5.6f : 4.8f,
                3.0f, dangerRadius, null);
            EditorUtility.SetDirty(body);

            return true;
        }

        private static bool ConfigureSlideFurniture(
            string objectName,
            string displayName,
            Vector3 roomCenter,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float massKg,
            string contactShadowName)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null)
            {
                return false;
            }

            EnsureSimpleBoxCollider(go);

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = Undo.AddComponent<Rigidbody>(go);
            }
            Undo.RecordObject(rb, "Configure Slide Furniture Rigidbody");
            rb.mass = massKg;
            rb.drag = 0.45f;
            rb.angularDrag = 0.55f;
            rb.isKinematic = true;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            EditorUtility.SetDirty(rb);

            Vector3 dirToRoom = roomCenter - go.transform.position;
            dirToRoom.y = 0f;
            dirToRoom = dirToRoom.sqrMagnitude < 0.01f ? Vector3.right : dirToRoom.normalized;

            MeshRenderer shadowMr = null;
            if (!string.IsNullOrEmpty(contactShadowName))
            {
                GameObject shadowObj = GameObject.Find(contactShadowName);
                if (shadowObj != null)
                {
                    shadowMr = shadowObj.GetComponent<MeshRenderer>();
                }
            }

            EarthquakePhysicsBody body = EnsureComponent<EarthquakePhysicsBody>(go);
            Undo.RecordObject(body, "Configure Slide Furniture Physics");
            body.ConfigurePhysicsBodyAdvanced(
                displayName, EarthquakeMotionMode.SlideAndTilt, false, dirToRoom,
                delaySeconds, horizAccel, torqueFactor, 5.4f, 2.3f, 0.90f, shadowMr);
            EditorUtility.SetDirty(body);

            return true;
        }

        private static bool ConfigureSmallProp(
            string objectName,
            string displayName,
            Vector3 roomCenter,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float massKg)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null)
            {
                return false;
            }

            return ConfigureSmallPropObject(go, displayName, roomCenter, delaySeconds, horizAccel, torqueFactor, massKg);
        }

        private static bool ConfigureSmallPropObject(
            GameObject go,
            string displayName,
            Vector3 roomCenter,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float massKg)
        {
            if (go == null)
            {
                return false;
            }

            EnsureSimpleBoxCollider(go);

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = Undo.AddComponent<Rigidbody>(go);
            }
            Undo.RecordObject(rb, "Configure Prop Rigidbody");
            rb.mass = massKg;
            rb.drag = 0.12f;
            rb.angularDrag = 0.22f;
            rb.isKinematic = true;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            EditorUtility.SetDirty(rb);

            Vector3 dirToRoom = roomCenter - go.transform.position;
            dirToRoom.y = 0f;
            dirToRoom = dirToRoom.sqrMagnitude < 0.01f ? Vector3.back : dirToRoom.normalized;

            EarthquakePhysicsBody body = EnsureComponent<EarthquakePhysicsBody>(go);
            Undo.RecordObject(body, "Configure Small Prop Physics");
            body.ConfigurePhysicsBodyAdvanced(
                displayName, EarthquakeMotionMode.TabletopProp, true, dirToRoom,
                delaySeconds, horizAccel, torqueFactor, 6.8f, 2.7f, 0.70f, null);
            EditorUtility.SetDirty(body);

            return true;
        }

        /// <summary>
        /// Yatak odası gece lambasının (Lamp_Base / Lamp_Stem / Lamp_Shade) bağımsız devrilebilmesi için
        /// ayrı bir kök nesne (BedsideLamp_Bedroom) altında toplanmasını idempotent şekilde sağlar.
        /// </summary>
        private static GameObject EnsureBedsideLampRoot()
        {
            GameObject existing = GameObject.Find("BedsideLamp_Bedroom");
            if (existing != null)
            {
                return existing;
            }

            GameObject lampBase = GameObject.Find("Lamp_Base");
            if (lampBase == null)
            {
                return null;
            }

            Transform currentParent = lampBase.transform.parent;
            if (currentParent != null && currentParent.name != "Nightstand_Bedroom" && currentParent.name.Contains("Lamp"))
            {
                return currentParent.gameObject;
            }

            GameObject lampRoot = new GameObject("BedsideLamp_Bedroom");
            Undo.RegisterCreatedObjectUndo(lampRoot, "Create BedsideLamp_Bedroom");
            if (currentParent != null)
            {
                lampRoot.transform.SetParent(currentParent, false);
            }
            lampRoot.transform.position = lampBase.transform.position;
            lampRoot.transform.rotation = Quaternion.identity;

            string[] parts = new[] { "Lamp_Base", "Lamp_Stem", "Lamp_Shade" };
            for (int i = 0; i < parts.Length; i++)
            {
                GameObject part = GameObject.Find(parts[i]);
                if (part != null && part.transform.parent != lampRoot.transform)
                {
                    Undo.SetTransformParent(part.transform, lampRoot.transform, "Group BedsideLamp part");
                }
            }

            return lampRoot;
        }

        /// <summary>
        /// Nesnede ve alt nesnelerinde etkin, tetikleyici olmayan bir collider yoksa basit bir BoxCollider ekler.
        /// </summary>
        private static void EnsureSimpleBoxCollider(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            Collider[] cols = go.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                {
                    return;
                }
            }

            MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(false);
            if (renderers == null || renderers.Length == 0)
            {
                BoxCollider fallback = Undo.AddComponent<BoxCollider>(go);
                fallback.size = new Vector3(0.30f, 0.30f, 0.30f);
                return;
            }

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null && !renderers[i].gameObject.name.StartsWith("ContactShadow_", System.StringComparison.Ordinal))
                {
                    worldBounds.Encapsulate(renderers[i].bounds);
                }
            }

            BoxCollider box = Undo.AddComponent<BoxCollider>(go);
            Vector3 localCenter = go.transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = go.transform.lossyScale;
            Vector3 localSize = new Vector3(
                Mathf.Max(0.06f, worldBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x))),
                Mathf.Max(0.06f, worldBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y))),
                Mathf.Max(0.06f, worldBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)))
            );
            box.center = localCenter;
            box.size = localSize;
        }

        private static void SetupEvacuationExitTriggerAndBoundary()
        {
            GameObject evacRoot = GameObject.Find(EvacuationRootName);
            if (evacRoot == null)
            {
                evacRoot = new GameObject(EvacuationRootName);
                Undo.RegisterCreatedObjectUndo(evacRoot, "Create Evacuation_System_Root");
            }

            // Ana Çıkış Kapısı (Door_4_MainExit) kök nesnesi (0,0,0) konumunda olduğundan,
            // gerçek eşik dünya koordinatını kapı çerçevesi alt nesnelerinden (Frame_Top / Frame_Left / Frame_Right) hesapla.
            Vector3 doorThreshold = ResolveMainExitThresholdWorldPosition();

            // Modern zemin kat taş terası, bahçe, yürüyüş yolu, bitkiler, ağaçlar, arka plan apartmanları,
            // görünmez tahliye tetikleyicisi ve çevre yürüme sınırlarını idempotent şekilde kur.
            Day4ExteriorEnvironmentBuilder.BuildResidentialExterior(evacRoot, doorThreshold);
        }

        private static Vector3 ResolveMainExitThresholdWorldPosition()
        {
            Vector3 fallback = new Vector3(2.75f, 0f, -3.312f);
            GameObject mainExitObj = GameObject.Find("Door_4_MainExit");
            if (mainExitObj == null)
            {
                return fallback;
            }

            Transform frameTop = mainExitObj.transform.Find("Frame_Top");
            if (frameTop != null)
            {
                return new Vector3(frameTop.position.x, 0f, frameTop.position.z);
            }

            Transform frameLeft = mainExitObj.transform.Find("Frame_Left");
            Transform frameRight = mainExitObj.transform.Find("Frame_Right");
            if (frameLeft != null && frameRight != null)
            {
                Vector3 mid = (frameLeft.position + frameRight.position) * 0.5f;
                return new Vector3(mid.x, 0f, mid.z);
            }

            return fallback;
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
