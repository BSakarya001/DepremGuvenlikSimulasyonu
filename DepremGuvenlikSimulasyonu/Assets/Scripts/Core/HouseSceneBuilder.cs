using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using DepremSimulasyonu.Player;
using DepremSimulasyonu.Interaction;
using DepremSimulasyonu.Earthquake;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace DepremSimulasyonu.Core
{
    /// <summary>
    /// 1. Gün çok odalı ev mimarisini (Yatak Odası, Salon, Mutfak, Koridor, Ev Girişi ve Ana Çıkış Kapısı),
    /// 4 adet 1.06m açıklıklı kapı kasası ve 0.98m menteşe pivotlu kapıyı, birinci şahıs oyuncuyu (Player)
    /// ve UGUI (HUD_Canvas) arayüzünü onaylanan kesin koordinat tablosuna göre sahnede oluşturur.
    /// Yalnızca Editör menüsünden ("Deprem Simulasyonu/1. Gun Sahne ve Prefablari Kur") manuel olarak çalıştırılır.
    /// </summary>
    public class HouseSceneBuilder : MonoBehaviour
    {
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string HouseRootName = "Environment_House_Root";
        private const string ManagersRootName = "Managers_Root";
        private const string PlayerRootName = "Player";
        private const string HudCanvasName = "HUD_Canvas";
        private const string EventSystemName = "EventSystem";

#if UNITY_EDITOR
        [MenuItem("Deprem Simulasyonu/1. Gun Sahne ve Prefablari Kur")]
        public static void BuildDay1SceneFromMenu()
        {
            BuildCompleteDay1Scene(true);
        }

        [MenuItem("Deprem Simulasyonu/1. Gun Geometri ve Kapi Dogrulama Testlerini Calistir")]
        public static void RunDay1VerificationTestsFromMenu()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Bu işlem Play modundayken çalıştırılamaz. Lütfen Play modunu kapatın.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!IsRootObjectPresentInScene(activeScene, HouseRootName))
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Sahne henüz kurulmamış. Önce '1. Gun Sahne ve Prefablari Kur' menüsünü çalıştırın.");
                return;
            }

            RunAutomatedDay1Verification();
        }

        [MenuItem("Deprem Simulasyonu/2. Gun Adim 1 - Yatak Odasi Calisma Masasi ve SafeZone Ekle")]
        public static void AddBedroomDeskAndSafeZoneFromMenu()
        {
            BuildBedroomDeskAndSafeZoneOnly(true);
        }

        [MenuItem("Deprem Simulasyonu/2. Gun Adim 2 - Yatak Odasi Kalan Mobilyalarini Ekle")]
        public static void AddRemainingBedroomFurnitureFromMenu()
        {
            BuildRemainingBedroomFurnitureOnly(true);
        }

        [InitializeOnLoadMethod]
        private static void HideCeilingInSceneViewOnLoad()
        {
            EditorApplication.delayCall += ApplyCeilingSceneViewHideOnly;
        }

        [MenuItem("Deprem Simulasyonu/Scene View - Tavani (Ceiling_Main) Gizle")]
        public static void ApplyCeilingSceneViewHideOnly()
        {
            if (Application.isPlaying)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                return;
            }

            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            if (houseRoot == null)
            {
                return;
            }

            Transform floorsRoot = houseRoot.transform.Find("Floors_And_Ceiling");
            if (floorsRoot == null)
            {
                return;
            }

            Transform ceilingTransform = floorsRoot.Find("Ceiling_Main");
            if (ceilingTransform == null)
            {
                return;
            }

            GameObject ceilingObj = ceilingTransform.gameObject;
            if (!SceneVisibilityManager.instance.IsHidden(ceilingObj))
            {
                // Yalnızca Scene View görünürlüğünü gizler; MeshRenderer.enabled, Game View ve sahne dosyasını etkilemez.
                SceneVisibilityManager.instance.Hide(ceilingObj, false);
                SceneView.RepaintAll();
            }

            bool isHiddenInSceneView = SceneVisibilityManager.instance.IsHidden(ceilingObj);
            MeshRenderer mr = ceilingObj.GetComponent<MeshRenderer>();
            bool meshRendererStillEnabled = (mr != null && mr.enabled);

            Debug.Log(string.Format(
                "[SceneVisibility] Ceiling_Main Scene View'de gizlendi: IsHidden={0}, GameObject.activeSelf={1}, MeshRenderer.enabled={2} (Sahne kaydedilmedi, Game View etkilenmedi).",
                isHiddenInSceneView,
                ceilingObj.activeSelf,
                meshRendererStillEnabled));
        }

        [MenuItem("Deprem Simulasyonu/Duzeltme - Yatak Ortusu Z-Fighting Duzelt (Kaydetmeden)")]
        public static void FixBedZFightingInOpenSceneFromMenu()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Bu işlem Play modundayken çalıştırılamaz!");
                return;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError(string.Format(
                    "[HouseSceneBuilder] HATA: Aktif sahne '{0}' değil (Mevcut: '{1}'). İşlem durduruldu.",
                    TargetScenePath,
                    activeScene.path));
                return;
            }

            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            if (houseRoot == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: 'Environment_House_Root' bulunamadı!");
                return;
            }

            Transform bedMain = houseRoot.transform.Find("Furniture_Root/Bed_Main");
            if (bedMain == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: 'Furniture_Root/Bed_Main' bulunamadı!");
                return;
            }

            Transform mattress = bedMain.Find("Bed_Mattress");
            Transform blanketCover = bedMain.Find("Bed_Blanket_Cover");
            Transform foldStrip = bedMain.Find("Bed_Blanket_FoldStrip");
            Transform pillowLeft = bedMain.Find("Bed_Pillow_Left");
            Transform pillowRight = bedMain.Find("Bed_Pillow_Right");

            if (mattress == null || blanketCover == null || foldStrip == null || pillowLeft == null || pillowRight == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Bed_Main altındaki 5 hedef görsel parçadan biri bulunamadı! İşlem durduruldu.");
                return;
            }

            Undo.RecordObjects(new Transform[] { mattress, blanketCover, foldStrip, pillowLeft, pillowRight }, "Fix Bed Z-Fighting");

            // Yalnızca 5 görsel nesnenin Transform (localPosition ve localScale) değerlerini güncelle;
            // mevcut nesne yapısını, materyal bağlantılarını, Collider, Rigidbody ve diğer mobilyaları koru.
            ApplyAndLogTransformUpdate(mattress,     new Vector3(0.00f, 0.380f,  0.00f), new Vector3(1.82f, 0.220f, 1.480f));
            ApplyAndLogTransformUpdate(blanketCover, new Vector3(+0.30f, 0.515f,  0.00f), new Vector3(1.22f, 0.040f, 1.500f));
            ApplyAndLogTransformUpdate(foldStrip,    new Vector3(-0.39f, 0.520f,  0.00f), new Vector3(0.16f, 0.045f, 1.505f));
            ApplyAndLogTransformUpdate(pillowLeft,   new Vector3(-0.68f, 0.545f, -0.38f), new Vector3(0.34f, 0.100f, 0.580f));
            ApplyAndLogTransformUpdate(pillowRight,  new Vector3(-0.68f, 0.545f, +0.38f), new Vector3(0.34f, 0.100f, 0.580f));

            SceneView.RepaintAll();
            Debug.Log("[HouseSceneBuilder] Bed_Main altındaki 5 yatak örtüsü/şilte/yastık nesnesinin Z-fighting düzeltmesi uygulandı (Sahne kendiliğinden kaydedilmedi).");
        }

        private static void ApplyAndLogTransformUpdate(Transform target, Vector3 newLocalPos, Vector3 newLocalScale)
        {
            Vector3 oldPos = target.localPosition;
            Vector3 oldScale = target.localScale;
            target.localPosition = newLocalPos;
            target.localScale = newLocalScale;
            EditorUtility.SetDirty(target);

            Debug.Log(string.Format(
                "[BedZFightingFix] {0} | Eski Pos={1:F3}, Scale={2:F3} -> Yeni Pos={3:F3}, Scale={4:F3}",
                target.name, oldPos, oldScale, newLocalPos, newLocalScale));
        }
#endif

        public static void BuildCompleteDay1Scene(bool saveEditorAssets)
        {
            // Düzeltme 2: Play modunda çalışmayı kesin olarak engelle
            if (Application.isPlaying)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Sahne kurulumu Play modundayken çalıştırılamaz! İşlem durduruldu.");
                return;
            }

