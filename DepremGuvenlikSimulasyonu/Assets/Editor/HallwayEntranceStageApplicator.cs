using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DepremSimulasyonu.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 3. Gün Koridor ve Giriş Alanı bütüncül uygulaması:
    /// - Yatak odası, salon ve mutfağın mevcut V8 düzenlemelerine dokunmadan koridor (ince duvar konsolu, minimalist tablo,
    ///   2 tavan armatürü, kaymaz koridor halısı, süpürgelikler) ve giriş alanını (açık meşe & açık gri ayakkabılık,
    ///   duvara sabit portmanto, modern çerçeveli ayna, giriş paspası, tavan armatürü, süpürgelikler, ana çıkış kapısı uyumu),
    ///   etkileşimli Deprem Çantası (EarthquakeKitInteractable) ve kaldırılabilir Çıkış Engelini (ExitObstacleInteractable) oluşturur.
    /// - Unity 2020.3.49f1 Built-in RP, Intel HD 620, 60 FPS uyumludur. Yeni ışık, bake, normal map veya paket eklemez.
    /// - Undo destekli, idempotent çalışır, sahne açılışında ve menüden güvenle tetiklenir; sahneyi otomatik kaydetmez.
    /// </summary>
    public static class HallwayEntranceStageApplicator
    {
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string HouseRootName = "Environment_House_Root";
        private const string HallModelsFolder = "Assets/Models/HallwayEntrance";
        private const string KitchenModelsFolder = "Assets/Models/Kitchen";
        private const string BedroomModelsFolder = "Assets/Models/Bedroom";
        private const string LivingModelsFolder = "Assets/Models/LivingRoom";
        private const string MaterialsFolder = "Assets/Materials";
        private const string TexturesFolder = "Assets/Textures";
        private const string DetailsRootName = "StageC_HallwayEntrance_Details_Root";
        private const string UndoGroupName = "3. Gun - Koridor ve Giris Alani Butuncul Tasarimi";
        private const string MeshVersionMarker = "# V2_HALLWAY_VISUAL_POLISH";

        // Koridor & Giriş özel low-poly OBJ modelleri
        private const string BackpackBodyObjPath = HallModelsFolder + "/Hallway_EarthquakeBackpack_Body.obj";
        private const string BackpackTrimObjPath = HallModelsFolder + "/Hallway_EarthquakeBackpack_Trim.obj";
        private const string CardboardBoxObjPath = HallModelsFolder + "/Hallway_CardboardBox.obj";
        private const string MirrorFrameObjPath = HallModelsFolder + "/Hallway_WallMirrorFrame.obj";
        private const string HangingJacketObjPath = HallModelsFolder + "/Hallway_HangingJacket.obj";
        private const string JacketVersionMarker = "# V3_REALISTIC_JACKET";

        // 512x512 tablo dokuları & 256x256 prosedürel dokular
        private const string DeerArtTexPath = TexturesFolder + "/HallwayArt_Deer512.png";
        private const string WhiteHorseArtTexPath = TexturesFolder + "/LivingRoomArt_WhiteHorse512.png";
        private const string RunnerRugTexPath = TexturesFolder + "/HallwayRunner_Rug256.png";
        private const string DoormatTexPath = TexturesFolder + "/Entrance_Doormat256.png";
        private const string RedKitTexPath = TexturesFolder + "/EarthquakeKit_RedFabric256.png";
        private const string CardboardTexPath = TexturesFolder + "/ExitObstacle_Cardboard256.png";
        private const string EntranceFloorTexPath = TexturesFolder + "/EntranceFloor_Porcelain256.png";
        private const string MirrorStaticReflTexPath = TexturesFolder + "/EntranceMirror_StaticRefl256.png";
        private const string JacketSmokeTexPath = TexturesFolder + "/EntranceJacket_SmokeFabric256.png";

        // Koridor & Giriş özel materyaller
        private const string WallArtMatPath = MaterialsFolder + "/HallwayArt_Canvas_Mat.mat";
        private const string LivingRoomArtMatPath = MaterialsFolder + "/PaintingCanvas_LivingRoom_Mat.mat";
        private const string RunnerRugMatPath = MaterialsFolder + "/HallwayRunner_Rug_Mat.mat";
        private const string DoormatMatPath = MaterialsFolder + "/Entrance_Doormat_Mat.mat";
        private const string MirrorGlassMatPath = MaterialsFolder + "/Entrance_MirrorGlass_Mat.mat";
        private const string RedKitMatPath = MaterialsFolder + "/EarthquakeKit_RedFabric_Mat.mat";
        private const string CardboardMatPath = MaterialsFolder + "/ExitObstacle_Cardboard_Mat.mat";
        private const string EntranceFloorMatPath = MaterialsFolder + "/EntranceFloor_Porcelain_Mat.mat";
        private const string JacketSmokeMatPath = MaterialsFolder + "/EntranceJacket_Smoke_Mat.mat";

        private static readonly string[] HallwayRootGroupNames = new string[]
        {
            "Hallway_Console_Table",
            "Hallway_WallArt_Frame",
            "Entrance_ShoeCabinet",
            "Entrance_CoatRack",
            "Entrance_WallMirror",
            "EarthquakeKit_Backpack",
            "ExitObstacle_CardboardBox",
            DetailsRootName
        };

        [InitializeOnLoadMethod]
        private static void RegisterHallwaySyncOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpenedSyncHallway;
            EditorSceneManager.sceneOpened += OnSceneOpenedSyncHallway;
            EditorApplication.delayCall += SyncHallwayEntranceIfNeededWithoutSaving;
        }

        private static void OnSceneOpenedSyncHallway(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += SyncHallwayEntranceIfNeededWithoutSaving;
        }

        [MenuItem("Deprem Simulasyonu/3. Gun - Koridor ve Giris Alanini Uygula (Kaydetmeden)")]
        public static void ApplyHallwayEntranceMenu()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[HallwayEntranceStageApplicator] Lutfen Play Mode kapaliyken calistirin.");
                return;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[HallwayEntranceStageApplicator] Aktif sahne SampleScene.unity degil: " + activeScene.path);
                return;
            }

            GameObject houseRoot = BedroomStageCApplicator.FindRootObjectInScene(activeScene, HouseRootName);
            Transform furnitureRoot = (houseRoot != null) ? houseRoot.transform.Find("Furniture_Root") : null;
            if (houseRoot == null || furnitureRoot == null)
            {
                Debug.LogError("[HallwayEntranceStageApplicator] Environment_House_Root / Furniture_Root bulunamadi.");
                return;
            }

            ApplyHallwayEntranceInMemory(houseRoot, furnitureRoot);
        }

        private static void SyncHallwayEntranceIfNeededWithoutSaving()
        {
            if (Application.isPlaying) return;

            if (Lightmapping.giWorkflowMode != Lightmapping.GIWorkflowMode.OnDemand)
            {
                Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            GameObject houseRoot = BedroomStageCApplicator.FindRootObjectInScene(activeScene, HouseRootName);
            Transform furnitureRoot = (houseRoot != null) ? houseRoot.transform.Find("Furniture_Root") : null;
            if (houseRoot == null || furnitureRoot == null) return;

            if (!NeedsHallwayEntranceSync(furnitureRoot))
            {
                return;
            }

            ApplyHallwayEntranceInMemory(houseRoot, furnitureRoot);
        }

        private static bool NeedsHallwayEntranceSync(Transform furnitureRoot)
        {
            for (int i = 0; i < HallwayRootGroupNames.Length; i++)
            {
                if (furnitureRoot.Find(HallwayRootGroupNames[i]) == null)
                {
                    return true;
                }
            }

            Transform kit = furnitureRoot.Find("EarthquakeKit_Backpack");
            if (kit == null || kit.GetComponent<EarthquakeKitInteractable>() == null) return true;

            Transform obs = furnitureRoot.Find("ExitObstacle_CardboardBox");
            if (obs == null || obs.GetComponent<ExitObstacleInteractable>() == null) return true;

            // V2/V3 görsel yükseltme kontrolü: giriş porselen zemini, geyik & beyaz at tabloları, gerçekçi açık füme mont
            Transform coatRack = furnitureRoot.Find("Entrance_CoatRack");
            if (coatRack == null || coatRack.Find("CoatRack_HangingJacket") == null ||
                coatRack.Find("CoatRack_HangingJacket_Zipper") == null) return true;

            Material livingArt = AssetDatabase.LoadAssetAtPath<Material>(LivingRoomArtMatPath);
            if (livingArt == null || livingArt.mainTexture == null ||
                !string.Equals(livingArt.mainTexture.name, "LivingRoomArt_WhiteHorse512", StringComparison.Ordinal))
            {
                return true;
            }

            Transform houseTr = furnitureRoot.parent;
            Transform floorEnt = (houseTr != null) ? houseTr.Find("Floors_And_Ceiling/Floor_Entrance") : null;
            MeshRenderer feMr = (floorEnt != null) ? floorEnt.GetComponent<MeshRenderer>() : null;
            if (feMr == null || feMr.sharedMaterial == null ||
                !string.Equals(feMr.sharedMaterial.name, "EntranceFloor_Porcelain_Mat", StringComparison.Ordinal))
            {
                return true;
            }

            return false;
        }

        private static void ApplyHallwayEntranceInMemory(GameObject houseRoot, Transform furnitureRoot)
        {
            string assetErr;
            if (!EnsureHallwayAssetsExist(out assetErr))
            {
                Debug.LogError("[HallwayEntranceStageApplicator] ASSET HATASI: " + assetErr);
                return;
            }

            // Mevcut temiz modellerin yeniden kullanımı
            Mesh flushPanelMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(LivingModelsFolder + "/BookshelfPanel_Flush.obj");
            Mesh tableTopMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(KitchenModelsFolder + "/Kitchen_DiningTableTop.obj");
            Mesh tableLegMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(KitchenModelsFolder + "/Kitchen_DiningTableLeg.obj");
            Mesh modernHandleMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(KitchenModelsFolder + "/Kitchen_ModernHandle.obj");
            Mesh bracketLMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Bracket_LShape.obj");
            Mesh cylinder12Mesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Cylinder_LowPoly12.obj");
            Mesh lampBaseMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Lamp_Base_Turned.obj");
            Mesh diffuserDomeMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Ceiling_Diffuser_Dome.obj");
            Mesh quadMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Monitor_ScreenPanel_Quad.obj");

            // Yeni koridor & giriş modelleri
            Mesh backpackBodyMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BackpackBodyObjPath);
            Mesh backpackTrimMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BackpackTrimObjPath);
            Mesh cardboardBoxMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(CardboardBoxObjPath);
            Mesh mirrorFrameMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(MirrorFrameObjPath);
            Mesh hangingJacketMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(HangingJacketObjPath);

            if (flushPanelMesh == null || tableTopMesh == null || tableLegMesh == null || modernHandleMesh == null || bracketLMesh == null ||
                cylinder12Mesh == null || lampBaseMesh == null || diffuserDomeMesh == null || quadMesh == null ||
                backpackBodyMesh == null || backpackTrimMesh == null || cardboardBoxMesh == null || mirrorFrameMesh == null || hangingJacketMesh == null)
            {
                Debug.LogError("[HallwayEntranceStageApplicator] Gerekli meshlerden biri yuklenemedi!");
                return;
            }

            // Mevcut uyumlu materyaller
            Material lightOakMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/WarmOakWood_Mat.mat");
            Material doorFrameMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/DoorFrame_Mat.mat");
            Material cabLightGrayMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/KitchenCabinet_Cream_Mat.mat");
            Material cabSeamMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/KitchenCabinet_Seam_Mat.mat");
            Material anthraciteMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/KitchenHandle_Anthracite_Mat.mat");
            Material brushedMetalMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/KitchenMetal_Matte_Mat.mat");
            Material jacketFabricMat = AssetDatabase.LoadAssetAtPath<Material>(JacketSmokeMatPath);
            Material milkWhiteDiffuserMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/CeilingDiffuser_MilkWhite_Mat.mat");
            Material contactShadowMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/LivingRoomContactShadow_Mat.mat");
            Material porcelainWhiteMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/KitchenPorcelain_Mat.mat");

            // Yeni koridor & giriş materyalleri
            Material wallArtMat = AssetDatabase.LoadAssetAtPath<Material>(WallArtMatPath);
            Material runnerRugMat = AssetDatabase.LoadAssetAtPath<Material>(RunnerRugMatPath);
            Material doormatMat = AssetDatabase.LoadAssetAtPath<Material>(DoormatMatPath);
            Material mirrorGlassMat = AssetDatabase.LoadAssetAtPath<Material>(MirrorGlassMatPath);
            Material redKitMat = AssetDatabase.LoadAssetAtPath<Material>(RedKitMatPath);
            Material cardboardMat = AssetDatabase.LoadAssetAtPath<Material>(CardboardMatPath);
            Material entranceFloorMat = AssetDatabase.LoadAssetAtPath<Material>(EntranceFloorMatPath);

            if (lightOakMat == null || doorFrameMat == null || cabLightGrayMat == null || cabSeamMat == null ||
                anthraciteMat == null || brushedMetalMat == null || jacketFabricMat == null ||
                milkWhiteDiffuserMat == null || contactShadowMat == null || porcelainWhiteMat == null ||
                wallArtMat == null || runnerRugMat == null || doormatMat == null || mirrorGlassMat == null ||
                redKitMat == null || cardboardMat == null || entranceFloorMat == null)
            {
                Debug.LogError("[HallwayEntranceStageApplicator] Gerekli materyallerden biri yuklenemedi!");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoGroupName);
            int undoGroup = Undo.GetCurrentGroup();

            try
            {
                // İdempotent temizlik: yalnızca koridor ve giriş kök nesnelerini kaldır (yatak odası, salon, mutfağa dokunma!)
                for (int i = 0; i < HallwayRootGroupNames.Length; i++)
                {
                    Transform existing = furnitureRoot.Find(HallwayRootGroupNames[i]);
                    if (existing != null)
                    {
                        Undo.DestroyObjectImmediate(existing.gameObject);
                    }
                }

                // 0. GİRİŞ ZEMİNİ: Siyah-beyaz dama kaldır -> açık gri büyük ebatlı mat porselen seramik (yalnızca Floor_Entrance!)
                Transform floorEntrance = houseRoot.transform.Find("Floors_And_Ceiling/Floor_Entrance");
                MeshRenderer feMr = (floorEntrance != null) ? floorEntrance.GetComponent<MeshRenderer>() : null;
                if (feMr != null)
                {
                    Undo.RecordObject(feMr, UndoGroupName);
                    feMr.sharedMaterial = entranceFloorMat;
                    EditorUtility.SetDirty(feMr);
                }

                // 0B. ANA ÇIKIŞ KAPISI: Modern çelik apartman kapısı görsel panel ve metal kol detayları (menteşe/collider/E korunur!)
                ApplyModernSteelMainExitDoorDetails(houseRoot.transform, flushPanelMesh, cylinder12Mesh, anthraciteMat, brushedMetalMat);

                // 1. KORİDOR: Modern İnce Duvar Konsolu (Kuzey orta duvar X:[-0.55..+0.55], Z:[+1.63..+1.91], 1.35m açık geçiş!)
                GameObject consoleObj = BuildHallwayConsole(
                    furnitureRoot, tableTopMesh, flushPanelMesh, modernHandleMesh, bracketLMesh, quadMesh,
                    lightOakMat, cabLightGrayMat, cabSeamMat, anthraciteMat, contactShadowMat);

                // 2. KORİDOR: Minimalist Çerçeveli Gerçekçi Geyik Tablosu (Konsol üstü merkezli X=0.00, Y=+1.58, Z=+1.904)
                GameObject wallArtObj = BuildHallwayWallArt(
                    furnitureRoot, mirrorFrameMesh, flushPanelMesh, lightOakMat, wallArtMat);

                // 3. GİRİŞ: Modern Açık Meşe & Açık Gri Ayakkabılık (Doğu duvarı X:[+4.54..+4.90], Z:[-2.07..-0.83])
                GameObject shoeCabObj = BuildEntranceShoeCabinet(
                    furnitureRoot, tableTopMesh, tableLegMesh, flushPanelMesh, modernHandleMesh, bracketLMesh, quadMesh,
                    lightOakMat, cabLightGrayMat, cabSeamMat, anthraciteMat, contactShadowMat);

                // 4. GİRİŞ: Duvara Sabit Minimalist Portmanto + Modern Açık Füme Low-Poly Mont (Doğu duvarı X=+4.90, Z=-0.25)
                GameObject coatRackObj = BuildEntranceCoatRack(
                    furnitureRoot, flushPanelMesh, cylinder12Mesh, bracketLMesh, hangingJacketMesh,
                    lightOakMat, anthraciteMat, brushedMetalMat, jacketFabricMat);

                // 5. GİRİŞ: Modern Çerçeveli Ayna (Ayakkabılık üstü X=+4.90, Z=-1.45, Y=+1.56)
                GameObject mirrorObj = BuildEntranceWallMirror(
                    furnitureRoot, mirrorFrameMesh, flushPanelMesh, anthraciteMat, mirrorGlassMat);

                // 6. ETKİLEŞİMLİ DEPREM ÇANTASI (Ayakkabılık üstünde kolay erişilebilir, çıkış yolunu engellemez!)
                GameObject kitObj = BuildEarthquakeKitBackpack(
                    furnitureRoot, backpackBodyMesh, backpackTrimMesh, flushPanelMesh,
                    redKitMat, anthraciteMat, porcelainWhiteMat);

                // 7. ETKİLEŞİMLİ KALDIRILABİLİR ÇIKIŞ ENGELİ (Ana çıkış kapısı önünde, E ile güvenli kenara kaldırılır!)
                GameObject obstacleObj = BuildExitObstacleCardboardBox(
                    furnitureRoot, cardboardBoxMesh, quadMesh, cardboardMat, contactShadowMat);

                // 8. MİMARİ DETAYLAR: 3 Tavan Armatürü, Kaymaz Koridor Halısı, Giriş Paspası, Süpürgelikler
                GameObject detailsObj = BuildHallwayEntranceDetails(
                    furnitureRoot, flushPanelMesh, lampBaseMesh, cylinder12Mesh, diffuserDomeMesh,
                    doorFrameMat, anthraciteMat, milkWhiteDiffuserMat, runnerRugMat, doormatMat);

                Physics.SyncTransforms();

                string verifyReport;
                List<string> verifyErrors;
                if (!VerifyHallwayEntranceComprehensive(
                    furnitureRoot, consoleObj, shoeCabObj, kitObj, obstacleObj, detailsObj,
                    out verifyReport, out verifyErrors))
                {
                    StringBuilder esb = new StringBuilder();
                    for (int e = 0; e < verifyErrors.Count; e++)
                    {
                        esb.AppendFormat("[HATA #{0}] {1} ", e + 1, verifyErrors[e]);
                    }
                    throw new InvalidOperationException(esb.ToString() + "\n" + verifyReport);
                }

                Undo.CollapseUndoOperations(undoGroup);
                SceneView.RepaintAll();
                Debug.Log(verifyReport);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Physics.SyncTransforms();
                SceneView.RepaintAll();
                Debug.LogError("[HallwayEntranceStageApplicator] HATA — TUM DEGISIKLIKLER GERI ALINDI: " + ex.Message);
            }
        }

        // =========================================================================================
        // ASSET ÜRETİMİ (4 Low-Poly Su Geçirmez OBJ + 5 Adet 256x256 Doku + 6 Materyal + Ana Kapı Uyumu)
        // =========================================================================================
        private static bool EnsureHallwayAssetsExist(out string error)
        {
            error = string.Empty;
            string fullModelsDir = Path.Combine(Application.dataPath, "Models/HallwayEntrance");
            if (!Directory.Exists(fullModelsDir)) Directory.CreateDirectory(fullModelsDir);
            string fullTexturesDir = Path.Combine(Application.dataPath, "Textures");
            if (!Directory.Exists(fullTexturesDir)) Directory.CreateDirectory(fullTexturesDir);

            bool needRefresh = false;
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Hallway_EarthquakeBackpack_Body.obj"), MeshVersionMarker, BuildBackpackBodyObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Hallway_EarthquakeBackpack_Trim.obj"), MeshVersionMarker, BuildBackpackTrimObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Hallway_CardboardBox.obj"), MeshVersionMarker, BuildCardboardBoxObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Hallway_WallMirrorFrame.obj"), MeshVersionMarker, BuildMirrorFrameObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Hallway_HangingJacket.obj"), JacketVersionMarker, BuildHangingJacketObj());

            bool regenV2Tex = needRefresh || !File.Exists(Path.Combine(fullTexturesDir, "EntranceFloor_Porcelain256.png"));
            bool regenJacketTex = !File.Exists(Path.Combine(fullTexturesDir, "EntranceJacket_SmokeFabric256.png"));
            needRefresh |= GenerateRunnerRugTexture(Path.Combine(fullTexturesDir, "HallwayRunner_Rug256.png"), regenV2Tex);
            needRefresh |= GenerateDoormatTexture(Path.Combine(fullTexturesDir, "Entrance_Doormat256.png"), regenV2Tex);
            needRefresh |= GenerateRedFabricTexture(Path.Combine(fullTexturesDir, "EarthquakeKit_RedFabric256.png"), regenV2Tex);
            needRefresh |= GenerateCardboardTexture(Path.Combine(fullTexturesDir, "ExitObstacle_Cardboard256.png"), regenV2Tex);
            needRefresh |= GenerateEntrancePorcelainTexture(Path.Combine(fullTexturesDir, "EntranceFloor_Porcelain256.png"), regenV2Tex);
            needRefresh |= GenerateMirrorStaticReflTexture(Path.Combine(fullTexturesDir, "EntranceMirror_StaticRefl256.png"), regenV2Tex);
            needRefresh |= GenerateJacketSmokeFabricTexture(Path.Combine(fullTexturesDir, "EntranceJacket_SmokeFabric256.png"), regenJacketTex);

            if (needRefresh || AssetDatabase.LoadAssetAtPath<Texture2D>(DeerArtTexPath) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(WhiteHorseArtTexPath) == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            string[] objPaths = new string[] { BackpackBodyObjPath, BackpackTrimObjPath, CardboardBoxObjPath, MirrorFrameObjPath, HangingJacketObjPath };
            for (int i = 0; i < objPaths.Length; i++)
            {
                ModelImporter imp = AssetImporter.GetAtPath(objPaths[i]) as ModelImporter;
                if (imp == null)
                {
                    AssetDatabase.ImportAsset(objPaths[i], ImportAssetOptions.ForceSynchronousImport);
                    imp = AssetImporter.GetAtPath(objPaths[i]) as ModelImporter;
                }
                if (imp == null) { error = "ModelImporter alinamadi: " + objPaths[i]; return false; }

                bool changed = false;
                if (imp.isReadable) { imp.isReadable = false; changed = true; }
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
                if (imp.addCollider) { imp.addCollider = false; changed = true; }
                if (Mathf.Abs(imp.globalScale - 1.0f) > 1e-4f) { imp.globalScale = 1.0f; changed = true; }
                if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; changed = true; }
                if (changed) imp.SaveAndReimport();
            }

            ConfigureTexture(DeerArtTexPath, TextureWrapMode.Clamp, 512);
            ConfigureTexture(WhiteHorseArtTexPath, TextureWrapMode.Clamp, 512);
            ConfigureTexture(RunnerRugTexPath, TextureWrapMode.Clamp, 256);
            ConfigureTexture(DoormatTexPath, TextureWrapMode.Repeat, 256);
            ConfigureTexture(RedKitTexPath, TextureWrapMode.Repeat, 256);
            ConfigureTexture(CardboardTexPath, TextureWrapMode.Clamp, 256);
            ConfigureTexture(EntranceFloorTexPath, TextureWrapMode.Repeat, 256);
            ConfigureTexture(MirrorStaticReflTexPath, TextureWrapMode.Clamp, 256);
            ConfigureTexture(JacketSmokeTexPath, TextureWrapMode.Repeat, 256);

            Texture2D deerArtTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DeerArtTexPath);
            Texture2D horseArtTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WhiteHorseArtTexPath);
            Texture2D rugTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RunnerRugTexPath);
            Texture2D matTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DoormatTexPath);
            Texture2D redTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RedKitTexPath);
            Texture2D boxTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CardboardTexPath);
            Texture2D entFloorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EntranceFloorTexPath);
            Texture2D mirrorReflTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MirrorStaticReflTexPath);
            Texture2D jacketSmokeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(JacketSmokeTexPath);

            Shader std = Shader.Find("Standard");
            // 1) Koridor modern gerçekçi geyik tablosu (512x512) & Salon modern gerçekçi beyaz at tablosu (512x512)
            EnsureMat(WallArtMatPath, std, Color.white, deerArtTex, Vector2.one, 0.0f, 0.08f, false, false, false, Color.black);
            Material livingArtMat = AssetDatabase.LoadAssetAtPath<Material>(LivingRoomArtMatPath);
            if (livingArtMat != null && horseArtTex != null)
            {
                livingArtMat.color = Color.white;
                livingArtMat.mainTexture = horseArtTex;
                livingArtMat.mainTextureScale = Vector2.one;
                livingArtMat.SetFloat("_Metallic", 0.0f);
                livingArtMat.SetFloat("_Glossiness", 0.08f);
                livingArtMat.SetFloat("_SpecularHighlights", 0f);
                livingArtMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                EditorUtility.SetDirty(livingArtMat);
            }

            // 2) Giriş büyük ebatlı açık gri mat porselen seramik zemini (siyah-beyaz dama kaldırıldı!)
            EnsureMat(EntranceFloorMatPath, std, new Color(0.92f, 0.93f, 0.93f, 1f), entFloorTex, new Vector2(4.5f, 3.5f), 0.0f, 0.18f, false, false, false, Color.black);
            EnsureMat(RunnerRugMatPath, std, new Color(0.95f, 0.94f, 0.92f, 1f), rugTex, Vector2.one, 0.0f, 0.06f, false, false, false, Color.black);
            EnsureMat(DoormatMatPath, std, Color.white, matTex, new Vector2(2.0f, 1.5f), 0.0f, 0.06f, false, false, false, Color.black);
            // 3) Modern statik yansımalı ayna camı (boş beyaz levha değil; realtime reflection / 2. kamera yok!)
            EnsureMat(MirrorGlassMatPath, std, Color.white, mirrorReflTex, Vector2.one, 0.25f, 0.78f, true, false, true, new Color(0.14f, 0.15f, 0.16f, 1f));
            // 4) Deprem çantası kırmızı ripstop kumaş, çıkış engeli karton koli & açık füme mat mont kumaşı
            EnsureMat(RedKitMatPath, std, Color.white, redTex, new Vector2(3.0f, 3.0f), 0.0f, 0.12f, false, false, false, Color.black);
            EnsureMat(CardboardMatPath, std, Color.white, boxTex, Vector2.one, 0.0f, 0.08f, false, false, false, Color.black);
            EnsureMat(JacketSmokeMatPath, std, Color.white, jacketSmokeTex, new Vector2(3.0f, 3.5f), 0.0f, 0.06f, false, false, true, new Color(0.055f, 0.058f, 0.062f, 1f));

            // 5) Ana çıkış kapısı (MainExitDoor_Mat): modern mat antrasit çelik kapı
            Material mainExitMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/MainExitDoor_Mat.mat");
            if (mainExitMat != null)
            {
                mainExitMat.color = new Color(0.208f, 0.227f, 0.251f, 1f); // #353A40 modern mat antrasit çelik kapı
                mainExitMat.SetFloat("_Metallic", 0.28f);
                mainExitMat.SetFloat("_Glossiness", 0.24f);
                mainExitMat.SetFloat("_SpecularHighlights", 0f);
                mainExitMat.SetFloat("_GlossyReflections", 0f);
                mainExitMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mainExitMat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                EditorUtility.SetDirty(mainExitMat);
            }

            AssetDatabase.SaveAssets();
            return true;
        }

        private static bool WriteObjIfMissingOrOutdated(string fullPath, string marker, string content)
        {
            if (File.Exists(fullPath))
            {
                string existing = File.ReadAllText(fullPath, Encoding.UTF8);
                if (existing.IndexOf(marker, StringComparison.Ordinal) >= 0) return false;
            }
            File.WriteAllText(fullPath, content, new UTF8Encoding(false));
            return true;
        }

        private static void ConfigureTexture(string assetPath, TextureWrapMode wrap, int maxSize)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            bool changed = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; changed = true; }
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
            if (ti.isReadable) { ti.isReadable = false; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        private static void EnsureMat(
            string assetPath, Shader std, Color color, Texture2D mainTex, Vector2 tiling,
            float metallic, float glossiness, bool specularOn, bool instancingOn, bool emissionOn, Color emissionCol)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = (mat == null);
            if (isNew)
            {
                mat = new Material(std);
                mat.name = Path.GetFileNameWithoutExtension(assetPath);
            }
            mat.color = color;
            mat.mainTexture = mainTex;
            mat.mainTextureScale = tiling;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", glossiness);
            mat.SetFloat("_SpecularHighlights", specularOn ? 1f : 0f);
            mat.SetFloat("_GlossyReflections", 0f);
            if (specularOn) mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            else mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            if (emissionOn)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionCol);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }
            mat.enableInstancing = instancingOn;

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, assetPath);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }
        }

        // =========================================================================================
        // 256x256 PROSEDÜREL DOKULAR (CS0266 güvenli saf uint aritmetiği)
        // =========================================================================================
        private static bool GenerateEntrancePorcelainTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            // Büyük ebatlı açık gri mat porselen seramik (ince, düşük kontrastlı derzler)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool grout = (x < 2 || y < 2 || x >= size - 1 || y >= size - 1);
                    if (grout)
                    {
                        px[y * size + x] = new Color(0.845f, 0.850f, 0.855f, 1f);
                    }
                    else
                    {
                        float cloud = Mathf.Sin(x * 0.055f + Mathf.Cos(y * 0.045f) * 1.8f) * 0.012f;
                        uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 63u;
                        float stone = ((h / 63f) - 0.5f) * 0.014f;
                        float v = Mathf.Clamp01(0.935f + cloud + stone);
                        px[y * size + x] = new Color(v * 0.992f, v, v * 1.005f, 1f);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateMirrorStaticReflTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            // Performans dostu statik iç mekân yansıması + diyagonal cam parlama şeritleri (0 ikinci kamera / 0 ağır shader!)
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size; // 0 alt, 1 üst
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Yumuşak bulanık İskandinav giriş yansıması: üstte açık tavan, ortada açık gri duvar & silik kapı silueti, altta sıcak zemin
                    Color c;
                    if (v > 0.72f)
                    {
                        float t = (v - 0.72f) / 0.28f;
                        c = Color.Lerp(new Color(0.76f, 0.80f, 0.83f, 1f), new Color(0.88f, 0.90f, 0.92f, 1f), t);
                    }
                    else if (v > 0.22f)
                    {
                        float t = (v - 0.22f) / 0.50f;
                        c = Color.Lerp(new Color(0.68f, 0.72f, 0.75f, 1f), new Color(0.76f, 0.80f, 0.83f, 1f), t);
                        // Silik karşı oda/duvar geçişi derinliği
                        if (u > 0.22f && u < 0.52f && v > 0.24f && v < 0.68f)
                        {
                            c = Color.Lerp(c, new Color(0.60f, 0.64f, 0.68f, 1f), 0.35f);
                        }
                    }
                    else
                    {
                        float t = v / 0.22f;
                        c = Color.Lerp(new Color(0.62f, 0.64f, 0.65f, 1f), new Color(0.68f, 0.72f, 0.75f, 1f), t);
                    }

                    // İki zarif diyagonal ayna camı ışık yansıması
                    float diag = u * 0.75f + v * 0.65f;
                    float sheen1 = Mathf.Exp(-Mathf.Pow((diag - 0.62f) * 14f, 2f)) * 0.18f;
                    float sheen2 = Mathf.Exp(-Mathf.Pow((diag - 0.80f) * 24f, 2f)) * 0.11f;
                    float edgeVig = 1f - 0.08f * (Mathf.Pow(u - 0.5f, 2f) + Mathf.Pow(v - 0.5f, 2f));
                    px[y * size + x] = new Color(
                        Mathf.Clamp01((c.r + sheen1 + sheen2) * edgeVig),
                        Mathf.Clamp01((c.g + sheen1 + sheen2) * edgeVig),
                        Mathf.Clamp01((c.b + sheen1 * 1.05f + sheen2 * 1.05f) * edgeVig), 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateRunnerRugTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = (x < 10 || x >= size - 10 || y < 14 || y >= size - 14);
                    bool innerLine = (!border && (x < 14 || x >= size - 14 || y < 18 || y >= size - 18));
                    uint h = (((uint)x * 73856093u) ^ ((uint)y * 19349663u)) & 63u;
                    float weave = Mathf.Sin(x * 1.1f) * 0.012f + Mathf.Sin(y * 1.4f) * 0.010f + ((h / 63f) - 0.5f) * 0.024f;
                    float baseV = innerLine ? 0.78f : (border ? 0.85f : 0.90f);
                    float v = Mathf.Clamp01(baseV + weave);
                    px[y * size + x] = new Color(v, v * 0.992f, v * 0.978f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateDoormatTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float rib = Mathf.Sin(y * 0.65f) * 0.025f;
                    uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 63u;
                    float grit = ((h / 63f) - 0.5f) * 0.035f;
                    float v = Mathf.Clamp01(0.30f + rib + grit);
                    px[y * size + x] = new Color(v * 0.97f, v * 0.99f, v * 1.03f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateRedFabricTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Ripstop acil durum kumaşı ince çapraz ızgara dokusu
                    bool grid = ((x % 16 == 0) || (y % 16 == 0));
                    uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 63u;
                    float weave = ((h / 63f) - 0.5f) * 0.025f + (grid ? -0.028f : 0f);
                    float r = Mathf.Clamp01(0.76f + weave);
                    float g = Mathf.Clamp01(0.19f + weave * 0.4f);
                    float b = Mathf.Clamp01(0.18f + weave * 0.4f);
                    px[y * size + x] = new Color(r, g, b, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateCardboardTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool tape = (Mathf.Abs(x - 128) < 12);
                    float flute = Mathf.Sin(y * 0.45f) * 0.012f;
                    uint h = (((uint)x * 73856093u) ^ ((uint)y * 19349663u)) & 63u;
                    float fiber = ((h / 63f) - 0.5f) * 0.032f;
                    if (tape)
                    {
                        float t = Mathf.Clamp01(0.80f + fiber * 0.4f);
                        px[y * size + x] = new Color(t, t * 0.90f, t * 0.72f, 1f);
                    }
                    else
                    {
                        float r = Mathf.Clamp01(0.72f + flute + fiber);
                        float g = Mathf.Clamp01(0.58f + flute + fiber * 0.9f);
                        float b = Mathf.Clamp01(0.41f + flute + fiber * 0.8f);
                        px[y * size + x] = new Color(r, g, b, 1f);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateJacketSmokeFabricTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            // Modern açık füme (#7B828A) mat parka/pamuklu kumaş dokusu (siyah görünmez, kıvrımları net gösterir)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float twill = Mathf.Sin((x + y) * 1.25f) * 0.014f;
                    uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 63u;
                    float weave = ((h / 63f) - 0.5f) * 0.028f;
                    float r = Mathf.Clamp01(0.475f + twill + weave);
                    float g = Mathf.Clamp01(0.500f + twill + weave);
                    float b = Mathf.Clamp01(0.530f + twill + weave);
                    px[y * size + x] = new Color(r, g, b, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        // =========================================================================================
        // SU GEÇİRMEZ LOW-POLY OBJ ÜRETİCİLERİ (Doğru dışa bakan normaller, 0 ters yüzey)
        // =========================================================================================
        private sealed class HallObjBuilder
        {
            private readonly StringBuilder _v = new StringBuilder(2048);
            private readonly StringBuilder _vt = new StringBuilder(512);
            private readonly StringBuilder _vn = new StringBuilder(512);
            private readonly StringBuilder _f = new StringBuilder(2048);
            private int _vCount;
            private int _vtCount;
            private int _vnCount;
            private readonly string _name;

            public HallObjBuilder(string name)
            {
                _name = name;
                AddUV(0f, 0f); AddUV(0f, 1f); AddUV(1f, 1f); AddUV(1f, 0f);
            }

            private int AddV(float x, float y, float z)
            {
                _v.AppendFormat(CultureInfo.InvariantCulture, "v {0:F5} {1:F5} {2:F5}\n", x, y, z);
                return ++_vCount;
            }

            private int AddUV(float u, float v)
            {
                _vt.AppendFormat(CultureInfo.InvariantCulture, "vt {0:F4} {1:F4}\n", u, v);
                return ++_vtCount;
            }

            private int AddN(Vector3 n)
            {
                n.Normalize();
                _vn.AppendFormat(CultureInfo.InvariantCulture, "vn {0:F5} {1:F5} {2:F5}\n", n.x, n.y, n.z);
                return ++_vnCount;
            }

            public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 expectedOutwardNormal)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                int ni = AddN(expectedOutwardNormal);
                int i0 = AddV(p0.x, p0.y, p0.z);
                int i1 = AddV(p1.x, p1.y, p1.z);
                int i2 = AddV(p2.x, p2.y, p2.z);
                int i3 = AddV(p3.x, p3.y, p3.z);

                if (Vector3.Dot(cross, expectedOutwardNormal) >= 0f)
                {
                    _f.AppendFormat("f {0}/1/{4} {1}/2/{4} {2}/3/{4}\n", i0, i1, i2, i3, ni);
                    _f.AppendFormat("f {0}/1/{4} {2}/3/{4} {3}/4/{4}\n", i0, i1, i2, i3, ni);
                }
                else
                {
                    _f.AppendFormat("f {0}/1/{4} {2}/3/{4} {1}/2/{4}\n", i0, i1, i2, i3, ni);
                    _f.AppendFormat("f {0}/1/{4} {3}/4/{4} {2}/3/{4}\n", i0, i1, i2, i3, ni);
                }
            }

            public void AddTri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 expectedOutwardNormal)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                int ni = AddN(expectedOutwardNormal);
                int i0 = AddV(p0.x, p0.y, p0.z);
                int i1 = AddV(p1.x, p1.y, p1.z);
                int i2 = AddV(p2.x, p2.y, p2.z);
                if (Vector3.Dot(cross, expectedOutwardNormal) >= 0f)
                    _f.AppendFormat("f {0}/1/{3} {1}/2/{3} {2}/3/{3}\n", i0, i1, i2, ni);
                else
                    _f.AppendFormat("f {0}/1/{3} {2}/3/{3} {1}/2/{3}\n", i0, i1, i2, ni);
            }

            public void AddBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                AddQuad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up);
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), Vector3.down);
                AddQuad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right);
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left);
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
                AddQuad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back);
            }

            public void AddRoundedRectPrismY(float hx, float hz, float y0, float y1, float r, int cornerSegs, float bevelH, float bevelInset, Vector3 offset)
            {
                r = Mathf.Clamp(r, 0.004f, Mathf.Min(hx, hz) * 0.48f);
                List<Vector2> ring = new List<Vector2>(cornerSegs * 4 + 4);
                Vector2[] centers = new Vector2[]
                {
                    new Vector2(hx - r, hz - r), new Vector2(-hx + r, hz - r),
                    new Vector2(-hx + r, -hz + r), new Vector2(hx - r, -hz + r)
                };
                float[] startAngles = new float[] { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };
                for (int c = 0; c < 4; c++)
                {
                    for (int s = 0; s <= cornerSegs; s++)
                    {
                        float a = startAngles[c] + (s / (float)cornerSegs) * (Mathf.PI * 0.5f);
                        ring.Add(new Vector2(centers[c].x + Mathf.Cos(a) * r, centers[c].y + Mathf.Sin(a) * r));
                    }
                }
                int count = ring.Count;
                float yb0 = y0 + bevelH;
                float yb1 = y1 - bevelH;
                bool hasBevel = (bevelH > 0.001f && bevelInset > 0.001f && yb1 > yb0);
                List<Vector2> inner = null;
                if (hasBevel)
                {
                    inner = new List<Vector2>(count);
                    float sx = Mathf.Max(0.15f, (hx - bevelInset) / Mathf.Max(0.001f, hx));
                    float sz = Mathf.Max(0.15f, (hz - bevelInset) / Mathf.Max(0.001f, hz));
                    for (int i = 0; i < count; i++) inner.Add(new Vector2(ring[i].x * sx, ring[i].y * sz));
                }
                Vector3 topC = offset + new Vector3(0f, y1, 0f);
                Vector3 botC = offset + new Vector3(0f, y0, 0f);
                for (int i = 0; i < count; i++)
                {
                    int n = (i + 1) % count;
                    Vector2 p0 = ring[i], p1 = ring[n];
                    Vector2 e = p1 - p0;
                    if (e.sqrMagnitude < 1e-8f) continue;
                    Vector3 sideN = new Vector3(e.y, 0f, -e.x).normalized;
                    if (Vector3.Dot(sideN, new Vector3(p0.x + p1.x, 0f, p0.y + p1.y)) < 0f) sideN = -sideN;
                    if (hasBevel)
                    {
                        Vector2 q0 = inner[i], q1 = inner[n];
                        AddQuad(offset + new Vector3(p0.x, yb0, p0.y), offset + new Vector3(p1.x, yb0, p1.y),
                                offset + new Vector3(p1.x, yb1, p1.y), offset + new Vector3(p0.x, yb1, p0.y), sideN);
                        AddQuad(offset + new Vector3(p0.x, yb1, p0.y), offset + new Vector3(p1.x, yb1, p1.y),
                                offset + new Vector3(q1.x, y1, q1.y), offset + new Vector3(q0.x, y1, q0.y), (sideN + Vector3.up).normalized);
                        AddTri(topC, offset + new Vector3(q0.x, y1, q0.y), offset + new Vector3(q1.x, y1, q1.y), Vector3.up);
                        AddQuad(offset + new Vector3(q0.x, y0, q0.y), offset + new Vector3(q1.x, y0, q1.y),
                                offset + new Vector3(p1.x, yb0, p1.y), offset + new Vector3(p0.x, yb0, p0.y), (sideN + Vector3.down).normalized);
                        AddTri(botC, offset + new Vector3(q1.x, y0, q1.y), offset + new Vector3(q0.x, y0, q0.y), Vector3.down);
                    }
                    else
                    {
                        AddQuad(offset + new Vector3(p0.x, y0, p0.y), offset + new Vector3(p1.x, y0, p1.y),
                                offset + new Vector3(p1.x, y1, p1.y), offset + new Vector3(p0.x, y1, p0.y), sideN);
                        AddTri(topC, offset + new Vector3(p0.x, y1, p0.y), offset + new Vector3(p1.x, y1, p1.y), Vector3.up);
                        AddTri(botC, offset + new Vector3(p1.x, y0, p1.y), offset + new Vector3(p0.x, y0, p0.y), Vector3.down);
                    }
                }
            }

            public void AddLoftedProfile(Vector3[] centers, float[] rx, float[] rz, float[] foldAmp, int segs, bool capBottom, bool capTop)
            {
                int slices = centers.Length;
                if (slices < 2) return;
                Vector3[,] rings = new Vector3[slices, segs];
                for (int s = 0; s < slices; s++)
                {
                    float fa = (foldAmp != null) ? foldAmp[s] : 0f;
                    for (int i = 0; i < segs; i++)
                    {
                        float a = (i / (float)segs) * Mathf.PI * 2f;
                        // Doğal dikey kumaş kıvrımları (ön/yan yüzeylerde yumuşak dalga)
                        float fold = 1f + fa * Mathf.Sin(a * 3f + 0.6f) * 0.10f + fa * Mathf.Cos(a * 5f) * 0.04f;
                        float px = centers[s].x + Mathf.Cos(a) * rx[s] * fold;
                        float pz = centers[s].z + Mathf.Sin(a) * rz[s] * fold;
                        rings[s, i] = new Vector3(px, centers[s].y, pz);
                    }
                }
                for (int s = 0; s < slices - 1; s++)
                {
                    for (int i = 0; i < segs; i++)
                    {
                        int n = (i + 1) % segs;
                        Vector3 p0 = rings[s, i];
                        Vector3 p1 = rings[s, n];
                        Vector3 p2 = rings[s + 1, n];
                        Vector3 p3 = rings[s + 1, i];
                        Vector3 midC = 0.5f * (centers[s] + centers[s + 1]);
                        Vector3 outN = ((p0 + p1 + p2 + p3) * 0.25f - midC);
                        outN.y *= 0.25f;
                        if (outN.sqrMagnitude < 1e-6f) outN = Vector3.forward;
                        AddQuad(p0, p1, p2, p3, outN.normalized);
                    }
                }
                if (capBottom)
                {
                    for (int i = 0; i < segs; i++)
                    {
                        int n = (i + 1) % segs;
                        AddTri(centers[0], rings[0, n], rings[0, i], Vector3.down);
                    }
                }
                if (capTop)
                {
                    int last = slices - 1;
                    for (int i = 0; i < segs; i++)
                    {
                        int n = (i + 1) % segs;
                        AddTri(centers[last], rings[last, i], rings[last, n], Vector3.up);
                    }
                }
            }

            public string Build()
            {
                StringBuilder sb = new StringBuilder(_v.Length + _vt.Length + _vn.Length + _f.Length + 128);
                sb.AppendFormat("# Low-Poly Mesh: {0}.obj (Unity 2020.3.49f1 Built-In RP)\n", _name);
                sb.AppendFormat("o {0}\ng {0}\n", _name);
                sb.Append(_v);
                sb.Append(_vt);
                sb.Append(_vn);
                sb.Append(_f);
                return sb.ToString();
            }
        }

        private static string BuildBackpackBodyObj()
        {
            // [-0.5..+0.5]^3 gerçekçi kırmızı deprem çantası ana gövde + şişkin ön cep (+Z ön yüz)
            HallObjBuilder b = new HallObjBuilder("Hallway_EarthquakeBackpack_Body");
            // Ana yuvarlatılmış sırt çantası gövdesi (Y: -0.34 .. +0.46)
            b.AddRoundedRectPrismY(0.45f, 0.32f, -0.34f, 0.46f, 0.14f, 3, 0.08f, 0.08f, new Vector3(0f, 0f, -0.04f));
            // Alt ön fermuarlı cep (+Z çıkıntılı)
            b.AddRoundedRectPrismY(0.36f, 0.14f, -0.30f, 0.08f, 0.07f, 2, 0.03f, 0.03f, new Vector3(0f, 0f, +0.34f));
            return MeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildBackpackTrimObj()
        {
            // Mat antrasit takviyeli taban, üst taşıma kulpu, omuz askıları (-Z arka yüz) ve fermuar şeritleri
            HallObjBuilder b = new HallObjBuilder("Hallway_EarthquakeBackpack_Trim");
            // Takviyeli koyu taban (Y: -0.50 .. -0.34)
            b.AddRoundedRectPrismY(0.46f, 0.34f, -0.50f, -0.34f, 0.13f, 3, 0.02f, 0.02f, new Vector3(0f, 0f, -0.02f));
            // Üst taşıma kulpu (Y: +0.44 .. +0.58)
            b.AddBox(-0.18f, -0.11f, 0.44f, 0.56f, -0.08f, 0.00f);
            b.AddBox(+0.11f, +0.18f, 0.44f, 0.56f, -0.08f, 0.00f);
            b.AddBox(-0.18f, +0.18f, 0.52f, 0.58f, -0.08f, 0.00f);
            // 2 dolgulu omuz askısı (-Z arka yüzde)
            b.AddBox(-0.32f, -0.18f, -0.32f, 0.34f, -0.42f, -0.35f);
            b.AddBox(+0.18f, +0.32f, -0.32f, 0.34f, -0.42f, -0.35f);
            // Ana ve ön cep koyu fermuar şeritleri
            b.AddBox(-0.32f, +0.32f, 0.06f, 0.10f, 0.47f, 0.50f);
            b.AddBox(-0.36f, +0.36f, 0.28f, 0.32f, 0.27f, 0.30f);
            return MeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildCardboardBoxObj()
        {
            // [-0.5..+0.5]^3 gerçekçi taşıma kolisi (hafif üst kapak basamağı, 0 çakışma)
            HallObjBuilder b = new HallObjBuilder("Hallway_CardboardBox");
            b.AddBox(-0.50f, 0.50f, -0.50f, 0.46f, -0.50f, 0.50f);
            b.AddBox(-0.49f, 0.49f, 0.46f, 0.50f, -0.49f, 0.49f);
            return MeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildMirrorFrameObj()
        {
            // [-0.5..+0.5]^3 pahsız su geçirmez modern çerçeve (ayna & tablo için ortak, 32 üçgen, 0 Z-fighting!)
            HallObjBuilder b = new HallObjBuilder("Hallway_WallMirrorFrame");
            float ix = 0.44f, iy = 0.45f;
            float z0 = -0.50f, z1 = 0.50f;
            float[,] bars = new float[,] { { -0.50f, -ix, -0.50f, 0.50f }, { ix, 0.50f, -0.50f, 0.50f }, { -ix, ix, iy, 0.50f }, { -ix, ix, -0.50f, -iy } };
            for (int i = 0; i < 4; i++)
            {
                float x0 = bars[i, 0], x1 = bars[i, 1], y0 = bars[i, 2], y1 = bars[i, 3];
                b.AddQuad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
                b.AddQuad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back);
            }
            b.AddQuad(new Vector3(-0.50f, 0.50f, z0), new Vector3(-0.50f, 0.50f, z1), new Vector3(0.50f, 0.50f, z1), new Vector3(0.50f, 0.50f, z0), Vector3.up);
            b.AddQuad(new Vector3(-0.50f, -0.50f, z1), new Vector3(-0.50f, -0.50f, z0), new Vector3(0.50f, -0.50f, z0), new Vector3(0.50f, -0.50f, z1), Vector3.down);
            b.AddQuad(new Vector3(0.50f, -0.50f, z0), new Vector3(0.50f, 0.50f, z0), new Vector3(0.50f, 0.50f, z1), new Vector3(0.50f, -0.50f, z1), Vector3.right);
            b.AddQuad(new Vector3(-0.50f, -0.50f, z1), new Vector3(-0.50f, 0.50f, z1), new Vector3(-0.50f, 0.50f, z0), new Vector3(-0.50f, -0.50f, z0), Vector3.left);
            b.AddQuad(new Vector3(-ix, -iy, z0), new Vector3(-ix, iy, z0), new Vector3(-ix, iy, z1), new Vector3(-ix, -iy, z1), Vector3.right);
            b.AddQuad(new Vector3(ix, -iy, z1), new Vector3(ix, iy, z1), new Vector3(ix, iy, z0), new Vector3(ix, -iy, z0), Vector3.left);
            b.AddQuad(new Vector3(-ix, iy, z0), new Vector3(ix, iy, z0), new Vector3(ix, iy, z1), new Vector3(-ix, iy, z1), Vector3.down);
            b.AddQuad(new Vector3(-ix, -iy, z1), new Vector3(ix, -iy, z1), new Vector3(ix, -iy, z0), new Vector3(-ix, -iy, z0), Vector3.up);
            return MeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildHangingJacketObj()
        {
            // [-0.5..+0.5]^3 anatomik orantılı modern İskandinav parka/mont (askıdan sarkan omuzlar, dik yaka,
            // doğal kumaş kıvrımlı gövde, iki ayrı aşağı sarkan kol ve belirgin manşetler — 0 Cloth Physics!)
            HallObjBuilder b = new HallObjBuilder("Hallway_HangingJacket");

            // 1) Ana gövde + omuzlar + etek dökümü (alttan üste 7 kesit, yumuşak dikey kumaş kıvrımları)
            Vector3[] torsoC = new Vector3[]
            {
                new Vector3(0f, -0.50f, +0.02f), // alt etek ucu (hafif öne dökümlü)
                new Vector3(0f, -0.26f, +0.01f), // kalça/bel altı
                new Vector3(0f, +0.02f, +0.00f), // bel/göğüs altı
                new Vector3(0f, +0.24f, -0.01f), // göğüs
                new Vector3(0f, +0.36f, -0.03f), // doğal eğimli omuzlar
                new Vector3(0f, +0.43f, -0.06f), // askı toplanma noktası (ense)
                new Vector3(0f, +0.49f, -0.05f)  // dik yaka üst kenarı
            };
            float[] torsoRx = new float[] { 0.34f, 0.32f, 0.30f, 0.33f, 0.31f, 0.16f, 0.15f };
            float[] torsoRz = new float[] { 0.28f, 0.25f, 0.24f, 0.27f, 0.24f, 0.20f, 0.22f };
            float[] torsoFold = new float[] { 1.00f, 0.85f, 0.65f, 0.45f, 0.20f, 0.00f, 0.00f };
            b.AddLoftedProfile(torsoC, torsoRx, torsoRz, torsoFold, 14, true, true);

            // 2) Sol kol (omuz başından aşağı doğal kavisli iniş + daralan belirgin manşet)
            Vector3[] leftSleeveC = new Vector3[]
            {
                new Vector3(-0.42f, -0.32f, +0.05f), // manşet alt ucu
                new Vector3(-0.42f, -0.24f, +0.04f), // manşet üstü
                new Vector3(-0.41f, -0.04f, +0.02f), // dirsek
                new Vector3(-0.37f, +0.18f, +0.00f), // üst kol
                new Vector3(-0.27f, +0.34f, -0.02f)  // omuz birleşimi
            };
            float[] sleeveRx = new float[] { 0.072f, 0.088f, 0.098f, 0.105f, 0.100f };
            float[] sleeveRz = new float[] { 0.130f, 0.155f, 0.175f, 0.185f, 0.175f };
            float[] sleeveFold = new float[] { 0.00f, 0.25f, 0.55f, 0.40f, 0.10f };
            b.AddLoftedProfile(leftSleeveC, sleeveRx, sleeveRz, sleeveFold, 10, true, true);

            // 3) Sağ kol (simetrik, hafif doğal asimetriyle gerçekçi duruş)
            Vector3[] rightSleeveC = new Vector3[]
            {
                new Vector3(+0.41f, -0.31f, +0.04f),
                new Vector3(+0.42f, -0.23f, +0.03f),
                new Vector3(+0.41f, -0.03f, +0.02f),
                new Vector3(+0.37f, +0.18f, +0.00f),
                new Vector3(+0.27f, +0.34f, -0.02f)
            };
            b.AddLoftedProfile(rightSleeveC, sleeveRx, sleeveRz, sleeveFold, 10, true, true);

            return JacketVersionMarker + "\n" + b.Build();
        }

        private static void ApplyModernSteelMainExitDoorDetails(
            Transform houseRoot, Mesh flushPanelMesh, Mesh cylMesh, Material anthraciteMat, Material brushedMetalMat)
        {
            Transform doorRoot = houseRoot.Find("Walls_Root/Door_4_MainExit");
            if (doorRoot == null) doorRoot = houseRoot.Find("Door_4_MainExit");
            if (doorRoot == null)
            {
                GameObject found = GameObject.Find("Door_4_MainExit");
                if (found != null) doorRoot = found.transform;
            }
            if (doorRoot == null) return;

            Transform hinge = doorRoot.Find("Door_Hinge_Pivot");
            Transform doorMesh = (hinge != null) ? hinge.Find("Door_Mesh") : null;
            if (doorMesh == null) return;

            // Eski çelik kapı detay kökünü temizle (idempotent) — kapının menteşe, collider ve DoorInteractable'ına dokunma!
            Transform oldDetails = doorMesh.Find("SteelDoor_VisualDetails");
            if (oldDetails != null) Undo.DestroyObjectImmediate(oldDetails.gameObject);

            GameObject det = new GameObject("SteelDoor_VisualDetails");
            Undo.RegisterCreatedObjectUndo(det, UndoGroupName);
            det.layer = 0;
            det.transform.SetParent(doorMesh, false);
            det.transform.localPosition = Vector3.zero;
            det.transform.localRotation = Quaternion.identity;
            det.transform.localScale = Vector3.one;
            BedroomStageCApplicator.ConfigureDynamicNonStatic(det);

            // Door_Mesh local uzayı [-0.5..+0.5]^3 (scale = 0.98 x 2.066 x 0.04) -> her iki yüz (+Z ve -Z) +/-0.50'de
            // 3 zarif yatay fırçalanmış çelik çıta (kapı yüzeyinden +0.08 local = ~3mm önde, 0 Z-fighting, CastShadows=Off!)
            float[] stripY = new float[] { -0.22f, +0.04f, +0.30f };
            for (int i = 0; i < stripY.Length; i++)
            {
                CreatePart(det.transform, "SteelDoor_Trim_In_" + i, flushPanelMesh, brushedMetalMat,
                    new Vector3(0f, stripY[i], +0.58f), Quaternion.identity, new Vector3(0.84f, 0.009f, 0.08f), false, false, false);
                CreatePart(det.transform, "SteelDoor_Trim_Out_" + i, flushPanelMesh, brushedMetalMat,
                    new Vector3(0f, stripY[i], -0.58f), Quaternion.identity, new Vector3(0.84f, 0.009f, 0.08f), false, false, false);
            }

            // Modern dürbün (peephole) halkası (göz hizası Y = +0.23 local -> ~1.52m)
            CreatePart(det.transform, "SteelDoor_Peephole", cylMesh, brushedMetalMat,
                new Vector3(0f, +0.23f, +0.58f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.032f, 0.10f, 0.015f), false, false, false);

            // Kilit rozeti (kolun altında, X=+0.39 local)
            CreatePart(det.transform, "SteelDoor_LockEscutcheon", flushPanelMesh, brushedMetalMat,
                new Vector3(+0.39f, -0.055f, +0.58f), Quaternion.identity, new Vector3(0.055f, 0.045f, 0.08f), false, false, false);

            // Mevcut kapı kolunu fırçalanmış paslanmaz çelik materyale uyarla (konum/collider korunur)
            Transform handleVis = hinge.Find("Door_Handle_Visual");
            if (handleVis != null)
            {
                MeshRenderer hmr = handleVis.GetComponent<MeshRenderer>();
                if (hmr != null)
                {
                    Undo.RecordObject(hmr, UndoGroupName);
                    hmr.sharedMaterial = brushedMetalMat;
                    EditorUtility.SetDirty(hmr);
                }
            }
        }

        // =========================================================================================
        // SAHNE YARDIMCILARI
        // =========================================================================================
        private static GameObject CreatePart(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale,
            bool isStaticPart, bool castShadows, bool receiveShadows = true)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, UndoGroupName);
            go.layer = 0;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            if (isStaticPart) BedroomStageCApplicator.ConfigureStaticNoContributeGI(go);
            else BedroomStageCApplicator.ConfigureDynamicNonStatic(go);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            mr.lightProbeUsage = isStaticPart ? LightProbeUsage.Off : LightProbeUsage.BlendProbes;
            return go;
        }

        private static void CreateShadowQuad(
            Transform parent, string name, Mesh quadMesh, Material shadowMat,
            Vector3 localPos, Vector3 localScale, bool isDynamic)
        {
            GameObject sh = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(sh, UndoGroupName);
            sh.layer = 2;
            sh.transform.SetParent(parent, false);
            sh.transform.localPosition = localPos;
            sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sh.transform.localScale = localScale;
            if (isDynamic) BedroomStageCApplicator.ConfigureDynamicNonStatic(sh);
            else BedroomStageCApplicator.ConfigureStaticNoContributeGI(sh);

            MeshFilter mf = sh.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            MeshRenderer mr = sh.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shadowMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static void AddBoxCol(GameObject go, Vector3 center, Vector3 size)
        {
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = false;
            bc.center = center;
            bc.size = size;
        }

        // =========================================================================================
        // 1) KORİDOR İNCE DUVAR KONSOLU (X=0.00, Z=+1.77, derinlik 28cm -> koridor net geçiş 1.35m!)
        // =========================================================================================
        private static GameObject BuildHallwayConsole(
            Transform furnitureRoot, Mesh tableTopMesh, Mesh flushPanelMesh, Mesh handleMesh, Mesh bracketLMesh, Mesh quadMesh,
            Material lightOakMat, Material cabLightGrayMat, Material cabSeamMat, Material anthraciteMat, Material contactShadowMat)
        {
            GameObject root = new GameObject("Hallway_Console_Table");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(0.0000f, 0.0000f, +1.7700f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // Hafif yuvarlatılmış açık meşe üst tabla (1.10m x 0.28m x 0.032m, Y:[+0.768..+0.800])
            CreatePart(root.transform, "Console_OakTop", tableTopMesh, lightOakMat,
                new Vector3(0f, +0.7840f, 0f), Quaternion.identity, new Vector3(1.1000f, 0.0320f, 0.2800f), true, true);
            // Açık gri ince çekmece gövdesi (Y:[+0.640..+0.768]) + düşük kontrastlı derz arka plakası (-Z odaya bakar)
            CreatePart(root.transform, "Console_Carcass", flushPanelMesh, cabLightGrayMat,
                new Vector3(0f, +0.7040f, +0.0100f), Quaternion.identity, new Vector3(1.0400f, 0.1280f, 0.2400f), true, true);
            CreatePart(root.transform, "Console_SeamBacking", flushPanelMesh, cabSeamMat,
                new Vector3(0f, +0.7040f, -0.1140f), Quaternion.identity, new Vector3(1.0280f, 0.1180f, 0.0040f), true, false, false);
            // 2 simetrik düz çekmece ön yüzü (14mm orta derz, -Z odaya bakar)
            CreatePart(root.transform, "Console_Drawer_L", flushPanelMesh, cabLightGrayMat,
                new Vector3(-0.2600f, +0.7040f, -0.1270f), Quaternion.identity, new Vector3(0.5060f, 0.1120f, 0.0180f), true, false);
            CreatePart(root.transform, "Console_Drawer_R", flushPanelMesh, cabLightGrayMat,
                new Vector3(+0.2600f, +0.7040f, -0.1270f), Quaternion.identity, new Vector3(0.5060f, 0.1120f, 0.0180f), true, false);
            // Mat antrasit yatay yekpare kulplar (-Z dışa çıkıntı -> Euler(0,+90,0) * Euler(90,0,0))
            Quaternion faceSouthHandleRot = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            CreatePart(root.transform, "Console_Handle_L", handleMesh, anthraciteMat,
                new Vector3(-0.2600f, +0.7040f, -0.1360f), faceSouthHandleRot, new Vector3(0.0200f, 0.1200f, 0.0180f), true, false, false);
            CreatePart(root.transform, "Console_Handle_R", handleMesh, anthraciteMat,
                new Vector3(+0.2600f, +0.7040f, -0.1360f), faceSouthHandleRot, new Vector3(0.0200f, 0.1200f, 0.0180f), true, false, false);

            // 4 ince mat antrasit metal ayak + alt destek çubuğu
            Vector3[] legs = new Vector3[]
            {
                new Vector3(-0.4900f, +0.3200f, -0.1000f), new Vector3(+0.4900f, +0.3200f, -0.1000f),
                new Vector3(-0.4900f, +0.3200f, +0.1000f), new Vector3(+0.4900f, +0.3200f, +0.1000f)
            };
            for (int i = 0; i < 4; i++)
            {
                CreatePart(root.transform, "Console_Leg_" + (i + 1), flushPanelMesh, anthraciteMat,
                    legs[i], Quaternion.identity, new Vector3(0.0240f, 0.6400f, 0.0240f), true, true);
            }
            CreatePart(root.transform, "Console_LowerCrossbar", flushPanelMesh, anthraciteMat,
                new Vector3(0f, +0.1400f, +0.1000f), Quaternion.identity, new Vector3(0.9800f, 0.0180f, 0.0180f), true, false);

            // Deprem duvar sabitleme L-braketleri (Kuzey duvarına sabitli)
            CreatePart(root.transform, "Console_WallBracket_L", bracketLMesh, anthraciteMat,
                new Vector3(-0.3600f, +0.7400f, +0.1350f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.045f, 0.036f, 0.040f), true, false, false);
            CreatePart(root.transform, "Console_WallBracket_R", bracketLMesh, anthraciteMat,
                new Vector3(+0.3600f, +0.7400f, +0.1350f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.045f, 0.036f, 0.040f), true, false, false);

            CreateShadowQuad(root.transform, "ContactShadow_HallwayConsole", quadMesh, contactShadowMat,
                new Vector3(0f, +0.0018f, 0f), new Vector3(1.2200f, 0.3800f, 1.0f), false);

            AddBoxCol(root, new Vector3(0f, +0.4000f, 0f), new Vector3(1.1000f, 0.8000f, 0.2800f));
            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Koridor Konsolu", "İncele",
                "Koridor Konsolu: İnce profilli mobilyalar tahliye koridorunu daraltmaz ve duvara L-braketle sabitlenerek devrilme riskini ortadan kaldırır.");
            return root;
        }

        // =========================================================================================
        // 2) KORİDOR MİNİMALİST ÇERÇEVELİ DUVAR TABLOSU (X=0.00, Y=+1.58, Z=+1.904)
        // =========================================================================================
        private static GameObject BuildHallwayWallArt(
            Transform furnitureRoot, Mesh frameMesh, Mesh flushPanelMesh, Material lightOakMat, Material artMat)
        {
            GameObject root = new GameObject("Hallway_WallArt_Frame");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(0.0000f, +1.5800f, +1.9040f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            CreatePart(root.transform, "WallArt_OakFrame", frameMesh, lightOakMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.9000f, 0.6200f, 0.0260f), true, false);
            CreatePart(root.transform, "WallArt_Canvas", flushPanelMesh, artMat,
                new Vector3(0f, 0f, +0.0040f), Quaternion.identity, new Vector3(0.8000f, 0.5600f, 0.0080f), true, false, true);
            return root;
        }

        // =========================================================================================
        // 3) GİRİŞ MODERN AÇIK MEŞE & AÇIK GRİ AYAKKABILIK (Doğu duvarı X=+4.72, Z=-1.45)
        // =========================================================================================
        private static GameObject BuildEntranceShoeCabinet(
            Transform furnitureRoot, Mesh tableTopMesh, Mesh tableLegMesh, Mesh flushPanelMesh, Mesh handleMesh, Mesh bracketLMesh, Mesh quadMesh,
            Material lightOakMat, Material cabLightGrayMat, Material cabSeamMat, Material anthraciteMat, Material contactShadowMat)
        {
            GameObject root = new GameObject("Entrance_ShoeCabinet");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(+4.7200f, 0.0000f, -1.4500f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // Açık meşe yuvarlatılmış üst tabla (Y:[+0.888..+0.920], 0.36m derinlik x 1.24m genişlik)
            CreatePart(root.transform, "ShoeCab_OakTop", tableTopMesh, lightOakMat,
                new Vector3(0f, +0.9040f, 0f), Quaternion.identity, new Vector3(0.3600f, 0.0320f, 1.2400f), true, true);
            // Açık gri gövde (Y:[+0.140..+0.888]) + düşük kontrastlı derz plakası (-X odaya bakar)
            CreatePart(root.transform, "ShoeCab_Carcass", flushPanelMesh, cabLightGrayMat,
                new Vector3(+0.0120f, +0.5140f, 0f), Quaternion.identity, new Vector3(0.3200f, 0.7480f, 1.2000f), true, true);
            CreatePart(root.transform, "ShoeCab_SeamBacking", flushPanelMesh, cabSeamMat,
                new Vector3(-0.1520f, +0.5140f, 0f), Quaternion.identity, new Vector3(0.0040f, 0.7340f, 1.1840f), true, false, false);

            // 2 geniş modern devrilir ayakkabılık çekmecesi (üst/alt 14mm temiz kesintisiz derz, -X odaya bakar)
            CreatePart(root.transform, "ShoeCab_Drawer_Upper", flushPanelMesh, cabLightGrayMat,
                new Vector3(-0.1650f, +0.7010f, 0f), Quaternion.identity, new Vector3(0.0200f, 0.3540f, 1.1760f), true, false);
            CreatePart(root.transform, "ShoeCab_Drawer_Lower", flushPanelMesh, cabLightGrayMat,
                new Vector3(-0.1650f, +0.3270f, 0f), Quaternion.identity, new Vector3(0.0200f, 0.3540f, 1.1760f), true, false);
            // Alt açık meşe zarif kaide çıtası
            CreatePart(root.transform, "ShoeCab_OakBottomTrim", flushPanelMesh, lightOakMat,
                new Vector3(0f, +0.1300f, 0f), Quaternion.identity, new Vector3(0.3400f, 0.0200f, 1.2200f), true, false);

            // Mat antrasit ince modern yatay kulplar (-X dışa çıkıntı -> Euler(0,180,0) * Euler(90,0,0))
            Quaternion faceWestHandleRot = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            Vector3 hScale = new Vector3(0.0220f, 0.2200f, 0.0180f);
            CreatePart(root.transform, "ShoeCab_Handle_Upper", handleMesh, anthraciteMat,
                new Vector3(-0.1750f, +0.8150f, 0f), faceWestHandleRot, hScale, true, false, false);
            CreatePart(root.transform, "ShoeCab_Handle_Lower", handleMesh, anthraciteMat,
                new Vector3(-0.1750f, +0.4410f, 0f), faceWestHandleRot, hScale, true, false, false);

            // 4 zarif konik mat antrasit ayak (Kitchen_DiningTableLeg.obj -> Y:[0.00..+0.12])
            Vector3[] legs = new Vector3[]
            {
                new Vector3(-0.1250f, +0.0600f, -0.5550f), new Vector3(+0.1350f, +0.0600f, -0.5550f),
                new Vector3(-0.1250f, +0.0600f, +0.5550f), new Vector3(+0.1350f, +0.0600f, +0.5550f)
            };
            for (int i = 0; i < 4; i++)
            {
                CreatePart(root.transform, "ShoeCab_Leg_" + (i + 1), tableLegMesh, anthraciteMat,
                    legs[i], Quaternion.identity, new Vector3(0.0320f, 0.1220f, 0.0320f), true, false);
            }
            // Duvar sabitleme L-braketleri (Doğu duvarına sabitli)
            CreatePart(root.transform, "ShoeCab_WallBracket_S", bracketLMesh, anthraciteMat,
                new Vector3(+0.1750f, +0.8600f, -0.4200f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.050f, 0.040f, 0.042f), true, false, false);
            CreatePart(root.transform, "ShoeCab_WallBracket_N", bracketLMesh, anthraciteMat,
                new Vector3(+0.1750f, +0.8600f, +0.4200f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.050f, 0.040f, 0.042f), true, false, false);

            CreateShadowQuad(root.transform, "ContactShadow_ShoeCabinet", quadMesh, contactShadowMat,
                new Vector3(-0.0200f, +0.0018f, 0f), new Vector3(0.4600f, 1.3600f, 1.0f), false);

            AddBoxCol(root, new Vector3(0f, +0.4600f, 0f), new Vector3(0.3600f, 0.9200f, 1.2400f));
            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Giriş Ayakkabılığı", "İncele",
                "Giriş Ayakkabılığı: Duvara sabitlenmiş ve çıkış koridoru dışında konumlandırılmıştır; üstündeki acil durum çantasına kolay erişim sağlar.");
            return root;
        }

        // =========================================================================================
        // 4) GİRİŞ DUVARA SABİT MİNİMALİST PORTMANTO + MODERN AÇIK FÜME MONT (Doğu duvarı X=+4.90, Z=-0.25)
        // =========================================================================================
        private static GameObject BuildEntranceCoatRack(
            Transform furnitureRoot, Mesh flushPanelMesh, Mesh cylMesh, Mesh bracketLMesh, Mesh hangingJacketMesh,
            Material lightOakMat, Material anthraciteMat, Material brushedMetalMat, Material jacketFabricMat)
        {
            GameObject root = new GameObject("Entrance_CoatRack");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(+4.9050f, +1.5800f, -0.2500f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // Açık meşe askı paneli (Y=+1.58)
            CreatePart(root.transform, "CoatRack_OakRail", flushPanelMesh, lightOakMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.0220f, 0.1400f, 0.8800f), true, false);
            // 5 adet mat antrasit silindirik askılık (-X odaya uzanır)
            for (int i = 0; i < 5; i++)
            {
                float zOff = -0.3400f + i * 0.1700f;
                CreatePart(root.transform, "CoatRack_Hook_" + (i + 1), cylMesh, anthraciteMat,
                    new Vector3(-0.0450f, 0f, zOff), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.0220f, 0.0720f, 0.0220f), true, false, false);
                CreatePart(root.transform, "CoatRack_HookCap_" + (i + 1), cylMesh, anthraciteMat,
                    new Vector3(-0.0800f, +0.0120f, zOff), Quaternion.identity, new Vector3(0.0260f, 0.0180f, 0.0260f), true, false, false);
            }
            // Askı #2 (Z=-0.170, X=-0.080, Y=+0.012) üzerinde doğal asılı açık füme modern mont:
            // Ön yüz (-X odaya bakar -> Euler(0,-90,0)), omuzlar/kollar/yaka/fermuar/manşetler belirgin!
            CreatePart(root.transform, "CoatRack_HangingJacket", hangingJacketMesh, jacketFabricMat,
                new Vector3(-0.1050f, -0.3550f, -0.1700f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.4600f, 0.7400f, 0.1700f), true, true, true);
            // Askı halkası (montun ense noktasını doğrudan Askı #2'ye bağlar)
            CreatePart(root.transform, "CoatRack_HangingJacket_Loop", flushPanelMesh, anthraciteMat,
                new Vector3(-0.0820f, +0.0080f, -0.1700f), Quaternion.identity, new Vector3(0.0240f, 0.0300f, 0.0140f), true, false, false);
            // Ön metal fermuar hattı + fermuar tutacağı (-X odaya bakan gövde ön yüzünde temiz çıkıntı)
            CreatePart(root.transform, "CoatRack_HangingJacket_Zipper", flushPanelMesh, brushedMetalMat,
                new Vector3(-0.1530f, -0.3850f, -0.1700f), Quaternion.identity, new Vector3(0.0060f, 0.5600f, 0.0100f), true, false, false);
            // 2 eğimli yan cep biyesi + 2 manşet bandı (mat antrasit kontrast detaylar)
            CreatePart(root.transform, "CoatRack_HangingJacket_Pocket_S", flushPanelMesh, anthraciteMat,
                new Vector3(-0.1510f, -0.5150f, -0.2550f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.0060f, 0.0950f, 0.0120f), true, false, false);
            CreatePart(root.transform, "CoatRack_HangingJacket_Pocket_N", flushPanelMesh, anthraciteMat,
                new Vector3(-0.1510f, -0.5150f, -0.0850f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.0060f, 0.0950f, 0.0120f), true, false, false);
            CreatePart(root.transform, "CoatRack_HangingJacket_Cuff_S", cylMesh, anthraciteMat,
                new Vector3(-0.1140f, -0.5750f, -0.3620f), Quaternion.identity, new Vector3(0.0480f, 0.0360f, 0.0680f), true, false, false);
            CreatePart(root.transform, "CoatRack_HangingJacket_Cuff_N", cylMesh, anthraciteMat,
                new Vector3(-0.1120f, -0.5680f, +0.0200f), Quaternion.identity, new Vector3(0.0480f, 0.0360f, 0.0680f), true, false, false);

            // Üst şapka/çanta rafı (Y=+1.90) + 2 mat antrasit konsol braketi
            CreatePart(root.transform, "CoatRack_TopShelf", flushPanelMesh, lightOakMat,
                new Vector3(-0.1050f, +0.3200f, 0f), Quaternion.identity, new Vector3(0.2200f, 0.0260f, 0.8800f), true, true);
            CreatePart(root.transform, "CoatRack_ShelfBracket_S", bracketLMesh, anthraciteMat,
                new Vector3(-0.0600f, +0.2750f, -0.3200f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.110f, 0.080f, 0.024f), true, false, false);
            CreatePart(root.transform, "CoatRack_ShelfBracket_N", bracketLMesh, anthraciteMat,
                new Vector3(-0.0600f, +0.2750f, +0.3200f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.110f, 0.080f, 0.024f), true, false, false);

            AddBoxCol(root, new Vector3(-0.0800f, +0.1600f, 0f), new Vector3(0.2200f, 0.4800f, 0.8800f));
            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Duvar Portmantosu", "İncele",
                "Minimalist Portmanto: Zemini boş bırakarak giriş geçişini ferah tutar ve duvara sağlam dübellerle sabitlenmiştir.");
            return root;
        }

        // =========================================================================================
        // 5) GİRİŞ MODERN ÇERÇEVELİ AYNA (Doğu duvarı, ayakkabılık üstü X=+4.904, Z=-1.45, Y=+1.56)
        // =========================================================================================
        private static GameObject BuildEntranceWallMirror(
            Transform furnitureRoot, Mesh frameMesh, Mesh flushPanelMesh, Material anthraciteMat, Material mirrorGlassMat)
        {
            GameObject root = new GameObject("Entrance_WallMirror");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(+4.9040f, +1.5600f, -1.4500f);
            root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            CreatePart(root.transform, "Mirror_AnthraciteFrame", frameMesh, anthraciteMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.7200f, 0.9600f, 0.0260f), true, false);
            CreatePart(root.transform, "Mirror_GlassPane", flushPanelMesh, mirrorGlassMat,
                new Vector3(0f, 0f, +0.0040f), Quaternion.identity, new Vector3(0.6400f, 0.8700f, 0.0080f), true, false, false);
            return root;
        }

        // =========================================================================================
        // 6) ETKİLEŞİMLİ DEPREM ÇANTASI (Ayakkabılık üstü X=+4.70, Y=+0.92, Z=-1.80)
        // =========================================================================================
        private static GameObject BuildEarthquakeKitBackpack(
            Transform furnitureRoot, Mesh bodyMesh, Mesh trimMesh, Mesh flushPanelMesh,
            Material redKitMat, Material anthraciteMat, Material whiteCrossMat)
        {
            GameObject root = new GameObject("EarthquakeKit_Backpack");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            // Ayakkabılık üstü Y=+0.920m -> çanta yüksekliği 0.44m -> merkez Y=+1.140m, ön yüz (-X odaya bakar -> Euler(0,-90,0))
            root.transform.localPosition = new Vector3(+4.7000f, +1.1400f, -1.8000f);
            root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            Vector3 kitScale = new Vector3(0.3200f, 0.4400f, 0.2200f);
            CreatePart(root.transform, "Backpack_RedBody", bodyMesh, redKitMat,
                Vector3.zero, Quaternion.identity, kitScale, false, true);
            CreatePart(root.transform, "Backpack_AnthraciteTrim", trimMesh, anthraciteMat,
                Vector3.zero, Quaternion.identity, kitScale, false, false, false);
            // Ön cep üzerinde sade beyaz acil durum (+) işareti (0 Z-fighting: ön cep +Z=0.48*0.22=+0.1056m -> +0.110m)
            CreatePart(root.transform, "Backpack_Cross_H", flushPanelMesh, whiteCrossMat,
                new Vector3(0f, -0.0480f, +0.1100f), Quaternion.identity, new Vector3(0.0680f, 0.0200f, 0.0050f), false, false, false);
            CreatePart(root.transform, "Backpack_Cross_V", flushPanelMesh, whiteCrossMat,
                new Vector3(0f, -0.0480f, +0.1100f), Quaternion.identity, new Vector3(0.0200f, 0.0680f, 0.0050f), false, false, false);

            AddBoxCol(root, Vector3.zero, new Vector3(0.3400f, 0.4600f, 0.2400f));
            root.AddComponent<EarthquakeKitInteractable>();
            return root;
        }

        // =========================================================================================
        // 7) ETKİLEŞİMLİ KALDIRILABİLİR ÇIKIŞ ENGELİ (Ana çıkış kapısı önü X=+2.75, Z=-2.35)
        // =========================================================================================
        private static GameObject BuildExitObstacleCardboardBox(
            Transform furnitureRoot, Mesh boxMesh, Mesh quadMesh, Material cardboardMat, Material contactShadowMat)
        {
            GameObject root = new GameObject("ExitObstacle_CardboardBox");
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            // Ana çıkış kapısı (X=+2.75, Z=-3.22) önünde durur; yanlarda >1.1m boşluk -> oyuncu asla sıkışmaz!
            root.transform.localPosition = new Vector3(+2.7500f, 0.0000f, -2.3500f);
            root.transform.localRotation = Quaternion.Euler(0f, 11f, 0f);
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            CreatePart(root.transform, "Obstacle_CardboardVisual", boxMesh, cardboardMat,
                new Vector3(0f, +0.2200f, 0f), Quaternion.identity, new Vector3(0.5600f, 0.4400f, 0.4400f), false, true);
            CreateShadowQuad(root.transform, "ContactShadow_ExitObstacle", quadMesh, contactShadowMat,
                new Vector3(0f, +0.0018f, 0f), new Vector3(0.6800f, 0.5600f, 1.0f), true);

            AddBoxCol(root, new Vector3(0f, +0.2200f, 0f), new Vector3(0.5600f, 0.4400f, 0.4400f));
            ExitObstacleInteractable obs = root.AddComponent<ExitObstacleInteractable>();
            obs.ConfigureClearedTransform(new Vector3(+0.9200f, 0.0000f, -2.8200f), Vector3.zero);
            EditorUtility.SetDirty(obs);
            return root;
        }

        // =========================================================================================
        // 8) MİMARİ DETAYLAR: 3 TAVAN ARMATÜRÜ, KAYMAZ KORİDOR HALISI, GİRİŞ PASPASI VE SÜPÜRGELİKLER
        // =========================================================================================
        private static GameObject BuildHallwayEntranceDetails(
            Transform furnitureRoot, Mesh flushPanelMesh, Mesh lampBaseMesh, Mesh cylMesh, Mesh diffuserMesh,
            Material doorFrameMat, Material anthraciteMat, Material diffuserMat, Material runnerRugMat, Material doormatMat)
        {
            GameObject root = new GameObject(DetailsRootName);
            Undo.RegisterCreatedObjectUndo(root, UndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // 1) Modern Tavan Armatürleri (2 Koridor + 1 Giriş — 0 yeni realtime ışık!)
            BuildCeilingFixture(root.transform, "CeilingFixture_Corridor_West", new Vector3(-2.0000f, +2.7900f, +1.1000f),
                lampBaseMesh, cylMesh, diffuserMesh, anthraciteMat, diffuserMat);
            BuildCeilingFixture(root.transform, "CeilingFixture_Corridor_East", new Vector3(+2.0000f, +2.7900f, +1.1000f),
                lampBaseMesh, cylMesh, diffuserMesh, anthraciteMat, diffuserMat);
            BuildCeilingFixture(root.transform, "CeilingFixture_Entrance", new Vector3(+2.7500f, +2.7900f, -1.5500f),
                lampBaseMesh, cylMesh, diffuserMesh, anthraciteMat, diffuserMat);

            // 2) İnce Kaymaz Modern Koridor Halısı ve Giriş Paspası (CastShadows=Off, Collider yok)
            CreatePart(root.transform, "Rug_Corridor_Runner", flushPanelMesh, runnerRugMat,
                new Vector3(0.0000f, +0.0025f, +1.1000f), Quaternion.identity, new Vector3(4.4000f, 0.0040f, 0.8800f), true, false, true);
            CreatePart(root.transform, "Entrance_Doormat", flushPanelMesh, doormatMat,
                new Vector3(+2.7500f, +0.0030f, -2.7200f), Quaternion.identity, new Vector3(1.0000f, 0.0050f, 0.6200f), true, false, true);

            // 3) Koridor Süpürgelikleri (Flush BookshelfPanel_Flush.obj, +2mm duvardan temiz, kapı kasalarıyla 0 çakışma)
            GameObject bbCor = new GameObject("Baseboards_Corridor_Root");
            Undo.RegisterCreatedObjectUndo(bbCor, UndoGroupName);
            bbCor.transform.SetParent(root.transform, false);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(bbCor);

            CreatePart(bbCor.transform, "Baseboard_Corridor_West", flushPanelMesh, doorFrameMat,
                new Vector3(-4.9120f, +0.0360f, +1.1000f), Quaternion.identity, new Vector3(0.0120f, 0.0720f, 1.6200f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_East", flushPanelMesh, doorFrameMat,
                new Vector3(+4.9120f, +0.0360f, +1.1000f), Quaternion.identity, new Vector3(0.0120f, 0.0720f, 1.6200f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_North_A", flushPanelMesh, doorFrameMat,
                new Vector3(-3.7300f, +0.0360f, +1.9120f), Quaternion.identity, new Vector3(2.3400f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_North_B", flushPanelMesh, doorFrameMat,
                new Vector3(0.0000f, +0.0360f, +1.9120f), Quaternion.identity, new Vector3(2.8600f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_North_C", flushPanelMesh, doorFrameMat,
                new Vector3(+3.7300f, +0.0360f, +1.9120f), Quaternion.identity, new Vector3(2.3400f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_South_A", flushPanelMesh, doorFrameMat,
                new Vector3(-3.7300f, +0.0360f, +0.2880f), Quaternion.identity, new Vector3(2.3400f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_South_B", flushPanelMesh, doorFrameMat,
                new Vector3(+0.0150f, +0.0360f, +0.2880f), Quaternion.identity, new Vector3(2.8900f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbCor.transform, "Baseboard_Corridor_South_C", flushPanelMesh, doorFrameMat,
                new Vector3(+4.2100f, +0.0360f, +0.2880f), Quaternion.identity, new Vector3(1.3800f, 0.0720f, 0.0120f), true, false);

            // 4) Giriş Süpürgelikleri
            GameObject bbEnt = new GameObject("Baseboards_Entrance_Root");
            Undo.RegisterCreatedObjectUndo(bbEnt, UndoGroupName);
            bbEnt.transform.SetParent(root.transform, false);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(bbEnt);

            CreatePart(bbEnt.transform, "Baseboard_Entrance_West", flushPanelMesh, doorFrameMat,
                new Vector3(+0.5880f, +0.0360f, -1.5500f), Quaternion.identity, new Vector3(0.0120f, 0.0720f, 3.3100f), true, false);
            CreatePart(bbEnt.transform, "Baseboard_Entrance_East", flushPanelMesh, doorFrameMat,
                new Vector3(+4.9120f, +0.0360f, -1.5500f), Quaternion.identity, new Vector3(0.0120f, 0.0720f, 3.3100f), true, false);
            CreatePart(bbEnt.transform, "Baseboard_Entrance_North_L", flushPanelMesh, doorFrameMat,
                new Vector3(+1.0400f, +0.0360f, +0.1120f), Quaternion.identity, new Vector3(0.8900f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbEnt.transform, "Baseboard_Entrance_North_R", flushPanelMesh, doorFrameMat,
                new Vector3(+4.2100f, +0.0360f, +0.1120f), Quaternion.identity, new Vector3(1.3800f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbEnt.transform, "Baseboard_Entrance_South_L", flushPanelMesh, doorFrameMat,
                new Vector3(+1.3900f, +0.0360f, -3.2120f), Quaternion.identity, new Vector3(1.5800f, 0.0720f, 0.0120f), true, false);
            CreatePart(bbEnt.transform, "Baseboard_Entrance_South_R", flushPanelMesh, doorFrameMat,
                new Vector3(+4.1000f, +0.0360f, -3.2120f), Quaternion.identity, new Vector3(1.5800f, 0.0720f, 0.0120f), true, false);

            return root;
        }

        private static void BuildCeilingFixture(
            Transform parent, string name, Vector3 pos,
            Mesh lampBaseMesh, Mesh cylMesh, Mesh diffuserMesh, Material rimMat, Material diffuserMat)
        {
            GameObject fixture = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(fixture, UndoGroupName);
            fixture.layer = 0;
            fixture.transform.SetParent(parent, false);
            fixture.transform.localPosition = pos;
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(fixture);

            CreatePart(fixture.transform, "Fixture_Base_Canopy", lampBaseMesh, rimMat,
                new Vector3(0f, -0.0115f, 0f), Quaternion.Euler(180f, 0f, 0f), new Vector3(0.3600f, 0.0120f, 0.3600f), true, false);
            CreatePart(fixture.transform, "Fixture_Outer_MetalRing", cylMesh, rimMat,
                new Vector3(0f, -0.0320f, 0f), Quaternion.identity, new Vector3(0.3700f, 0.0140f, 0.3700f), true, false);
            CreatePart(fixture.transform, "Fixture_Glass_Diffuser", diffuserMesh, diffuserMat,
                new Vector3(0f, -0.0680f, 0f), Quaternion.identity, new Vector3(0.3300f, 0.0240f, 0.3300f), true, false);
        }

        // =========================================================================================
        // 9) KAPSAMLI KORİDOR & GİRİŞ DOĞRULAMA
        // =========================================================================================
        private static bool VerifyHallwayEntranceComprehensive(
            Transform furnitureRoot, GameObject consoleObj, GameObject shoeCabObj, GameObject kitObj, GameObject obsObj, GameObject detailsObj,
            out string report, out List<string> errors)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            errors = new List<string>();
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine("=== [3. GÜN: KORİDOR VE GİRİŞ ALANI DOĞRULAMA RAPORU] ===");

            // 1. Koridor geçiş açıklığı (>= 1.25 m)
            Bounds bConsole = ComputeBounds(consoleObj.transform);
            float corridorClearCm = (bConsole.min.z - 0.28f) * 100f; // 1.63 - 0.28 = 135 cm!
            if (corridorClearCm < 100f) errors.Add("Koridor konsolu geçiş genişliğini 100 cm altına düşürüyor!");
            sb.AppendFormat(inv, "  1. Koridor Geçiş Açıklığı & Konsol        : {0} (Net Geçiş:{1:F1}cm >= 100cm)\n",
                corridorClearCm >= 100f ? "DOĞRULANDI" : "HATALI", corridorClearCm);

            // 2. Giriş ayakkabılık & kemer/kapı geçişi
            Bounds bShoe = ComputeBounds(shoeCabObj.transform);
            float entranceClearXCm = (bShoe.min.x - 3.28f) * 100f; // 4.54 - 3.28 = 126 cm kapı sağ kenarından uzak!
            if (entranceClearXCm < 80f) errors.Add("Giriş ayakkabılığı ana çıkış kapısına çok yakın!");
            sb.AppendFormat(inv, "  2. Giriş Ayakkabılık & Çıkış Kapısı Ayrımı: {0} (Kapıdan Uzaklık:+{1:F1}cm)\n",
                entranceClearXCm >= 80f ? "DOĞRULANDI" : "HATALI", entranceClearXCm);

            // 3. Etkileşimli Deprem Çantası ve Kaldırılabilir Çıkış Engeli
            bool kitOk = (kitObj.GetComponent<EarthquakeKitInteractable>() != null && kitObj.GetComponent<BoxCollider>() != null);
            bool obsOk = (obsObj.GetComponent<ExitObstacleInteractable>() != null && obsObj.GetComponent<BoxCollider>() != null);
            if (!kitOk) errors.Add("EarthquakeKit_Backpack etkileşim veya collider bileşeni eksik!");
            if (!obsOk) errors.Add("ExitObstacle_CardboardBox etkileşim veya collider bileşeni eksik!");
            sb.AppendFormat(inv, "  3. Deprem Çantası & Çıkış Engeli          : {0} (Kit={1} | Obstacle={2})\n",
                (kitOk && obsOk) ? "DOĞRULANDI" : "HATALI", kitOk ? "OK" : "ERR", obsOk ? "OK" : "ERR");

            // 4. Mevcut yatak odası, salon ve mutfak koruması
            bool roomsIntact = (furnitureRoot.Find("DiningTable_Kitchen") != null &&
                                furnitureRoot.Find("StageC_LivingRoom_Details_Root") != null &&
                                furnitureRoot.Find("StageC_Bedroom_Details_Root") != null);
            if (!roomsIntact) errors.Add("Mevcut yatak odası, salon veya mutfak köklerinden biri eksik!");
            sb.AppendFormat(inv, "  4. Yatak Odası, Salon & Mutfak Koruması   : {0}\n", roomsIntact ? "DOĞRULANDI" : "HATALI");

            report = sb.ToString();
            return errors.Count == 0;
        }

        private static Bounds ComputeBounds(Transform root)
        {
            MeshRenderer[] mrs = root.GetComponentsInChildren<MeshRenderer>(true);
            bool has = false;
            Bounds b = new Bounds(root.position, Vector3.zero);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i].gameObject.layer == 2) continue;
                if (!has) { b = mrs[i].bounds; has = true; }
                else b.Encapsulate(mrs[i].bounds);
            }
            return b;
        }
    }
}