#if UNITY_EDITOR
            // Düzeltme 5: Aktif sahnenin kesinlikle Assets/Scenes/SampleScene.unity olduğunu doğrula
            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError(string.Format(
                    "[HouseSceneBuilder] HATA: Aktif sahne '{0}' değil (Mevcut: '{1}'). İşlem durduruldu.",
                    TargetScenePath,
                    activeScene.path));
                return;
            }

            try
            {
                // Düzeltme 3: Aktif ve pasif tüm sahne köklerini tarayarak eski oluşturulmuş nesneleri güvenli şekilde kaldır
                CleanupGeneratedRootObjects(activeScene);

                // Mevcut SampleScene'deki bağımsız eski Main Camera varsa çift kamera/AudioListener olmaması için kaldır
                RemoveLegacyStandaloneMainCameras(activeScene);

                // 1. Directional Light ayarlarını optimize et (Hard Shadows)
                ConfigureDirectionalLight();

                // 2. Materyalleri oluştur / yükle (Yalnızca Editör modunda ve saveEditorAssets=true iken asset oluşturur)
                Material wallMat = CreateOrLoadStandardMaterial("Wall_Mat", new Color(0.91f, 0.89f, 0.84f), 0.15f, saveEditorAssets);
                Material floorWoodMat = CreateOrLoadStandardMaterial("Floor_Parquet_Mat", new Color(0.55f, 0.38f, 0.24f), 0.35f, saveEditorAssets);
                Material floorTileMat = CreateOrLoadStandardMaterial("Floor_Tile_Mat", new Color(0.76f, 0.75f, 0.72f), 0.40f, saveEditorAssets);
                Material ceilingMat = CreateOrLoadStandardMaterial("Ceiling_Mat", new Color(0.96f, 0.96f, 0.96f), 0.10f, saveEditorAssets);
                Material doorFrameMat = CreateOrLoadStandardMaterial("DoorFrame_Mat", new Color(0.36f, 0.23f, 0.14f), 0.30f, saveEditorAssets);
                Material doorPanelMat = CreateOrLoadStandardMaterial("DoorPanel_Mat", new Color(0.48f, 0.32f, 0.20f), 0.35f, saveEditorAssets);
                Material mainExitDoorMat = CreateOrLoadStandardMaterial("MainExitDoor_Mat", new Color(0.28f, 0.18f, 0.12f), 0.45f, saveEditorAssets);
                Material handleMat = CreateOrLoadStandardMaterial("DoorHandle_Mat", new Color(0.75f, 0.75f, 0.78f), 0.70f, saveEditorAssets);

                // 3. Ev Mimari İskeletini (5 Alan + Sıfır Çakışmalı Duvar Segmentleri) Oluştur
                GameObject houseRoot = new GameObject(HouseRootName);
                houseRoot.transform.position = Vector3.zero;
                houseRoot.transform.rotation = Quaternion.identity;
                houseRoot.transform.localScale = Vector3.one;

                BuildFloorsAndCeiling(houseRoot.transform, floorWoodMat, floorTileMat, ceilingMat);
                BuildAllWalls(houseRoot.transform, wallMat);

                // 4. Oyuncuyu (Player - Scale 1,1,1 - Koridor Başlangıç Noktası) Oluştur
                PlayerController player = BuildPlayerObject();

                // 5. 4 Kapıyı (3 İç Oda Kapısı + 1 Ana Çıkış Kapısı) Kasaları ve Menteşe Pivotlarıyla Oluştur
                GameObject doorsRoot = new GameObject("Doors_Root");
                doorsRoot.transform.SetParent(houseRoot.transform, false);

                // Kapı 1: Yatak Odası Kapısı (Kuzey Koridor Duvarı Z=+2.00, Oda İçi Yüzeyi Z=+2.08, Açılma -90°)
                BuildDoorAssembly(
                    doorsRoot.transform,
                    "Door_1_Bedroom",
                    "Yatak Odası Kapısı",
                    new Vector3(-2.52f, 1.05f, +2.00f),
                    new Vector3(-1.48f, 1.05f, +2.00f),
                    new Vector3(-2.00f, 2.09f, +2.00f),
                    new Vector3(-2.49f, 0.00f, +2.08f),
                    -90.0f,
                    false,
                    "",
                    doorFrameMat,
                    doorPanelMat,
                    handleMat,
                    player);

                // Kapı 2: Salon Kapısı (Kuzey Koridor Duvarı Z=+2.00, Oda İçi Yüzeyi Z=+2.08, Açılma -90°)
                BuildDoorAssembly(
                    doorsRoot.transform,
                    "Door_2_LivingRoom",
                    "Salon Kapısı",
                    new Vector3(+1.48f, 1.05f, +2.00f),
                    new Vector3(+2.52f, 1.05f, +2.00f),
                    new Vector3(+2.00f, 2.09f, +2.00f),
                    new Vector3(+1.51f, 0.00f, +2.08f),
                    -90.0f,
                    false,
                    "",
                    doorFrameMat,
                    doorPanelMat,
                    handleMat,
                    player);

                // Kapı 3: Mutfak Kapısı (Güney Koridor Duvarı Z=+0.20, Mutfak İçi Yüzeyi Z=+0.12, Açılma +90°)
                BuildDoorAssembly(
                    doorsRoot.transform,
                    "Door_3_Kitchen",
                    "Mutfak Kapısı",
                    new Vector3(-2.52f, 1.05f, +0.20f),
                    new Vector3(-1.48f, 1.05f, +0.20f),
                    new Vector3(-2.00f, 2.09f, +0.20f),
                    new Vector3(-2.49f, 0.00f, +0.12f),
                    +90.0f,
                    false,
                    "",
                    doorFrameMat,
                    doorPanelMat,
                    handleMat,
                    player);

                // Kapı 4: Ana Çıkış Kapısı (Güney Dış Duvarı Z=-3.30, Antre İçi Yüzeyi Z=-3.22)
                BuildDoorAssembly(
                    doorsRoot.transform,
                    "Door_4_MainExit",
                    "Ana Çıkış Kapısı",
                    new Vector3(+2.23f, 1.05f, -3.30f),
                    new Vector3(+3.27f, 1.05f, -3.30f),
                    new Vector3(+2.75f, 2.09f, -3.30f),
                    new Vector3(+2.26f, 0.00f, -3.22f),
                    -90.0f,
                    true,
                    "Ana Çıkış Kapısı: Deprem sırasında merdivenlere ve çıkışa koşmayın! Tahliye yolu ve kapı önü deprem sonrası güvenli tahliye için her zaman açık tutulmalıdır.",
                    doorFrameMat,
                    mainExitDoorMat,
                    handleMat,
                    player);

                // 6. Oda içi aydınlatmaları (Baked modda hafif tavan ışıkları) ekle
                BuildRoomLights(houseRoot.transform);

                // 7. Managers ve UGUI (HUD_Canvas) Kurulumu
                BuildManagersAndUI(player);

                // Düzeltme 4: Doğrulama başarılı olmadan sahneyi kaydetme; eksik varsa rollback yap
                string validationError;
                if (!ValidateConstructedScene(activeScene, houseRoot, player, out validationError))
                {
                    Debug.LogError("[HouseSceneBuilder] DOĞRULAMA HATASI: " + validationError + " Rollback uygulanıyor, sahne kaydedilmedi.");
                    CleanupGeneratedRootObjects(activeScene);
                    return;
                }

                if (saveEditorAssets)
                {
                    SavePrefabsInEditor(houseRoot, player.gameObject);
                    EditorSceneManager.MarkSceneDirty(activeScene);

                    // Düzeltme 5: SaveOpenScenes() yerine yalnızca doğrulanmış SampleScene.unity sahnesini kaydet
                    bool saved = EditorSceneManager.SaveScene(activeScene, TargetScenePath);
                    AssetDatabase.SaveAssets();

                    if (saved)
                    {
                        Debug.Log("[HouseSceneBuilder] 1. Gün sahnesi, materyalleri ve prefabları doğrulandı ve '" + TargetScenePath + "' dosyasına kaydedildi.");
                    }
                    else
                    {
                        Debug.LogError("[HouseSceneBuilder] HATA: Sahne '" + TargetScenePath + "' konumuna kaydedilemedi!");
                    }
                }
            }
            catch (Exception ex)
            {
                // Düzeltme 4: Hata oluşursa yarım oluşturulmuş nesneleri temizle (Rollback) ve sahneyi kaydetme
                Debug.LogError("[HouseSceneBuilder] КURULUM SIRASINDA İSTİSNA OLUŞTU! Rollback uygulanıyor, sahne kaydedilmedi. Hata: " + ex);
                CleanupGeneratedRootObjects(activeScene);
            }
#else
            Debug.LogError("[HouseSceneBuilder] Sahne kurulumu yalnızca Unity Editor içerisinde çalıştırılabilir.");
#endif
        }

        private static void BuildFloorsAndCeiling(Transform parent, Material woodMat, Material tileMat, Material ceilingMat)
        {
            GameObject floorsRoot = new GameObject("Floors_And_Ceiling");
            floorsRoot.transform.SetParent(parent, false);

            // Zemin üst yüzeyi Y = 0.00m (Kalınlık 0.10m, Merkez Y = -0.05m)
            // 1. Yatak Odası Zemini (X: -5.00 -> 0.00, Z: +2.00 -> +6.00)
            CreateStaticBox(floorsRoot.transform, "Floor_Bedroom", new Vector3(-2.50f, -0.05f, +4.00f), new Vector3(5.00f, 0.10f, 4.00f), woodMat);

            // 2. Salon Zemini (X: 0.00 -> +5.00, Z: +2.00 -> +6.00)
            CreateStaticBox(floorsRoot.transform, "Floor_LivingRoom", new Vector3(+2.50f, -0.05f, +4.00f), new Vector3(5.00f, 0.10f, 4.00f), woodMat);

            // 3. Koridor Zemini (X: -5.00 -> +5.00, Z: +0.20 -> +2.00)
            CreateStaticBox(floorsRoot.transform, "Floor_Corridor", new Vector3(0.00f, -0.05f, +1.10f), new Vector3(10.00f, 0.10f, 1.80f), woodMat);

            // 4. Mutfak Zemini (X: -5.00 -> +0.50, Z: -3.30 -> +0.20)
            CreateStaticBox(floorsRoot.transform, "Floor_Kitchen", new Vector3(-2.25f, -0.05f, -1.55f), new Vector3(5.50f, 0.10f, 3.50f), tileMat);

            // 5. Ev Girişi / Antre Zemini (X: +0.50 -> +5.00, Z: -3.30 -> +0.20)
            CreateStaticBox(floorsRoot.transform, "Floor_Entrance", new Vector3(+2.75f, -0.05f, -1.55f), new Vector3(4.50f, 0.10f, 3.50f), tileMat);

            // Tavan (Alt yüzeyi Y = +2.80m, Kalınlık 0.10m, Merkez Y = +2.85m, Tüm evi kaplar: 10.16m x 9.46m)
            CreateStaticBox(floorsRoot.transform, "Ceiling_Main", new Vector3(0.00f, +2.85f, +1.35f), new Vector3(10.16f, 0.10f, 9.46f), ceilingMat);
        }

        private static void BuildAllWalls(Transform parent, Material wallMat)
        {
            GameObject wallsRoot = new GameObject("Walls_Root");
            wallsRoot.transform.SetParent(parent, false);

            // A. Dış Çevre Duvarları (Köşelerde uç uca sıfır çakışmalı)
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_West", new Vector3(-5.000f, 1.400f, +1.350f), new Vector3(0.16f, 2.80f, 9.46f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_East", new Vector3(+5.000f, 1.400f, +1.350f), new Vector3(0.16f, 2.80f, 9.46f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_North", new Vector3(0.000f, 1.400f, +6.000f), new Vector3(9.84f, 2.80f, 0.16f), wallMat);

            // Güney Dış Duvarı (Ana Çıkış Kapısı Boşluklu: X=+2.22 -> +3.28 [1.06m])
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_South_Left", new Vector3(-1.350f, 1.400f, -3.300f), new Vector3(7.14f, 2.80f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_South_Lintel", new Vector3(+2.750f, 2.450f, -3.300f), new Vector3(1.06f, 0.70f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_Outer_South_Right", new Vector3(+4.100f, 1.400f, -3.300f), new Vector3(1.64f, 2.80f, 0.16f), wallMat);

            // B. Kuzey Koridor Bölme Duvarı (Z = +2.00m, Kapı 1 ve Kapı 2 Boşluklu - 5 Segment, Toplam 9.84m)
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorN_SegA", new Vector3(-3.725f, 1.400f, +2.000f), new Vector3(2.39f, 2.80f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorN_Lintel1", new Vector3(-2.000f, 2.450f, +2.000f), new Vector3(1.06f, 0.70f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorN_SegB", new Vector3(0.000f, 1.400f, +2.000f), new Vector3(2.94f, 2.80f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorN_Lintel2", new Vector3(+2.000f, 2.450f, +2.000f), new Vector3(1.06f, 0.70f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorN_SegC", new Vector3(+3.725f, 1.400f, +2.000f), new Vector3(2.39f, 2.80f, 0.16f), wallMat);

            // C. Güney Koridor Bölme Duvarı (Z = +0.20m, Kapı 3 ve Giriş Açık Geçişli - 5 Segment, Toplam 9.84m)
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorS_SegA", new Vector3(-3.725f, 1.400f, +0.200f), new Vector3(2.39f, 2.80f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorS_Lintel3", new Vector3(-2.000f, 2.450f, +0.200f), new Vector3(1.06f, 0.70f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorS_SegB", new Vector3(+0.015f, 1.400f, +0.200f), new Vector3(2.97f, 2.80f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorS_ArchLintel", new Vector3(+2.500f, 2.600f, +0.200f), new Vector3(2.00f, 0.40f, 0.16f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_CorridorS_SegC", new Vector3(+4.210f, 1.400f, +0.200f), new Vector3(1.42f, 2.80f, 0.16f), wallMat);

            // D. Ara Bölme Duvarları (T-Birleşimlerinde sıfır çakışmalı)
            CreateStaticBox(wallsRoot.transform, "Wall_Divider_Bedroom_Living", new Vector3(0.000f, 1.400f, +4.000f), new Vector3(0.16f, 2.80f, 3.84f), wallMat);
            CreateStaticBox(wallsRoot.transform, "Wall_Divider_Kitchen_Entrance", new Vector3(+0.500f, 1.400f, -1.550f), new Vector3(0.16f, 2.80f, 3.34f), wallMat);
        }

        private static DoorInteractable BuildDoorAssembly(
            Transform parent,
            string assemblyName,
            string displayTitle,
            Vector3 leftFramePos,
            Vector3 rightFramePos,
            Vector3 topFramePos,
            Vector3 hingeWorldPos,
            float openAngle,
            bool isMainExit,
            string feedbackMessage,
            Material frameMat,
            Material panelMat,
            Material handleMat,
            PlayerController playerRef)
        {
            GameObject doorRoot = new GameObject(assemblyName);
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.position = Vector3.zero;
            doorRoot.transform.rotation = Quaternion.identity;
            doorRoot.transform.localScale = Vector3.one;

            // Sol, Sağ ve Üst Kasa Dikmeleri (0.02m kalınlık, kasa iç açıklığı 1.02m)
            CreateStaticBox(doorRoot.transform, "Frame_Left", leftFramePos, new Vector3(0.02f, 2.10f, 0.16f), frameMat);
            CreateStaticBox(doorRoot.transform, "Frame_Right", rightFramePos, new Vector3(0.02f, 2.10f, 0.16f), frameMat);
            CreateStaticBox(doorRoot.transform, "Frame_Top", topFramePos, new Vector3(1.02f, 0.02f, 0.16f), frameMat);

            // Menteşe Pivotu (Door_Hinge_Pivot)
            GameObject hingePivotObj = new GameObject("Door_Hinge_Pivot");
            hingePivotObj.transform.SetParent(doorRoot.transform, false);
            hingePivotObj.transform.position = hingeWorldPos;
            hingePivotObj.transform.rotation = Quaternion.identity;
            hingePivotObj.transform.localScale = Vector3.one;

            // Kapı Kanadı (Door_Mesh: 0.98m genişlik, 2.07m yükseklik, 0.04m kalınlık)
            // Lokal merkez (+0.49, +1.04, 0.00) -> Y: 0.005m ile 2.075m arası, hiçbir kasa dikmesiyle çakışmaz.
            GameObject doorMeshObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorMeshObj.name = "Door_Mesh";
            doorMeshObj.transform.SetParent(hingePivotObj.transform, false);
            doorMeshObj.transform.localPosition = new Vector3(+0.49f, +1.04f, 0.00f);
            doorMeshObj.transform.localRotation = Quaternion.identity;
            doorMeshObj.transform.localScale = new Vector3(0.98f, 2.07f, 0.04f);

            MeshRenderer panelRenderer = doorMeshObj.GetComponent<MeshRenderer>();
            if (panelRenderer != null && panelMat != null)
            {
                panelRenderer.sharedMaterial = panelMat;
            }
            BoxCollider panelCollider = doorMeshObj.GetComponent<BoxCollider>();

            // Görsel Kapı Kolu (Collider'sız - 0.98m net geçişi daraltmaz)
            GameObject handleObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handleObj.name = "Door_Handle_Visual";
            Collider handleCol = handleObj.GetComponent<Collider>();
            if (handleCol != null)
            {
                DestroyImmediateSafe(handleCol);
            }
            handleObj.transform.SetParent(doorMeshObj.transform, false);
            handleObj.transform.localPosition = new Vector3(0.40f, -0.02f, 0.0f);
            handleObj.transform.localScale = new Vector3(0.10f, 0.02f, 2.20f);
            MeshRenderer handleRenderer = handleObj.GetComponent<MeshRenderer>();
            if (handleRenderer != null && handleMat != null)
            {
                handleRenderer.sharedMaterial = handleMat;
            }

            DoorInteractable interactable = hingePivotObj.AddComponent<DoorInteractable>();
            interactable.ConfigureDoor(displayTitle, hingePivotObj.transform, panelCollider, openAngle, isMainExit, feedbackMessage, playerRef);

            return interactable;
        }

        private static PlayerController BuildPlayerObject()
        {
            GameObject playerObj = new GameObject(PlayerRootName);
            playerObj.tag = "Player";
            // Oyuncu için Ignore Raycast (Layer 2) kullanarak kendi etkileşim Raycast'ini engellemesini önle,
            // DoorInteractable ise doğrudan cc.gameObject.layer üzerinden oyuncuyu tarar.
            playerObj.layer = 2;
            playerObj.transform.position = new Vector3(0.00f, 0.02f, +1.10f);
            playerObj.transform.rotation = Quaternion.identity;
            playerObj.transform.localScale = Vector3.one; // Kural 4: Kesin (1, 1, 1) ölçek

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.radius = 0.28f;
            cc.height = 1.75f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.20f;
            cc.skinWidth = 0.02f;
            cc.minMoveDistance = 0.001f;

            GameObject camObj = new GameObject("MainCamera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(playerObj.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 1.60f, 0f);
            camObj.transform.localRotation = Quaternion.identity;
            camObj.transform.localScale = Vector3.one;

            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60.0f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50.0f;
            cam.allowHDR = false;  // Şartname 5.1.6: HDR kapalı
            cam.allowMSAA = false; // Şartname 5.1.6: MSAA kapalı

            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<PlayerInteraction>();

            PlayerController pc = playerObj.AddComponent<PlayerController>();
            return pc;
        }

        private static void BuildRoomLights(Transform parent)
        {
            GameObject lightsRoot = new GameObject("Room_Ceiling_Lights");
            lightsRoot.transform.SetParent(parent, false);

            CreateRoomPointLight(lightsRoot.transform, "Light_Bedroom", new Vector3(-2.50f, 2.65f, +4.00f), 1.1f, 8.0f);
            CreateRoomPointLight(lightsRoot.transform, "Light_LivingRoom", new Vector3(+2.50f, 2.65f, +4.00f), 1.2f, 8.5f);
            CreateRoomPointLight(lightsRoot.transform, "Light_Corridor", new Vector3(0.00f, 2.65f, +1.10f), 1.0f, 9.0f);
            CreateRoomPointLight(lightsRoot.transform, "Light_Kitchen", new Vector3(-2.25f, 2.65f, -1.55f), 1.1f, 8.0f);
            CreateRoomPointLight(lightsRoot.transform, "Light_Entrance", new Vector3(+2.75f, 2.65f, -1.55f), 1.0f, 7.5f);
        }

        private static void CreateRoomPointLight(Transform parent, string name, Vector3 pos, float intensity, float range)
        {
            GameObject lightObj = new GameObject(name);
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.position = pos;

            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.96f, 0.88f);
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None; // Şartname 4.3 & 5.1.4: Oda tavan nokta ışıklarında pahalı gerçek zamanlı gölge kapalı
#if UNITY_EDITOR
            l.lightmapBakeType = LightmapBakeType.Mixed;
#endif
        }

        private static void ConfigureDirectionalLight()
        {
            Light[] lights = FindObjectsOfType<Light>();
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.shadows = LightShadows.Hard; // Soft shadows yerine Intel HD 620 dostu Hard Shadows
                    l.intensity = 0.85f;
                }
            }
        }

        private static void BuildManagersAndUI(PlayerController player)
        {
            GameObject managersObj = new GameObject(ManagersRootName);
            InteractionManager interactionMgr = managersObj.AddComponent<InteractionManager>();
            PerformanceMonitor perfMonitor = managersObj.AddComponent<PerformanceMonitor>();

            // EventSystem
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();

            // HUD_Canvas (UGUI)
            GameObject canvasObj = new GameObject(HudCanvasName);
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            Font defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 1. Crosshair (Merkez Nişangâh Noktası)
            GameObject crosshairObj = new GameObject("Crosshair");
            crosshairObj.transform.SetParent(canvasObj.transform, false);
            Image crosshairImg = crosshairObj.AddComponent<Image>();
            crosshairImg.color = new Color(1f, 1f, 1f, 0.85f);
            RectTransform chRect = crosshairObj.GetComponent<RectTransform>();
            chRect.anchorMin = new Vector2(0.5f, 0.5f);
            chRect.anchorMax = new Vector2(0.5f, 0.5f);
            chRect.sizeDelta = new Vector2(8f, 8f);
            chRect.anchoredPosition = Vector2.zero;

            // 2. Interaction Prompt Panel (Alt-Orta Etkileşim Kutusu)
            GameObject promptPanel = CreateUIPanel(canvasObj.transform, "InteractionPromptPanel",
                new Vector2(0.5f, 0.15f), new Vector2(0.5f, 0.15f), new Vector2(560f, 54f), new Color(0.08f, 0.10f, 0.14f, 0.82f));
            Text promptText = CreateUIText(promptPanel.transform, "InteractionPromptText", defaultFont, 22, TextAnchor.MiddleCenter, Color.white);

            // 3. Feedback Message Panel (Üst-Orta Bilgilendirme Kutusu)
            GameObject feedbackPanel = CreateUIPanel(canvasObj.transform, "FeedbackPanel",
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(860f, 84f), new Color(0.10f, 0.22f, 0.16f, 0.90f));
            Text feedbackText = CreateUIText(feedbackPanel.transform, "FeedbackText", defaultFont, 20, TextAnchor.MiddleCenter, new Color(0.92f, 1.0f, 0.94f));

            // 4. Performance Monitor Panel (Sol-Üst FPS, ms, Oda ve Duruş Göstergesi)
            GameObject statsPanel = CreateUIPanel(canvasObj.transform, "PerformanceStatsPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 96f), new Color(0.05f, 0.05f, 0.08f, 0.78f));
            RectTransform statsRect = statsPanel.GetComponent<RectTransform>();
            statsRect.pivot = new Vector2(0f, 1f);
            statsRect.anchoredPosition = new Vector2(16f, -16f);
            Text statsText = CreateUIText(statsPanel.transform, "PerformanceStatsText", defaultFont, 18, TextAnchor.MiddleLeft, new Color(0.85f, 0.95f, 1.0f));
            statsText.rectTransform.offsetMin = new Vector2(14f, 8f);
            statsText.rectTransform.offsetMax = new Vector2(-14f, -8f);

            interactionMgr.SetReferences(promptText, promptPanel, feedbackText, feedbackPanel, crosshairImg);
            perfMonitor.SetReferences(statsText, statsPanel, player);
        }

        private static GameObject CreateUIPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color bgColor)
        {
            GameObject panelObj = new GameObject(name);
            panelObj.transform.SetParent(parent, false);
            Image img = panelObj.AddComponent<Image>();
            img.color = bgColor;
            RectTransform rt = panelObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            return panelObj;
        }

        private static Text CreateUIText(Transform parent, string name, Font font, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject txtObj = new GameObject(name);
            txtObj.transform.SetParent(parent, false);
            Text txt = txtObj.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rt = txtObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10f, 6f);
            rt.offsetMax = new Vector2(-10f, -6f);
            return txt;
        }

        private static GameObject CreateStaticBox(Transform parent, string name, Vector3 worldPos, Vector3 scale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = worldPos;
            box.transform.rotation = Quaternion.identity;
            box.transform.localScale = scale;
            box.isStatic = true;

            MeshRenderer mr = box.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
            return box;
        }

        private static Material CreateOrLoadStandardMaterial(string matName, Color color, float smoothness, bool allowAssetCreation)
        {
#if UNITY_EDITOR
            string assetPath = "Assets/Materials/" + matName + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                existing.color = color;
                if (existing.HasProperty("_Glossiness"))
                {
                    existing.SetFloat("_Glossiness", smoothness);
                }
                return existing;
            }
#endif
            Shader stdShader = Shader.Find("Standard");
            Material mat = new Material(stdShader != null ? stdShader : Shader.Find("Diffuse"));
            mat.name = matName;
            mat.color = color;
            if (mat.HasProperty("_Glossiness"))
            {
                mat.SetFloat("_Glossiness", smoothness);
            }
#if UNITY_EDITOR
            if (!Application.isPlaying && allowAssetCreation && AssetDatabase.IsValidFolder("Assets/Materials"))
            {
                AssetDatabase.CreateAsset(mat, "Assets/Materials/" + matName + ".mat");
            }
#endif
            return mat;
        }

#if UNITY_EDITOR
        private static void SavePrefabsInEditor(GameObject houseRoot, GameObject playerObj)
        {
            if (Application.isPlaying || !AssetDatabase.IsValidFolder("Assets/Prefabs"))
            {
                return;
            }

            if (houseRoot != null)
            {
                PrefabUtility.SaveAsPrefabAsset(houseRoot, "Assets/Prefabs/House_Architecture_Day1.prefab");
            }
            if (playerObj != null)
            {
                PrefabUtility.SaveAsPrefabAsset(playerObj, "Assets/Prefabs/Player.prefab");
            }
        }
#endif

        private static bool ValidateConstructedScene(Scene scene, GameObject houseRoot, PlayerController player, out string error)
        {
            if (houseRoot == null)
            {
                error = "Environment_House_Root oluşturulamadı.";
                return false;
            }
            if (player == null || !player.ValidateUnitScale())
            {
                error = "Player oluşturulamadı veya ölçeği (1,1,1) değil.";
                return false;
            }
            if (!IsRootObjectPresentInScene(scene, ManagersRootName) || !IsRootObjectPresentInScene(scene, HudCanvasName))
            {
                error = "Managers_Root veya HUD_Canvas sahnede bulunamadı.";
                return false;
            }
            DoorInteractable[] doors = houseRoot.GetComponentsInChildren<DoorInteractable>(true);
            if (doors == null || doors.Length != 4)
            {
                error = "4 adet kapı (DoorInteractable) doğrulanamadı.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool IsRootObjectPresentInScene(Scene scene, string rootName)
        {
            if (!scene.IsValid())
            {
                return false;
            }
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    return true;
                }
            }
            return false;
        }

        private static void CleanupGeneratedRootObjects(Scene scene)
        {
            if (!scene.IsValid())
            {
                return;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                string n = root.name;
                if (n == HouseRootName ||
                    n == ManagersRootName ||
                    n == PlayerRootName ||
                    n == HudCanvasName ||
                    n == EventSystemName)
                {
                    DestroyImmediateSafe(root);
                }
            }
        }

        private static void RemoveLegacyStandaloneMainCameras(Scene scene)
        {
            if (!scene.IsValid())
            {
                return;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                Camera cam = root.GetComponent<Camera>();
                if (cam != null && (root.CompareTag("MainCamera") || root.name == "Main Camera"))
                {
                    DestroyImmediateSafe(root);
                }
            }
        }

        public static void RunAutomatedDay1Verification()
        {
            Physics.SyncTransforms();

            PlayerController player = FindObjectOfType<PlayerController>();
            DoorInteractable[] doors = FindObjectsOfType<DoorInteractable>();

            Debug.Log("=== [1. GÜN DOĞRULAMA TESTLERİ BAŞLADI] ===");

            // Test 1: Player ölçeği (1,1,1) ve dikey kapsül kontrolü
            if (player != null)
            {
                bool scaleOk = player.ValidateUnitScale();
                Debug.Log(string.Format("[TEST 1 - Player Ölçek & Kapsül] Scale=(1,1,1) Doğrulaması: {0}, Position={1}", scaleOk, player.transform.position));
            }

            // Test 2: 4 Kapının kapalı ve 90 derece açık durumları ile oyuncu kapsülü çakışma testi
            foreach (DoorInteractable door in doors)
            {
                BoxCollider panelCol = door.GetComponentInChildren<BoxCollider>();
                if (panelCol == null)
                {
                    continue;
                }

                Bounds closedBounds = panelCol.bounds;
                Debug.Log(string.Format("[TEST 2 - Kapı Kapalı Konum] {0}: Bounds Min={1:F3}, Max={2:F3}",
                    door.name, closedBounds.min, closedBounds.max));

                // Oyuncuyu kapının 45 derece açılma yayının tam ortasına yerleştir ve çakışma algılamasını test et
                if (player != null)
                {
                    Vector3 savedPos = player.transform.position;
                    Vector3 hingePos = door.transform.position;
                    float testMidAngle = -45f;
                    if (door.transform.parent != null && door.transform.parent.name.Contains("Kitchen"))
                    {
                        testMidAngle = +45f;
                    }

                    Quaternion midRot = Quaternion.Euler(0f, testMidAngle, 0f);
                    Vector3 obstaclePos = hingePos + (midRot * new Vector3(0.50f, 0.02f, 0.0f));

                    // Ayakta (1.75m) çakışma testi
                    player.transform.position = obstaclePos;
                    Physics.SyncTransforms();
                    bool hitStanding = door.WouldCollideWithPlayerAtAngle(testMidAngle);

                    // Uzaktayken (Koridor ortası) çakışmama testi
                    player.transform.position = new Vector3(0f, 0.02f, 1.10f);
                    Physics.SyncTransforms();
                    bool hitFar = door.WouldCollideWithPlayerAtAngle(testMidAngle);

                    player.transform.position = savedPos;
                    Physics.SyncTransforms();

                    Debug.Log(string.Format("[TEST 3 - Kapı Çarpışma Algılama] {0} ({1}° ara açı): Oyuncu Yay İçindeyken Çakışma={2} (Beklenen: True), Uzaktayken Çakışma={3} (Beklenen: False)",
                        door.transform.parent != null ? door.transform.parent.name : door.name,
                        testMidAngle,
                        hitStanding,
                        hitFar));
                }
            }

            Debug.Log("=== [1. GÜN DOĞRULAMA TESTLERİ TAMAMLANDI] ===");
        }

        /// <summary>
        /// 2. Gün Adım 1: Mevcut 1. Gün mimarisine, kapılara, Player veya UI nesnelerine hiç dokunmadan
        /// yalnızca yatak odası çalışma masasını (Desk_Bedroom - 5 ayrı BoxCollider) ve altındaki güvenli bölgeyi
        /// (SafeZoneTrigger_Bedroom - Layer 2 Ignore Raycast) oluşturur, prefabını ve sahneyi kaydeder.
        /// </summary>
        public static void BuildBedroomDeskAndSafeZoneOnly(bool saveEditorAssets)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Masa ve SafeZone kurulumu Play modundayken çalıştırılamaz!");
                return;
            }

#if UNITY_EDITOR
            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError(string.Format(
                    "[HouseSceneBuilder] HATA: Aktif sahne '{0}' değil (Mevcut: '{1}'). İşlem durduruldu.",
                    TargetScenePath,
                    activeScene.path));
                return;
            }

            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            if (houseRoot == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Sahnede 'Environment_House_Root' bulunamadı! Mevcut mimari doğrulanamadığı için işlem durduruldu.");
                return;
            }

            PlayerController[] players = FindObjectsOfType<PlayerController>();
            if (players == null || players.Length != 1)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Sahnede tam olarak 1 adet PlayerController bulunamadı! İşlem durduruldu.");
                return;
            }
            PlayerController player = players[0];

            // Mobilya kök kapsayıcısını (Furniture_Root) bul veya oluştur (mevcut hiçbir nesneyi silmez)
            Transform furnitureRoot = houseRoot.transform.Find("Furniture_Root");
            if (furnitureRoot == null)
            {
                GameObject furnitureRootObj = new GameObject("Furniture_Root");
                furnitureRootObj.transform.SetParent(houseRoot.transform, false);
                furnitureRootObj.transform.localPosition = Vector3.zero;
                furnitureRootObj.transform.localRotation = Quaternion.identity;
                furnitureRootObj.transform.localScale = Vector3.one;
                furnitureRoot = furnitureRootObj.transform;
            }

            // Eğer daha önce oluşturulmuş Desk_Bedroom varsa yalnızca onu temizle (idempotent)
            Transform existingDesk = furnitureRoot.Find("Desk_Bedroom");
            if (existingDesk != null)
            {
                DestroyImmediateSafe(existingDesk.gameObject);
            }

            // 1. DeskWood_Mat.mat materyalini oluştur / yükle
            Material deskWoodMat = CreateOrLoadStandardMaterial("DeskWood_Mat", new Color(0.46f, 0.31f, 0.19f), 0.35f, saveEditorAssets);

            // 2. Desk_Bedroom ana kapsayıcısını (-1.70, 0.00, +5.44) konumunda oluştur
            GameObject deskRoot = new GameObject("Desk_Bedroom");
            deskRoot.transform.SetParent(furnitureRoot, false);
            deskRoot.transform.position = new Vector3(-1.70f, 0.00f, +5.44f);
            deskRoot.transform.rotation = Quaternion.identity;
            deskRoot.transform.localScale = Vector3.one;
            deskRoot.isStatic = true;

            // 3. Beş ayrı BoxCollider ile masa parçalarını oluştur (Masa altı: 1.38m x 0.84m yatay, 0.74m dikey net açıklık)
            // Üst Tabla: Lokal (0.00, +0.76, 0.00), Boyut (1.50, 0.04, 0.96) -> Dünya Y: +0.74 -> +0.78m
            CreateLocalStaticBox(deskRoot.transform, "Desk_Top", new Vector3(0.00f, +0.76f, 0.00f), new Vector3(1.50f, 0.04f, 0.96f), deskWoodMat);

            // 4 Köşe Ayak: Boyut (0.06, 0.74, 0.06) -> Dünya Y: 0.00 -> +0.74m
            CreateLocalStaticBox(deskRoot.transform, "Desk_Leg_FrontLeft",  new Vector3(-0.72f, +0.37f, -0.45f), new Vector3(0.06f, 0.74f, 0.06f), deskWoodMat);
            CreateLocalStaticBox(deskRoot.transform, "Desk_Leg_FrontRight", new Vector3(+0.72f, +0.37f, -0.45f), new Vector3(0.06f, 0.74f, 0.06f), deskWoodMat);
            CreateLocalStaticBox(deskRoot.transform, "Desk_Leg_BackLeft",   new Vector3(-0.72f, +0.37f, +0.45f), new Vector3(0.06f, 0.74f, 0.06f), deskWoodMat);
            CreateLocalStaticBox(deskRoot.transform, "Desk_Leg_BackRight",  new Vector3(+0.72f, +0.37f, +0.45f), new Vector3(0.06f, 0.74f, 0.06f), deskWoodMat);

            // 4. SafeZoneTrigger_Bedroom nesnesini masa altına yerleştir (Layer 2: Ignore Raycast)
            GameObject safeZoneObj = new GameObject("SafeZoneTrigger_Bedroom");
            safeZoneObj.layer = 2; // Ignore Raycast
            safeZoneObj.transform.SetParent(deskRoot.transform, false);
            safeZoneObj.transform.localPosition = new Vector3(0.00f, +0.36f, 0.00f);
            safeZoneObj.transform.localRotation = Quaternion.identity;
            safeZoneObj.transform.localScale = Vector3.one;

            BoxCollider triggerCol = safeZoneObj.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = Vector3.zero;
            triggerCol.size = new Vector3(1.32f, 0.70f, 0.78f);

            SafeZoneTrigger safeZone = safeZoneObj.AddComponent<SafeZoneTrigger>();
            safeZone.ConfigureSafeZone(
                "SafeZone_Bedroom_Desk",
                "Yatak Odası",
                "Yatak Odası Çalışma Masası Altı Güvenli Alanı",
                triggerCol,
                player);

            Physics.SyncTransforms();

            // 5. Geometri, Collider ve Trigger doğrulaması
            BoxCollider[] deskColliders = deskRoot.GetComponentsInChildren<BoxCollider>(true);
            int solidColliderCount = 0;
            int triggerColliderCount = 0;
            foreach (BoxCollider bc in deskColliders)
            {
                if (bc.isTrigger)
                {
                    triggerColliderCount++;
                }
                else
                {
                    solidColliderCount++;
                }
            }

            if (solidColliderCount != 5 || triggerColliderCount != 1 || safeZoneObj.layer != 2)
            {
                Debug.LogError(string.Format(
                    "[HouseSceneBuilder] DOĞRULAMA HATASI: Desk_Bedroom collider sayıları hatalı! Katı={0} (Beklenen:5), Trigger={1} (Beklenen:1), Layer={2} (Beklenen:2). Rollback uygulanıyor.",
                    solidColliderCount, triggerColliderCount, safeZoneObj.layer));
                DestroyImmediateSafe(deskRoot);
                return;
            }

            // 6. Prefab ve Sahne Kaydı
            if (saveEditorAssets)
            {
                if (AssetDatabase.IsValidFolder("Assets/Prefabs"))
                {
                    PrefabUtility.SaveAsPrefabAsset(deskRoot, "Assets/Prefabs/Desk_Bedroom_SafeZone.prefab");
                }

                EditorSceneManager.MarkSceneDirty(activeScene);
                bool saved = EditorSceneManager.SaveScene(activeScene, TargetScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log(string.Format(
                    "[HouseSceneBuilder] Desk_Bedroom {0} ve SafeZoneTrigger_Bedroom (Layer={1}, TriggerBounds={2:F2} -> {3:F2}) başarıyla oluşturuldu, doğrulandı ve '{4}' sahnesine kaydedildi (Kaydedildi={5}).",
                    deskRoot.transform.position,
                    safeZoneObj.layer,
                    triggerCol.bounds.min,
                    triggerCol.bounds.max,
                    TargetScenePath,
                    saved));
            }
#endif
        }

        private static GameObject FindRootObjectInScene(Scene scene, string rootName)
        {
            if (!scene.IsValid())
            {
                return null;
            }
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    return roots[i];
                }
            }
            return null;
        }

        private static GameObject CreateLocalStaticBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = Quaternion.identity;
            box.transform.localScale = scale;
            box.isStatic = true;

            MeshRenderer mr = box.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
            return box;
        }

        /// <summary>
        /// 2. Gün Adım 2: Mevcut sahneye, Desk_Bedroom ve SafeZoneTrigger_Bedroom nesnelerine,
        /// mimariye, kapılara, Player veya UI nesnelerine hiç dokunmadan yalnızca yatak odasının
        /// kalan 5 mobilyasını (Wardrobe_Bedroom, Bed_Main, Monitor_Bedroom, Nightstand_Bedroom, Chair_Bedroom)
        /// gerçekçi yüzey dokuları (512x512 PNG) ve çok parçalı detaylarla ekler, doğrular ve kaydeder.
        /// </summary>
        public static void BuildRemainingBedroomFurnitureOnly(bool saveEditorAssets)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Yatak odası mobilya kurulumu Play modundayken çalıştırılamaz!");
                return;
            }

#if UNITY_EDITOR
            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError(string.Format(
                    "[HouseSceneBuilder] HATA: Aktif sahne '{0}' değil (Mevcut: '{1}'). İşlem durduruldu.",
                    TargetScenePath,
                    activeScene.path));
                return;
            }

            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            if (houseRoot == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Sahnede 'Environment_House_Root' bulunamadı! İşlem durduruldu.");
                return;
            }

            Transform furnitureRoot = houseRoot.transform.Find("Furniture_Root");
            if (furnitureRoot == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: 'Furniture_Root' bulunamadı! Önce '2. Gun Adim 1 - Yatak Odasi Calisma Masasi ve SafeZone Ekle' komutunu çalıştırın.");
                return;
            }

            Transform deskTransform = furnitureRoot.Find("Desk_Bedroom");
            if (deskTransform == null || deskTransform.Find("SafeZoneTrigger_Bedroom") == null)
            {
                Debug.LogError("[HouseSceneBuilder] HATA: Mevcut 'Desk_Bedroom' veya 'SafeZoneTrigger_Bedroom' sahnede bulunamadı! İşlem durduruldu.");
                return;
            }

            try
            {
                // 1. Komut tekrar çalıştırıldığında aynı isimli 5 mobilyayı çoğaltmaması için yalnızca bu 5 nesneyi temizle
                string[] targetFurnitureNames = new string[]
                {
                    "Wardrobe_Bedroom",
                    "Bed_Main",
                    "Monitor_Bedroom",
                    "Nightstand_Bedroom",
                    "Chair_Bedroom"
                };

                for (int i = 0; i < targetFurnitureNames.Length; i++)
                {
                    RemoveAllChildrenByName(furnitureRoot, targetFurnitureNames[i]);
                }

                // 2. Kalıcı 512x512 PNG Dokularını ("Assets/Textures") oluştur ve AssetDatabase ile içe aktar
                Texture2D woodTex = CreateOrLoadProceduralWoodTexture("WoodGrain_512.png");
                Texture2D fabricTex = CreateOrLoadProceduralFabricTexture("FabricWeave_512.png");

                // 3. Built-In Standard Shader Materyallerini oluştur ve kalıcı PNG dokularını bağla
                Material darkWalnutWoodMat = CreateOrLoadTexturedMaterial(
                    "WardrobeWood_Mat", new Color(0.42f, 0.27f, 0.17f), woodTex, new Vector2(2f, 2f), 0.38f, 0.0f, saveEditorAssets);
                Material warmOakWoodMat = CreateOrLoadTexturedMaterial(
                    "WarmOakWood_Mat", new Color(0.58f, 0.41f, 0.25f), woodTex, new Vector2(2f, 2f), 0.35f, 0.0f, saveEditorAssets);
                Material mattressFabricMat = CreateOrLoadTexturedMaterial(
                    "MattressFabric_Mat", new Color(0.92f, 0.90f, 0.85f), fabricTex, new Vector2(4f, 4f), 0.12f, 0.0f, saveEditorAssets);
                Material blanketFabricMat = CreateOrLoadTexturedMaterial(
                    "BlanketFabric_Mat", new Color(0.22f, 0.30f, 0.42f), fabricTex, new Vector2(5f, 5f), 0.15f, 0.0f, saveEditorAssets);
                Material pillowFabricMat = CreateOrLoadTexturedMaterial(
                    "PillowFabric_Mat", new Color(0.95f, 0.94f, 0.91f), fabricTex, new Vector2(3f, 3f), 0.14f, 0.0f, saveEditorAssets);
                Material chairFabricMat = CreateOrLoadTexturedMaterial(
                    "ChairFabric_Mat", new Color(0.18f, 0.20f, 0.24f), fabricTex, new Vector2(4f, 4f), 0.18f, 0.0f, saveEditorAssets);
                Material brushedMetalMat = CreateOrLoadTexturedMaterial(
                    "MetalBrushed_Mat", new Color(0.74f, 0.76f, 0.78f), null, Vector2.one, 0.68f, 0.80f, saveEditorAssets);
                Material darkPlasticMat = CreateOrLoadTexturedMaterial(
                    "DarkPlastic_Mat", new Color(0.13f, 0.14f, 0.16f), null, Vector2.one, 0.45f, 0.05f, saveEditorAssets);
                Material screenGlassMat = CreateOrLoadTexturedMaterial(
                    "ScreenGlass_Mat", new Color(0.05f, 0.07f, 0.10f), null, Vector2.one, 0.88f, 0.15f, saveEditorAssets);
                Material lampShadeMat = CreateOrLoadTexturedMaterial(
                    "LampShade_Mat", new Color(0.96f, 0.91f, 0.78f), fabricTex, new Vector2(2f, 2f), 0.20f, 0.0f, saveEditorAssets);

                // 4. Beş Mobilyayı Onaylanan Kesin Koordinatlarla Oluştur
                GameObject wardrobeObj = BuildWardrobeBedroom(furnitureRoot, darkWalnutWoodMat, warmOakWoodMat, brushedMetalMat);
                GameObject bedObj = BuildBedMain(furnitureRoot, darkWalnutWoodMat, mattressFabricMat, blanketFabricMat, pillowFabricMat);
                GameObject monitorObj = BuildMonitorBedroom(furnitureRoot, darkPlasticMat, screenGlassMat, brushedMetalMat);
                GameObject nightstandObj = BuildNightstandBedroom(furnitureRoot, darkWalnutWoodMat, warmOakWoodMat, brushedMetalMat, lampShadeMat);
                GameObject chairObj = BuildChairBedroom(furnitureRoot, chairFabricMat, darkPlasticMat, brushedMetalMat);

                Physics.SyncTransforms();

                // 5. Kapsamlı Doğrulama (Konum, Boyut, Collider, Rigidbody, InteractableObject, SafeZone, Kapı Açılma Alanı)
                string verifyError;
                if (!ValidateBedroomFurniturePlacement(
                    furnitureRoot,
                    deskTransform.gameObject,
                    wardrobeObj,
                    bedObj,
                    monitorObj,
                    nightstandObj,
                    chairObj,
                    out verifyError))
                {
                    Debug.LogError("[HouseSceneBuilder] YATAK ODASI MOBİLYA DOĞRULAMA HATASI: " + verifyError + " Rollback uygulanıyor.");
                    for (int i = 0; i < targetFurnitureNames.Length; i++)
                    {
                        RemoveAllChildrenByName(furnitureRoot, targetFurnitureNames[i]);
                    }
                    return;
                }

                // 6. Yalnızca aktif SampleScene.unity sahnesini ve assetleri kaydet
                if (saveEditorAssets)
                {
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    bool saved = EditorSceneManager.SaveScene(activeScene, TargetScenePath);
                    AssetDatabase.SaveAssets();

                    Debug.Log(string.Format(
                        "[HouseSceneBuilder] Yatak odasının 5 mobilyası (Wardrobe_Bedroom, Bed_Main, Monitor_Bedroom, Nightstand_Bedroom, Chair_Bedroom), 512x512 PNG dokuları ve materyalleri doğrulandı ve '{0}' sahnesine kaydedildi (Kaydedildi={1}).",
                        TargetScenePath,
                        saved));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[HouseSceneBuilder] Yatak odası mobilya kurulumunda istisna oluştu! Hata: " + ex);
            }
#endif
        }

        private static GameObject BuildWardrobeBedroom(Transform parent, Material bodyWoodMat, Material trimWoodMat, Material metalMat)
        {
            // Konum: (-0.40, 0, 3.35), Dış Boyut: (0.60, 2.10, 1.50) -> X: -0.70 -> -0.10, Y: 0.00 -> 2.10, Z: 2.60 -> 4.10
            GameObject root = new GameObject("Wardrobe_Bedroom");
            root.layer = 0; // Layer 0 (Default)
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-0.40f, 0.00f, +3.35f);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // Ana fiziksel collider (Tek BoxCollider, Trigger değil, Layer 0)
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = new Vector3(0.00f, +1.05f, 0.00f);
            col.size = new Vector3(0.60f, 2.10f, 1.50f);

            // Rigidbody (Başlangıçta isKinematic = true)
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 65.0f;
            rb.isKinematic = true;
            rb.useGravity = true;

            // InteractableObject (SerializedObject ile Türkçe başlık, eylem ve deprem güvenlik mesajı)
            InteractableObject interactable = root.AddComponent<InteractableObject>();
#if UNITY_EDITOR
            ConfigureInteractableViaSerializedObject(
                interactable,
                "Gardırop",
                "İncele",
                "Gardırop: Yüksek ve ağır dolaplar deprem sırasında devrilerek ciddi yaralanmalara yol açabilir. Üst köşelerinden L-braket ile mutlaka duvara sabitlenmelidir.");
#endif

            // Görsel Alt Parçalar (Collider'sız - Performans ve temiz fizik için)
            // Alt baza, ana kasa, üst taç çıtası
            CreateVisualPart(root.transform, "Wardrobe_Plinth_Base", PrimitiveType.Cube, new Vector3(0.00f, 0.05f, 0.00f), new Vector3(0.58f, 0.10f, 1.48f), trimWoodMat);
            CreateVisualPart(root.transform, "Wardrobe_MainCarcass", PrimitiveType.Cube, new Vector3(0.02f, 1.06f, 0.00f), new Vector3(0.54f, 1.94f, 1.48f), bodyWoodMat);
            CreateVisualPart(root.transform, "Wardrobe_TopCrown", PrimitiveType.Cube, new Vector3(-0.01f, 2.06f, 0.00f), new Vector3(0.60f, 0.08f, 1.50f), trimWoodMat);

            // Sol ve Sağ Kapak Panelleri (-X yönüne, odaya bakan ön yüz)
            CreateVisualPart(root.transform, "Wardrobe_Door_Left", PrimitiveType.Cube, new Vector3(-0.27f, 1.24f, -0.365f), new Vector3(0.03f, 1.52f, 0.71f), trimWoodMat);
            CreateVisualPart(root.transform, "Wardrobe_Door_Right", PrimitiveType.Cube, new Vector3(-0.27f, 1.24f, +0.365f), new Vector3(0.03f, 1.52f, 0.71f), trimWoodMat);

            // Alt Çekmece Ön Panelleri (2 adet)
            CreateVisualPart(root.transform, "Wardrobe_Drawer_LowerLeft", PrimitiveType.Cube, new Vector3(-0.27f, 0.28f, -0.365f), new Vector3(0.03f, 0.34f, 0.71f), bodyWoodMat);
            CreateVisualPart(root.transform, "Wardrobe_Drawer_LowerRight", PrimitiveType.Cube, new Vector3(-0.27f, 0.28f, +0.365f), new Vector3(0.03f, 0.34f, 0.71f), bodyWoodMat);

            // Fırçalanmış Metal Kapak ve Çekmece Kulpları (4 adet)
            CreateVisualPart(root.transform, "Handle_Door_Left", PrimitiveType.Cube, new Vector3(-0.295f, 1.22f, -0.06f), new Vector3(0.02f, 0.22f, 0.02f), metalMat);
            CreateVisualPart(root.transform, "Handle_Door_Right", PrimitiveType.Cube, new Vector3(-0.295f, 1.22f, +0.06f), new Vector3(0.02f, 0.22f, 0.02f), metalMat);
            CreateVisualPart(root.transform, "Handle_Drawer_Left", PrimitiveType.Cube, new Vector3(-0.295f, 0.28f, -0.365f), new Vector3(0.02f, 0.02f, 0.16f), metalMat);
            CreateVisualPart(root.transform, "Handle_Drawer_Right", PrimitiveType.Cube, new Vector3(-0.295f, 0.28f, +0.365f), new Vector3(0.02f, 0.02f, 0.16f), metalMat);

            // Duvara Sabitleme L-Braketleri (Üst arka köşelerde - Görev hazırlığı için mevcut)
            CreateVisualPart(root.transform, "WallBracket_L_Left", PrimitiveType.Cube, new Vector3(+0.26f, 2.09f, -0.55f), new Vector3(0.08f, 0.04f, 0.05f), metalMat);
            CreateVisualPart(root.transform, "WallBracket_L_Right", PrimitiveType.Cube, new Vector3(+0.26f, 2.09f, +0.55f), new Vector3(0.08f, 0.04f, 0.05f), metalMat);

            return root;
        }

        private static GameObject BuildBedMain(Transform parent, Material woodMat, Material mattressMat, Material blanketMat, Material pillowMat)
        {
            // Konum: (-3.90, 0, 4.95), Dış Boyut: (2.00, 1.05, 1.60) -> X: -4.90 -> -2.90, Y: 0.00 -> 1.05, Z: 4.15 -> 5.75
            GameObject root = new GameObject("Bed_Main");
            root.layer = 0;
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-3.90f, 0.00f, +4.95f);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.isStatic = true;

            // Ana Yatak Gövde Collider'ı (Yatak şilte + baza yüksekliği: 0.54m)
            BoxCollider baseCol = root.AddComponent<BoxCollider>();
            baseCol.isTrigger = false;
            baseCol.center = new Vector3(0.00f, 0.27f, 0.00f);
            baseCol.size = new Vector3(2.00f, 0.54f, 1.60f);

            // Yatak Başlığı Collider'ı (Batı kenarında Y: 0.00 -> 1.05m)
            GameObject headboardColObj = new GameObject("Headboard_Collider");
            headboardColObj.layer = 0;
            headboardColObj.isStatic = true;
            headboardColObj.transform.SetParent(root.transform, false);
            headboardColObj.transform.localPosition = new Vector3(-0.94f, 0.525f, 0.00f);
            BoxCollider hbCol = headboardColObj.AddComponent<BoxCollider>();
            hbCol.isTrigger = false;
            hbCol.center = Vector3.zero;
            hbCol.size = new Vector3(0.12f, 1.05f, 1.60f);

            // Görsel Alt Parçalar (Ahşap baza, 4 ayak, yatak başlığı, ayak ucu paneli, şilte, yorgan, 2 yastık)
            CreateVisualPart(root.transform, "Bed_WoodFrame", PrimitiveType.Cube, new Vector3(0.00f, 0.18f, 0.00f), new Vector3(1.98f, 0.20f, 1.58f), woodMat, true);
            CreateVisualPart(root.transform, "Bed_Leg_FL", PrimitiveType.Cube, new Vector3(+0.92f, 0.04f, -0.72f), new Vector3(0.08f, 0.08f, 0.08f), woodMat, true);
            CreateVisualPart(root.transform, "Bed_Leg_FR", PrimitiveType.Cube, new Vector3(+0.92f, 0.04f, +0.72f), new Vector3(0.08f, 0.08f, 0.08f), woodMat, true);
            CreateVisualPart(root.transform, "Bed_Leg_BL", PrimitiveType.Cube, new Vector3(-0.92f, 0.04f, -0.72f), new Vector3(0.08f, 0.08f, 0.08f), woodMat, true);
            CreateVisualPart(root.transform, "Bed_Leg_BR", PrimitiveType.Cube, new Vector3(-0.92f, 0.04f, +0.72f), new Vector3(0.08f, 0.08f, 0.08f), woodMat, true);

            CreateVisualPart(root.transform, "Bed_Headboard_Wood", PrimitiveType.Cube, new Vector3(-0.95f, 0.525f, 0.00f), new Vector3(0.10f, 1.05f, 1.60f), woodMat, true);
            CreateVisualPart(root.transform, "Bed_Headboard_Cushion", PrimitiveType.Cube, new Vector3(-0.89f, 0.68f, 0.00f), new Vector3(0.04f, 0.52f, 1.44f), blanketMat, true);
            CreateVisualPart(root.transform, "Bed_Footboard_Wood", PrimitiveType.Cube, new Vector3(+0.96f, 0.30f, 0.00f), new Vector3(0.08f, 0.44f, 1.60f), woodMat, true);

            // Şilte (Mattress) ve Yatak Örtüsü / Yorgan (Blanket)
            CreateVisualPart(root.transform, "Bed_Mattress", PrimitiveType.Cube, new Vector3(+0.02f, 0.39f, 0.00f), new Vector3(1.86f, 0.24f, 1.50f), mattressMat, true);
            CreateVisualPart(root.transform, "Bed_Blanket_Cover", PrimitiveType.Cube, new Vector3(+0.26f, 0.42f, 0.00f), new Vector3(1.36f, 0.25f, 1.52f), blanketMat, true);
            CreateVisualPart(root.transform, "Bed_Blanket_FoldStrip", PrimitiveType.Cube, new Vector3(-0.38f, 0.43f, 0.00f), new Vector3(0.16f, 0.26f, 1.52f), pillowMat, true);

            // 2 Adet Yastık (Sol ve Sağ)
            CreateVisualPart(root.transform, "Bed_Pillow_Left", PrimitiveType.Cube, new Vector3(-0.66f, 0.56f, -0.38f), new Vector3(0.36f, 0.11f, 0.58f), pillowMat, true);
            CreateVisualPart(root.transform, "Bed_Pillow_Right", PrimitiveType.Cube, new Vector3(-0.66f, 0.56f, +0.38f), new Vector3(0.36f, 0.11f, 0.58f), pillowMat, true);

            return root;
        }

        private static GameObject BuildMonitorBedroom(Transform parent, Material darkPlasticMat, Material screenGlassMat, Material metalMat)
        {
            // Konum: (-1.70, 0.78, 5.62), Dış Boyut: (0.62, 0.44, 0.18) -> X: -2.01 -> -1.39, Y: 0.78 -> 1.22, Z: 5.53 -> 5.71
            GameObject root = new GameObject("Monitor_Bedroom");
            root.layer = 0; // Layer 0 (Default)
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-1.70f, +0.78f, +5.62f);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // Ana fiziksel collider (Tek BoxCollider, Trigger değil, Layer 0)
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = new Vector3(0.00f, +0.22f, 0.00f);
            col.size = new Vector3(0.62f, 0.44f, 0.18f);

            // Rigidbody (Başlangıçta isKinematic = true)
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 4.5f;
            rb.isKinematic = true;
            rb.useGravity = true;

            // InteractableObject (SerializedObject ile Türkçe başlık, eylem ve deprem güvenlik mesajı)
            InteractableObject interactable = root.AddComponent<InteractableObject>();
#if UNITY_EDITOR
            ConfigureInteractableViaSerializedObject(
                interactable,
                "Bilgisayar Monitörü",
                "İncele",
                "Bilgisayar Monitörü: Masa üzerindeki monitör ve elektronik cihazlar sarsıntıda devrilerek kırılabilir veya masa altına saklanan kişiye zarar verebilir. Kaymaz ped veya sabitleme aparatıyla masaya sabitlenmelidir.");
#endif

            // Görsel Alt Parçalar: Metal Taban, Boyun, Çerçeve, Parlak Cam Ekran, Klavye ve Fare
            CreateVisualPart(root.transform, "Monitor_BasePlate", PrimitiveType.Cube, new Vector3(0.00f, 0.01f, 0.00f), new Vector3(0.24f, 0.02f, 0.16f), metalMat);
            CreateVisualPart(root.transform, "Monitor_StandNeck", PrimitiveType.Cube, new Vector3(0.00f, 0.11f, +0.04f), new Vector3(0.05f, 0.20f, 0.03f), metalMat);
            CreateVisualPart(root.transform, "Monitor_OuterFrame", PrimitiveType.Cube, new Vector3(0.00f, 0.26f, +0.01f), new Vector3(0.62f, 0.36f, 0.035f), darkPlasticMat);
            CreateVisualPart(root.transform, "Monitor_ScreenGlass", PrimitiveType.Cube, new Vector3(0.00f, 0.26f, -0.01f), new Vector3(0.58f, 0.32f, 0.008f), screenGlassMat);
            CreateVisualPart(root.transform, "Monitor_SecurityStrap", PrimitiveType.Cube, new Vector3(0.00f, 0.025f, +0.06f), new Vector3(0.26f, 0.015f, 0.04f), darkPlasticMat);

            // Masa Üzeri Klavye ve Fare Detayı (Masanın ön kısmında görsel detay, collider'sız)
            CreateVisualPart(root.transform, "Desk_Keyboard_Visual", PrimitiveType.Cube, new Vector3(-0.04f, 0.01f, -0.26f), new Vector3(0.38f, 0.018f, 0.13f), darkPlasticMat);
            CreateVisualPart(root.transform, "Desk_Mouse_Visual", PrimitiveType.Cube, new Vector3(+0.24f, 0.012f, -0.26f), new Vector3(0.06f, 0.022f, 0.10f), darkPlasticMat);

            return root;
        }

        private static GameObject BuildNightstandBedroom(Transform parent, Material bodyWoodMat, Material drawerWoodMat, Material metalMat, Material shadeMat)
        {
            // Konum: (-4.62, 0, 3.72), Dış Boyut: (0.56, 0.58, 0.56) -> X: -4.90 -> -4.34, Y: 0.00 -> 0.58, Z: 3.44 -> 4.00
            GameObject root = new GameObject("Nightstand_Bedroom");
            root.layer = 0;
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-4.62f, 0.00f, +3.72f);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.isStatic = true;

            // Ana fiziksel collider
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = new Vector3(0.00f, +0.29f, 0.00f);
            col.size = new Vector3(0.56f, 0.58f, 0.56f);

            // Görsel Alt Parçalar: Komodin Gövdesi, Üst Tabla, 2 Çekmece, 2 Metal Kulp ve Gece Lambası
            CreateVisualPart(root.transform, "Nightstand_Body", PrimitiveType.Cube, new Vector3(0.00f, 0.28f, 0.00f), new Vector3(0.52f, 0.52f, 0.52f), bodyWoodMat, true);
            CreateVisualPart(root.transform, "Nightstand_TopPlate", PrimitiveType.Cube, new Vector3(0.00f, 0.56f, 0.00f), new Vector3(0.56f, 0.04f, 0.56f), drawerWoodMat, true);
            CreateVisualPart(root.transform, "Nightstand_Drawer_Upper", PrimitiveType.Cube, new Vector3(+0.265f, 0.41f, 0.00f), new Vector3(0.02f, 0.20f, 0.46f), drawerWoodMat, true);
            CreateVisualPart(root.transform, "Nightstand_Drawer_Lower", PrimitiveType.Cube, new Vector3(+0.265f, 0.17f, 0.00f), new Vector3(0.02f, 0.20f, 0.46f), drawerWoodMat, true);
            CreateVisualPart(root.transform, "Nightstand_Handle_Upper", PrimitiveType.Cube, new Vector3(+0.285f, 0.41f, 0.00f), new Vector3(0.02f, 0.02f, 0.12f), metalMat, true);
            CreateVisualPart(root.transform, "Nightstand_Handle_Lower", PrimitiveType.Cube, new Vector3(+0.285f, 0.17f, 0.00f), new Vector3(0.02f, 0.02f, 0.12f), metalMat, true);

            // Komodin Üstü Gece Lambası (Görsel Detay)
            CreateVisualPart(root.transform, "Lamp_Base", PrimitiveType.Cylinder, new Vector3(0.00f, 0.60f, 0.00f), new Vector3(0.14f, 0.02f, 0.14f), metalMat, true);
            CreateVisualPart(root.transform, "Lamp_Stem", PrimitiveType.Cylinder, new Vector3(0.00f, 0.69f, 0.00f), new Vector3(0.03f, 0.08f, 0.03f), metalMat, true);
            CreateVisualPart(root.transform, "Lamp_Shade", PrimitiveType.Cylinder, new Vector3(0.00f, 0.81f, 0.00f), new Vector3(0.22f, 0.10f, 0.22f), shadeMat, true);

            return root;
        }

        private static GameObject BuildChairBedroom(Transform parent, Material seatFabricMat, Material plasticMat, Material metalMat)
        {
            // Konum: (-0.52, 0, 5.25), Dış Boyut: (0.50, 0.88, 0.50) -> X: -0.77 -> -0.27, Y: 0.00 -> 0.88, Z: 5.00 -> 5.50
            GameObject root = new GameObject("Chair_Bedroom");
            root.layer = 0;
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-0.52f, 0.00f, +5.25f);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.isStatic = true;

            // Ana fiziksel collider
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = new Vector3(0.00f, +0.44f, 0.00f);
            col.size = new Vector3(0.50f, 0.88f, 0.50f);

            // Görsel Alt Parçalar: Yıldız Taban Ayakları, Amortisör Dikmesi, Oturak Minderi, Sırtlık ve Kolçaklar
            CreateVisualPart(root.transform, "Chair_BaseCross_X", PrimitiveType.Cube, new Vector3(0.00f, 0.05f, 0.00f), new Vector3(0.46f, 0.03f, 0.05f), metalMat, true);
            CreateVisualPart(root.transform, "Chair_BaseCross_Z", PrimitiveType.Cube, new Vector3(0.00f, 0.05f, 0.00f), new Vector3(0.05f, 0.03f, 0.46f), metalMat, true);
            CreateVisualPart(root.transform, "Chair_GasCylinder", PrimitiveType.Cylinder, new Vector3(0.00f, 0.24f, 0.00f), new Vector3(0.06f, 0.18f, 0.06f), metalMat, true);
            CreateVisualPart(root.transform, "Chair_SeatCushion", PrimitiveType.Cube, new Vector3(0.00f, 0.45f, 0.00f), new Vector3(0.46f, 0.07f, 0.46f), seatFabricMat, true);
            CreateVisualPart(root.transform, "Chair_Backrest", PrimitiveType.Cube, new Vector3(+0.20f, 0.68f, 0.00f), new Vector3(0.06f, 0.40f, 0.44f), seatFabricMat, true);
            CreateVisualPart(root.transform, "Chair_Armrest_Left", PrimitiveType.Cube, new Vector3(0.00f, 0.58f, -0.22f), new Vector3(0.32f, 0.03f, 0.05f), plasticMat, true);
            CreateVisualPart(root.transform, "Chair_Armrest_Right", PrimitiveType.Cube, new Vector3(0.00f, 0.58f, +0.22f), new Vector3(0.32f, 0.03f, 0.05f), plasticMat, true);
            CreateVisualPart(root.transform, "Chair_ArmSupport_Left", PrimitiveType.Cube, new Vector3(0.00f, 0.51f, -0.22f), new Vector3(0.04f, 0.11f, 0.04f), plasticMat, true);
            CreateVisualPart(root.transform, "Chair_ArmSupport_Right", PrimitiveType.Cube, new Vector3(0.00f, 0.51f, +0.22f), new Vector3(0.04f, 0.11f, 0.04f), plasticMat, true);

            return root;
        }

        private static GameObject CreateVisualPart(
            Transform parent,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool markStatic = false)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = name;
            part.layer = 0;
            Collider c = part.GetComponent<Collider>();
            if (c != null)
            {
                DestroyImmediateSafe(c);
            }

            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
            part.isStatic = markStatic;

            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
            return part;
        }

#if UNITY_EDITOR
        private static void ConfigureInteractableViaSerializedObject(
            InteractableObject target,
            string title,
            string action,
            string feedbackMessage)
        {
            if (target == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(target);
            SerializedProperty titleProp = so.FindProperty("objectTitle");
            SerializedProperty actionProp = so.FindProperty("actionText");
            SerializedProperty feedbackProp = so.FindProperty("inspectionFeedbackMessage");
            SerializedProperty enabledProp = so.FindProperty("isInteractable");

            if (titleProp != null) titleProp.stringValue = title;
            if (actionProp != null) actionProp.stringValue = action;
            if (feedbackProp != null) feedbackProp.stringValue = feedbackMessage;
            if (enabledProp != null) enabledProp.boolValue = true;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static Texture2D CreateOrLoadProceduralWoodTexture(string fileName)
        {
            string assetPath = "Assets/Textures/" + fileName;
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float wave = Mathf.Sin((nx * 18.0f) + Mathf.PerlinNoise(nx * 4.0f, ny * 2.5f) * 5.0f);
                    float fineGrain = Mathf.PerlinNoise(nx * 48.0f, ny * 6.0f);
                    float streak = Mathf.Clamp01(0.76f + 0.14f * wave + 0.10f * (fineGrain - 0.5f));
                    pixels[y * size + x] = new Color(streak, streak * 0.96f, streak * 0.91f, 1.0f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            DestroyImmediateSafe(tex);

            string fullDir = Path.Combine(Application.dataPath, "Textures");
            if (!Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }

            File.WriteAllBytes(Path.Combine(fullDir, fileName), pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Texture2D CreateOrLoadProceduralFabricTexture(string fileName)
        {
            string assetPath = "Assets/Textures/" + fileName;
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float warp = ((x % 4) < 2) ? 0.04f : -0.04f;
                    float weft = ((y % 4) < 2) ? 0.04f : -0.04f;
                    float noise = (Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.5f) * 0.08f;
                    float v = Mathf.Clamp01(0.88f + warp + weft + noise);
                    pixels[y * size + x] = new Color(v, v, v, 1.0f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            DestroyImmediateSafe(tex);

            string fullDir = Path.Combine(Application.dataPath, "Textures");
            if (!Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }

            File.WriteAllBytes(Path.Combine(fullDir, fileName), pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrLoadTexturedMaterial(
            string matName,
            Color baseColor,
            Texture2D mainTex,
            Vector2 tiling,
            float smoothness,
            float metallic,
            bool allowAssetCreation)
        {
            string assetPath = "Assets/Materials/" + matName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = false;

            if (mat == null)
            {
                Shader stdShader = Shader.Find("Standard");
                mat = new Material(stdShader != null ? stdShader : Shader.Find("Diffuse"));
                mat.name = matName;
                isNew = true;
            }

            mat.color = baseColor;
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                mat.mainTextureScale = tiling;
            }
            if (mat.HasProperty("_Glossiness"))
            {
                mat.SetFloat("_Glossiness", smoothness);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            if (isNew && !Application.isPlaying && allowAssetCreation && AssetDatabase.IsValidFolder("Assets/Materials"))
            {
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (!isNew)
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }
#endif

        private static void RemoveAllChildrenByName(Transform parent, string targetName)
        {
            if (parent == null)
            {
                return;
            }

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != null && child.name == targetName)
                {
                    DestroyImmediateSafe(child.gameObject);
                }
            }
        }

        private static bool ValidateBedroomFurniturePlacement(
            Transform furnitureRoot,
            GameObject deskObj,
            GameObject wardrobeObj,
            GameObject bedObj,
            GameObject monitorObj,
            GameObject nightstandObj,
            GameObject chairObj,
            out string error)
        {
            if (deskObj == null || deskObj.transform.Find("SafeZoneTrigger_Bedroom") == null)
            {
                error = "Mevcut Desk_Bedroom veya SafeZoneTrigger_Bedroom bozulmuş veya eksik!";
                return false;
            }

            GameObject[] items = new GameObject[] { wardrobeObj, bedObj, monitorObj, nightstandObj, chairObj };
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null)
                {
                    error = "Mobilyalardan biri oluşturulamadı (null).";
                    return false;
                }
            }

            // Gardırop ve Monitör bileşen doğrulaması (InteractableObject, BoxCollider [!isTrigger, Layer 0], Rigidbody [isKinematic=true])
            GameObject[] interactableTargets = new GameObject[] { wardrobeObj, monitorObj };
            for (int i = 0; i < interactableTargets.Length; i++)
            {
                GameObject target = interactableTargets[i];
                if (target.layer != 0)
                {
                    error = target.name + " Layer 0 (Default) üzerinde değil!";
                    return false;
                }

                BoxCollider bc = target.GetComponent<BoxCollider>();
                if (bc == null || bc.isTrigger)
                {
                    error = target.name + " üzerinde katı (non-trigger) BoxCollider bulunamadı!";
                    return false;
                }

                Rigidbody rb = target.GetComponent<Rigidbody>();
                if (rb == null || !rb.isKinematic)
                {
                    error = target.name + " üzerinde isKinematic=true olan Rigidbody bulunamadı!";
                    return false;
                }

                InteractableObject io = target.GetComponent<InteractableObject>();
                if (io == null || string.IsNullOrEmpty(io.GetInteractionPrompt()))
                {
                    error = target.name + " üzerinde geçerli InteractableObject bulunamadı!";
                    return false;
                }
            }

            // Yatak odası kapısı açılma alanı (X: -2.51 -> -1.51, Z: 2.08 -> 3.06) ve SafeZone ön giriş alanı (X: -2.36 -> -1.04, Z: 4.30 -> 4.96) açıklık kontrolü
            Bounds doorSweepBounds = new Bounds(new Vector3(-2.01f, 1.05f, +2.57f), new Vector3(1.00f, 2.00f, 0.98f));
            Bounds safeZoneEntryBounds = new Bounds(new Vector3(-1.70f, 0.35f, +4.60f), new Vector3(1.20f, 0.65f, 0.60f));

            for (int i = 0; i < items.Length; i++)
            {
                BoxCollider bc = items[i].GetComponent<BoxCollider>();
                if (bc == null)
                {
                    continue;
                }

                Bounds b = bc.bounds;
                if (b.Intersects(doorSweepBounds))
                {
                    error = items[i].name + " yatak odası kapısının açılma alanını kapatıyor!";
                    return false;
                }
                if (b.Intersects(safeZoneEntryBounds))
                {
                    error = items[i].name + " çalışma masası SafeZone giriş alanını kapatıyor!";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static void DestroyImmediateSafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
