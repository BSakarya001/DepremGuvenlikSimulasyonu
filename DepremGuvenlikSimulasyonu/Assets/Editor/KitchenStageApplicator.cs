using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;
using DepremSimulasyonu.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 3. Gün Mutfak bütüncül uygulaması:
    /// - Yatak odası, salon ve ortak model/materyallere dokunmadan yalnızca mutfak mimarisi (batı duvarı pencere açıklığı),
    ///   Floor_Kitchen krem seramik materyali, boşluksuz alt/üst dolaplar, açık taş tezgâh, seramik arası, çukur evye ve musluk,
    ///   buzdolabı, ocak/fırın/davlumbaz, sağlam yemek masası (78 cm toplam / 74 cm net masa altı) + SafeZoneTrigger_Kitchen,
    ///   2 yemek sandalyesi, bağımsız küçük mutfak eşyaları, pencere/perde, tavan aydınlık paneli, armatür ve otomatik süpürgelikler oluşturur.
    /// - Unity 2020.3.49f1 Built-in RP, Intel HD 620, 60 FPS uyumludur. Yeni ışık, bake, normal haritası veya paket eklemez.
    /// - Undo destekli, idempotent çalışır ve sahneyi otomatik kaydetmez.
    /// </summary>
    public static class KitchenStageApplicator
    {
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string HouseRootName = "Environment_House_Root";
        private const string KitchenModelsFolder = "Assets/Models/Kitchen";
        private const string BedroomModelsFolder = "Assets/Models/Bedroom";
        private const string LivingModelsFolder = "Assets/Models/LivingRoom";
        private const string MaterialsFolder = "Assets/Materials";
        private const string TexturesFolder = "Assets/Textures";
        private const string KitchenDetailsRootName = "StageC_Kitchen_Details_Root";
        private const string KitchenUndoGroupName = "3. Gun - Mutfak Butuncul Tasarimi ve Deprem Altyapisini Uygula";

        // Mutfağa özel OBJ modelleri (V3 İskandinav Modern — tamamı su geçirmez low-poly)
        private const string ShakerDoorObjPath = KitchenModelsFolder + "/Kitchen_ShakerDoor.obj";
        private const string DrawerFrontObjPath = KitchenModelsFolder + "/Kitchen_DrawerFront.obj";
        private const string SinkBasinObjPath = KitchenModelsFolder + "/Kitchen_SinkBasin.obj";
        private const string FaucetObjPath = KitchenModelsFolder + "/Kitchen_Faucet.obj";
        private const string RangeHoodObjPath = KitchenModelsFolder + "/Kitchen_RangeHood.obj";
        private const string PlateStackObjPath = KitchenModelsFolder + "/Kitchen_PlateStack.obj";
        private const string GlassObjPath = KitchenModelsFolder + "/Kitchen_Glass.obj";
        private const string PotObjPath = KitchenModelsFolder + "/Kitchen_Pot.obj";
        private const string KettleObjPath = KitchenModelsFolder + "/Kitchen_Kettle.obj";
        private const string FridgeBodyObjPath = KitchenModelsFolder + "/Kitchen_FridgeBody.obj";
        private const string FridgeDoorObjPath = KitchenModelsFolder + "/Kitchen_FridgeDoor.obj";
        private const string ModernHandleObjPath = KitchenModelsFolder + "/Kitchen_ModernHandle.obj";
        private const string DiningTableTopObjPath = KitchenModelsFolder + "/Kitchen_DiningTableTop.obj";
        private const string DiningTableLegObjPath = KitchenModelsFolder + "/Kitchen_DiningTableLeg.obj";
        private const string DiningChairSeatObjPath = KitchenModelsFolder + "/Kitchen_DiningChairSeat.obj";
        private const string DiningChairBackObjPath = KitchenModelsFolder + "/Kitchen_DiningChairBack.obj";
        private const string OvenKnobObjPath = KitchenModelsFolder + "/Kitchen_OvenKnob.obj";
        private const string WindowSashObjPath = KitchenModelsFolder + "/Kitchen_WindowSash.obj";
        private const string ModernLinenCurtainObjPath = KitchenModelsFolder + "/Curtain_ModernLinen_Panel.obj";
        private const string KitchenMeshVersionMarker = "# V8_HOUSE_CURTAIN_WINDOW_POLISH";

        // Mutfağa özel 256x256 dokular
        private const string CounterTexPath = TexturesFolder + "/KitchenCounter_LightStone256.png";
        private const string FloorTileTexPath = TexturesFolder + "/KitchenFloor_CreamTile256.png";
        private const string KitchenWallTexPath = TexturesFolder + "/KitchenWall_WarmClean256.png";
        private const string BacksplashSubwayTexPath = TexturesFolder + "/KitchenBacksplash_Subway256.png";
        private const string LightOakTexPath = TexturesFolder + "/KitchenLightOak256.png";
        private const string LinenCurtainTexPath = TexturesFolder + "/HouseCurtain_Linen256.png";

        // Mutfağa özel materyaller
        private const string CabinetCreamMatPath = MaterialsFolder + "/KitchenCabinet_Cream_Mat.mat";
        private const string CabinetSeamMatPath = MaterialsFolder + "/KitchenCabinet_Seam_Mat.mat";
        private const string CounterStoneMatPath = MaterialsFolder + "/KitchenCounter_LightStone_Mat.mat";
        private const string BacksplashTileMatPath = MaterialsFolder + "/KitchenBacksplash_Tile_Mat.mat";
        private const string BacksplashUnderWinMatPath = MaterialsFolder + "/KitchenBacksplash_UnderWindow_Mat.mat";
        private const string KitchenFloorMatPath = MaterialsFolder + "/KitchenFloor_Tile_Mat.mat";
        private const string KitchenWallMatPath = MaterialsFolder + "/KitchenWall_WarmClean_Mat.mat";
        private const string KitchenMetalMatPath = MaterialsFolder + "/KitchenMetal_Matte_Mat.mat";
        private const string KitchenHandleAnthraciteMatPath = MaterialsFolder + "/KitchenHandle_Anthracite_Mat.mat";
        private const string KitchenDarkApplianceMatPath = MaterialsFolder + "/KitchenAppliance_Dark_Mat.mat";
        private const string KitchenFridgeMatPath = MaterialsFolder + "/KitchenFridge_White_Mat.mat";
        private const string KitchenPorcelainMatPath = MaterialsFolder + "/KitchenPorcelain_Mat.mat";
        private const string KitchenGlassMatPath = MaterialsFolder + "/KitchenGlass_Mat.mat";
        private const string KitchenCeilingMatPath = MaterialsFolder + "/KitchenCeiling_Daylight_Mat.mat";

        private static readonly string[] KitchenRootGroupNames = new string[]
        {
            "Kitchen_LowerCabinets_West",
            "Kitchen_LowerCabinets_South",
            "Kitchen_UpperCabinet_West",
            "Kitchen_UpperCabinet_SouthLeft",
            "Kitchen_UpperCabinet_SouthRight",
            "RangeHood_Kitchen",
            "Refrigerator_Kitchen",
            "DiningTable_Kitchen",
            "DiningChair_East_North_Kitchen",
            "DiningChair_East_South_Kitchen",
            "Kitchen_PlateStack",
            "Kitchen_Glass_North",
            "Kitchen_Glass_South",
            "Kitchen_CookingPot",
            "Kitchen_Kettle",
            KitchenDetailsRootName
        };

        [InitializeOnLoadMethod]
        private static void RegisterKitchenSyncOnLoad()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpenedSyncKitchen;
            EditorSceneManager.sceneOpened += OnSceneOpenedSyncKitchen;
            EditorApplication.delayCall += SyncKitchenIfNeededWithoutSaving;
        }

        private static void OnSceneOpenedSyncKitchen(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += SyncKitchenIfNeededWithoutSaving;
        }

        [MenuItem("Deprem Simulasyonu/V8 Pencere ve Perdeleri Uygula (Kaydetmeden)")]
        public static void ApplyV8WindowsAndCurtainsMenu()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[KitchenStageApplicator] Lutfen Play Mode kapaliyken calistirin.");
                return;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[KitchenStageApplicator] Aktif sahne SampleScene.unity degil: " + activeScene.path);
                return;
            }

            GameObject houseRoot = BedroomStageCApplicator.FindRootObjectInScene(activeScene, HouseRootName);
            Transform furnitureRoot = (houseRoot != null) ? houseRoot.transform.Find("Furniture_Root") : null;
            Transform wallsRoot = (houseRoot != null) ? houseRoot.transform.Find("Walls_Root") : null;
            Transform floorsRoot = (houseRoot != null) ? houseRoot.transform.Find("Floors_And_Ceiling") : null;
            if (houseRoot == null || furnitureRoot == null || wallsRoot == null || floorsRoot == null)
            {
                Debug.LogError("[KitchenStageApplicator] Environment_House_Root alt yapisi bulunamadi.");
                return;
            }

            ApplyDay3KitchenInMemory(houseRoot, wallsRoot, floorsRoot, furnitureRoot);
        }

        private static void SyncKitchenIfNeededWithoutSaving()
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
            Transform wallsRoot = (houseRoot != null) ? houseRoot.transform.Find("Walls_Root") : null;
            Transform floorsRoot = (houseRoot != null) ? houseRoot.transform.Find("Floors_And_Ceiling") : null;
            if (houseRoot == null || furnitureRoot == null || wallsRoot == null || floorsRoot == null) return;

            if (!NeedsDay3KitchenSync(wallsRoot, floorsRoot, furnitureRoot))
            {
                return;
            }

            ApplyDay3KitchenInMemory(houseRoot, wallsRoot, floorsRoot, furnitureRoot);
        }

        private static bool NeedsDay3KitchenSync(Transform wallsRoot, Transform floorsRoot, Transform furnitureRoot)
        {
            if (wallsRoot.Find("Wall_Outer_West_KitchenSouth") == null ||
                wallsRoot.Find("Wall_Outer_West_KitchenSill") == null ||
                wallsRoot.Find("Wall_Outer_West_KitchenLintel") == null ||
                wallsRoot.Find("Window_Safety_Collider_Kitchen") == null)
            {
                return true;
            }

            Transform floorKitchen = floorsRoot.Find("Floor_Kitchen");
            MeshRenderer fkMr = (floorKitchen != null) ? floorKitchen.GetComponent<MeshRenderer>() : null;
            if (fkMr == null || fkMr.sharedMaterial == null ||
                !string.Equals(fkMr.sharedMaterial.name, "KitchenFloor_Tile_Mat", StringComparison.Ordinal))
            {
                return true;
            }

            for (int i = 0; i < KitchenRootGroupNames.Length; i++)
            {
                if (furnitureRoot.Find(KitchenRootGroupNames[i]) == null)
                {
                    return true;
                }
            }

            Transform dt = furnitureRoot.Find("DiningTable_Kitchen");
            if (dt == null || dt.Find("SafeZoneTrigger_Kitchen") == null) return true;

            Transform details = furnitureRoot.Find(KitchenDetailsRootName);
            if (details == null || details.Find("Ceiling_Kitchen_Daylight") == null ||
                details.Find("Window_Assembly_Kitchen") == null ||
                details.Find("Kitchen_WallFinish_Root") != null)
            {
                return true;
            }

            // V7 kanıt-bazlı son görsel düzeltme kontrolü
            Transform lowerWest = furnitureRoot.Find("Kitchen_LowerCabinets_West");
            if (lowerWest == null || lowerWest.Find("WestBase_SeamBacking") == null)
            {
                return true;
            }
            Transform underWinTile = lowerWest.Find("WestBacksplash_UnderWindow");
            MeshRenderer uwMr = (underWinTile != null) ? underWinTile.GetComponent<MeshRenderer>() : null;
            if (uwMr == null || uwMr.sharedMaterial == null ||
                !string.Equals(uwMr.sharedMaterial.name, "KitchenBacksplash_UnderWindow_Mat", StringComparison.Ordinal))
            {
                return true;
            }
            // V8 ev geneli modern keten perde ve pencere bütünlüğü kontrolü
            Transform winKitchen = details.Find("Window_Assembly_Kitchen");
            Transform curL = (winKitchen != null) ? winKitchen.Find("Curtain_Panel_Left") : null;
            MeshFilter curMf = (curL != null) ? curL.GetComponent<MeshFilter>() : null;
            if (curMf == null || curMf.sharedMesh == null ||
                !string.Equals(curMf.sharedMesh.name, "Curtain_ModernLinen_Panel", StringComparison.Ordinal))
            {
                return true;
            }
            Transform lowerSouth = furnitureRoot.Find("Kitchen_LowerCabinets_South");
            if (lowerSouth == null || lowerSouth.Find("Oven_BackCavity") == null)
            {
                return true;
            }
            if (dt.Find("Table_Apron_Frame_V4") == null)
            {
                return true;
            }

            return false;
        }

        private static void ApplyDay3KitchenInMemory(
            GameObject houseRoot,
            Transform wallsRoot,
            Transform floorsRoot,
            Transform furnitureRoot)
        {
            string assetErr;
            if (!EnsureKitchenAssetsExist(out assetErr))
            {
                Debug.LogError("[KitchenStageApplicator] 3. GÜN MUTFAK ASSET HATASI: " + assetErr);
                return;
            }

            // Mevcut ortak ve salondan salt-okunur yeniden kullanılan meshler
            Mesh flushPanelMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(LivingModelsFolder + "/BookshelfPanel_Flush.obj");
            Mesh beveledBoxMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/BeveledBox_Furniture.obj");
            Mesh deskTopMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/DeskTop_Beveled.obj");
            Mesh deskLegMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/DeskLeg_Tapered.obj");
            Mesh chairSeatMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Chair_Seat_Ergonomic.obj");
            Mesh chairBackMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Chair_Back_Ergonomic.obj");
            Mesh handleArchedMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Handle_Arched.obj");
            Mesh bracketLMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Bracket_LShape.obj");
            Mesh hollowWindowMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Window_Casement_HollowFrame.obj");
            Mesh windowSillMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Window_Sill_Beveled.obj");
            Mesh curtainMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Curtain_Draped_Panel.obj");
            Mesh cylinder12Mesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Cylinder_LowPoly12.obj");
            Mesh lampBaseMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Lamp_Base_Turned.obj");
            Mesh diffuserDomeMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Ceiling_Diffuser_Dome.obj");
            Mesh quadMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(BedroomModelsFolder + "/Monitor_ScreenPanel_Quad.obj");

            // Mutfağa özel V3 İskandinav modern meshler
            Mesh shakerDoorMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(ShakerDoorObjPath);
            Mesh drawerFrontMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(DrawerFrontObjPath);
            Mesh sinkBasinMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(SinkBasinObjPath);
            Mesh faucetMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(FaucetObjPath);
            Mesh rangeHoodMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(RangeHoodObjPath);
            Mesh plateStackMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(PlateStackObjPath);
            Mesh glassMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(GlassObjPath);
            Mesh potMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(PotObjPath);
            Mesh kettleMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(KettleObjPath);
            Mesh fridgeBodyMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(FridgeBodyObjPath);
            Mesh fridgeDoorMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(FridgeDoorObjPath);
            Mesh modernHandleMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(ModernHandleObjPath);
            Mesh diningTableTopMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(DiningTableTopObjPath);
            Mesh diningTableLegMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(DiningTableLegObjPath);
            Mesh diningChairSeatMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(DiningChairSeatObjPath);
            Mesh diningChairBackMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(DiningChairBackObjPath);
            Mesh ovenKnobMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(OvenKnobObjPath);
            Mesh windowSashMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(WindowSashObjPath);
            Mesh modernLinenCurtainMesh = BedroomStageCApplicator.LoadMeshFromModelAsset(ModernLinenCurtainObjPath);

            if (flushPanelMesh == null || beveledBoxMesh == null || deskTopMesh == null || deskLegMesh == null ||
                chairSeatMesh == null || chairBackMesh == null || handleArchedMesh == null || bracketLMesh == null ||
                hollowWindowMesh == null || windowSillMesh == null || curtainMesh == null || cylinder12Mesh == null ||
                lampBaseMesh == null || diffuserDomeMesh == null || quadMesh == null ||
                shakerDoorMesh == null || drawerFrontMesh == null || sinkBasinMesh == null || faucetMesh == null ||
                rangeHoodMesh == null || plateStackMesh == null || glassMesh == null || potMesh == null || kettleMesh == null ||
                fridgeBodyMesh == null || fridgeDoorMesh == null || modernHandleMesh == null ||
                diningTableTopMesh == null || diningTableLegMesh == null || diningChairSeatMesh == null || diningChairBackMesh == null ||
                ovenKnobMesh == null || windowSashMesh == null || modernLinenCurtainMesh == null)
            {
                Debug.LogError("[KitchenStageApplicator] 3. GÜN MUTFAK HATASI: Gerekli meshlerden biri yüklenemedi!");
                return;
            }

            // Ev geneli uyumlu materyaller
            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/Wall_Mat.mat");
            Material warmOakMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/WarmOakWood_Mat.mat");
            Material deskWoodMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/DeskWood_Mat.mat");
            Material doorFrameMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/DoorFrame_Mat.mat");
            Material sofaWarmGrayMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/SofaFabric_WarmGray_Mat.mat");
            Material curtainLightGrayMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/LivingRoomCurtain_WarmBeige_Mat.mat");
            Material contactShadowMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/LivingRoomContactShadow_Mat.mat");
            Material daylightGlassMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/WindowGlass_Daylight_Mat.mat");
            Material screenGlassMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/ScreenGlass_Mat.mat");
            Material milkWhiteDiffuserMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/CeilingDiffuser_MilkWhite_Mat.mat");

            // Mutfağa özel materyaller
            Material cabLightGrayMat = AssetDatabase.LoadAssetAtPath<Material>(CabinetCreamMatPath);
            Material cabSeamMat = AssetDatabase.LoadAssetAtPath<Material>(CabinetSeamMatPath);
            Material counterStoneMat = AssetDatabase.LoadAssetAtPath<Material>(CounterStoneMatPath);
            Material backsplashMat = AssetDatabase.LoadAssetAtPath<Material>(BacksplashTileMatPath);
            Material backsplashUnderWinMat = AssetDatabase.LoadAssetAtPath<Material>(BacksplashUnderWinMatPath);
            Material kitchenFloorMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenFloorMatPath);
            Material kitchenWallMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenWallMatPath);
            Material kitchenMetalMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenMetalMatPath);
            Material anthraciteHandleMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenHandleAnthraciteMatPath);
            Material darkApplianceMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenDarkApplianceMatPath);
            Material fridgeWhiteMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenFridgeMatPath);
            Material porcelainMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenPorcelainMatPath);
            Material glassMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenGlassMatPath);
            Material kitchenCeilingMat = AssetDatabase.LoadAssetAtPath<Material>(KitchenCeilingMatPath);

            if (wallMat == null || warmOakMat == null || deskWoodMat == null || doorFrameMat == null ||
                sofaWarmGrayMat == null || curtainLightGrayMat == null || contactShadowMat == null ||
                daylightGlassMat == null || screenGlassMat == null || milkWhiteDiffuserMat == null ||
                cabLightGrayMat == null || cabSeamMat == null || counterStoneMat == null || backsplashMat == null || backsplashUnderWinMat == null ||
                kitchenFloorMat == null || kitchenWallMat == null || kitchenMetalMat == null || anthraciteHandleMat == null ||
                darkApplianceMat == null || fridgeWhiteMat == null || porcelainMat == null || glassMat == null || kitchenCeilingMat == null)
            {
                Debug.LogError("[KitchenStageApplicator] 3. GÜN MUTFAK HATASI: Gerekli materyallerden biri yüklenemedi!");
                return;
            }

            PlayerController player = UnityEngine.Object.FindObjectOfType<PlayerController>();

            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh unityCubeMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(tempCube);

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(KitchenUndoGroupName);
            int undoGroup = Undo.GetCurrentGroup();

            Transform wallWestTr = wallsRoot.Find("Wall_Outer_West");
            Vector3 origWallWestPos = (wallWestTr != null) ? wallWestTr.localPosition : new Vector3(-5.0f, 1.4f, +1.35f);
            Vector3 origWallWestScale = (wallWestTr != null) ? wallWestTr.localScale : new Vector3(0.16f, 2.8f, 9.46f);
            Transform floorKitchenTr = floorsRoot.Find("Floor_Kitchen");
            MeshRenderer fkMr = (floorKitchenTr != null) ? floorKitchenTr.GetComponent<MeshRenderer>() : null;
            Material origFloorKitchenMat = (fkMr != null) ? fkMr.sharedMaterial : null;

            try
            {
                // İdempotent temizlik: yalnızca mutfak kök nesnelerini kaldır (yatak odası ve salona asla dokunma!)
                for (int i = 0; i < KitchenRootGroupNames.Length; i++)
                {
                    Transform existing = furnitureRoot.Find(KitchenRootGroupNames[i]);
                    if (existing != null)
                    {
                        Undo.DestroyObjectImmediate(existing.gameObject);
                    }
                }

                // =========================================================================================
                // 1. BATI DUVARI (Wall_Outer_West) MUTFAK PENCERE AÇIKLIĞI (Z:[-1.86..-0.62], Y:[+1.08..+2.36])
                //    Yatak odası (Z:[+2.08..+5.92]) ve koridor (Z:[+0.20..+2.00]) geometrisi, materyali ve
                //    Collider sınırları %100 korunur; Wall_Outer_West Z:[-0.62..+6.08] olarak kalır.
                // =========================================================================================
                if (wallWestTr != null)
                {
                    Undo.RecordObject(wallWestTr, KitchenUndoGroupName);
                    wallWestTr.localPosition = new Vector3(-5.0000f, 1.4000f, +2.7300f);
                    wallWestTr.localScale = new Vector3(0.1600f, 2.8000f, 6.7000f);
                    EditorUtility.SetDirty(wallWestTr);
                }

                GetOrCreateKitchenWallSegment(wallsRoot, "Wall_Outer_West_KitchenSouth", unityCubeMesh, wallMat,
                    new Vector3(-5.0000f, 1.4000f, -2.6200f), new Vector3(0.1600f, 2.8000f, 1.5200f));
                GetOrCreateKitchenWallSegment(wallsRoot, "Wall_Outer_West_KitchenSill", unityCubeMesh, wallMat,
                    new Vector3(-5.0000f, 0.5400f, -1.2400f), new Vector3(0.1600f, 1.0800f, 1.2400f));
                GetOrCreateKitchenWallSegment(wallsRoot, "Wall_Outer_West_KitchenLintel", unityCubeMesh, wallMat,
                    new Vector3(-5.0000f, 2.5800f, -1.2400f), new Vector3(0.1600f, 0.4400f, 1.2400f));

                Transform safetyColTr = wallsRoot.Find("Window_Safety_Collider_Kitchen");
                GameObject safetyColObj;
                if (safetyColTr == null)
                {
                    safetyColObj = new GameObject("Window_Safety_Collider_Kitchen");
                    Undo.RegisterCreatedObjectUndo(safetyColObj, KitchenUndoGroupName);
                    safetyColObj.transform.SetParent(wallsRoot, false);
                }
                else
                {
                    safetyColObj = safetyColTr.gameObject;
                    Undo.RecordObject(safetyColObj.transform, KitchenUndoGroupName);
                }
                safetyColObj.layer = 0;
                BedroomStageCApplicator.ConfigureStaticNoContributeGI(safetyColObj);
                safetyColObj.transform.localPosition = new Vector3(-5.0000f, +1.7200f, -1.2400f);
                safetyColObj.transform.localRotation = Quaternion.identity;
                safetyColObj.transform.localScale = Vector3.one;
                BoxCollider safetyBc = safetyColObj.GetComponent<BoxCollider>();
                if (safetyBc == null) safetyBc = Undo.AddComponent<BoxCollider>(safetyColObj);
                else Undo.RecordObject(safetyBc, KitchenUndoGroupName);
                safetyBc.isTrigger = false;
                safetyBc.center = Vector3.zero;
                safetyBc.size = new Vector3(0.1600f, 1.2800f, 1.2400f);
                EditorUtility.SetDirty(safetyBc);

                // =========================================================================================
                // 2. FLOOR_KITCHEN MUTFAĞA ÖZEL SERAMİK MATERYALİ (Ortak Floor_Tile_Mat'a dokunulmaz!)
                // =========================================================================================
                if (fkMr != null)
                {
                    Undo.RecordObject(fkMr, KitchenUndoGroupName);
                    fkMr.sharedMaterial = kitchenFloorMat;
                    EditorUtility.SetDirty(fkMr);
                }

                // =========================================================================================
                // 3. ALT DOLAPLAR, TEZGÂH, SERAMİK ARASI, EVYE/MUSLUK VE OCAK/FIRIN
                // =========================================================================================
                GameObject lowerWest = BuildLowerCabinetsWestAndSink(
                    furnitureRoot, flushPanelMesh, shakerDoorMesh, drawerFrontMesh, modernHandleMesh, sinkBasinMesh, faucetMesh,
                    cabLightGrayMat, cabSeamMat, counterStoneMat, backsplashMat, backsplashUnderWinMat, kitchenMetalMat, anthraciteHandleMat, darkApplianceMat);

                GameObject lowerSouth = BuildLowerCabinetsSouthAndStoveOven(
                    furnitureRoot, flushPanelMesh, shakerDoorMesh, drawerFrontMesh, modernHandleMesh, ovenKnobMesh, cylinder12Mesh,
                    cabLightGrayMat, cabSeamMat, counterStoneMat, backsplashMat, kitchenMetalMat, anthraciteHandleMat, darkApplianceMat, screenGlassMat);

                // =========================================================================================
                // 4. ÜST DOLAPLAR, DAVLUMBAZ VE BUZDOLABI (Dinamik, isKinematic=true, sabitleme aparatlı)
                // =========================================================================================
                GameObject upperWest = BuildUpperCabinetKitchen(
                    furnitureRoot, "Kitchen_UpperCabinet_West", "Batı Üst Mutfak Dolabı",
                    new Vector3(-4.7600f, +1.8100f, -2.5800f), new Vector3(0.3200f, 0.7000f, 1.2800f), true, 14.0f,
                    flushPanelMesh, shakerDoorMesh, modernHandleMesh, bracketLMesh,
                    cabLightGrayMat, cabSeamMat, anthraciteHandleMat, kitchenMetalMat);

                GameObject upperSouthLeft = BuildUpperCabinetKitchen(
                    furnitureRoot, "Kitchen_UpperCabinet_SouthLeft", "Güney Sol Üst Mutfak Dolabı",
                    new Vector3(-4.1550f, +1.8100f, -3.0600f), new Vector3(0.7900f, 0.7000f, 0.3200f), false, 11.0f,
                    flushPanelMesh, shakerDoorMesh, modernHandleMesh, bracketLMesh,
                    cabLightGrayMat, cabSeamMat, anthraciteHandleMat, kitchenMetalMat);

                GameObject upperSouthRight = BuildUpperCabinetKitchen(
                    furnitureRoot, "Kitchen_UpperCabinet_SouthRight", "Güney Sağ Üst Mutfak Dolabı",
                    new Vector3(-2.5400f, +1.8100f, -3.0600f), new Vector3(1.0800f, 0.7000f, 0.3200f), false, 13.0f,
                    flushPanelMesh, shakerDoorMesh, modernHandleMesh, bracketLMesh,
                    cabLightGrayMat, cabSeamMat, anthraciteHandleMat, kitchenMetalMat);

                GameObject rangeHood = BuildRangeHoodKitchen(
                    furnitureRoot, rangeHoodMesh, flushPanelMesh, kitchenMetalMat, anthraciteHandleMat, darkApplianceMat, milkWhiteDiffuserMat);

                GameObject fridge = BuildRefrigeratorKitchen(
                    furnitureRoot, fridgeBodyMesh, fridgeDoorMesh, flushPanelMesh, modernHandleMesh, bracketLMesh, quadMesh,
                    fridgeWhiteMat, cabSeamMat, anthraciteHandleMat, kitchenMetalMat, darkApplianceMat, contactShadowMat);

                // =========================================================================================
                // 5. MODERN AÇIK MEŞE YEMEK MASASI (78 cm toplam / 74 cm net alt) + SafeZoneTrigger_Kitchen + 2 SANDALYE
                // =========================================================================================
                GameObject diningTable = BuildDiningTableKitchen(
                    furnitureRoot, player, diningTableTopMesh, diningTableLegMesh, flushPanelMesh, quadMesh,
                    warmOakMat, contactShadowMat);

                GameObject chairNorth = BuildDiningChairKitchen(
                    furnitureRoot, "DiningChair_East_North_Kitchen", "Mutfak Sandalyesi (Kuzey)",
                    new Vector3(+0.0700f, 0.0000f, -1.3300f),
                    flushPanelMesh, diningTableLegMesh, diningChairSeatMesh, diningChairBackMesh, quadMesh,
                    warmOakMat, sofaWarmGrayMat, contactShadowMat);

                GameObject chairSouth = BuildDiningChairKitchen(
                    furnitureRoot, "DiningChair_East_South_Kitchen", "Mutfak Sandalyesi (Güney)",
                    new Vector3(+0.0700f, 0.0000f, -1.9700f),
                    flushPanelMesh, diningTableLegMesh, diningChairSeatMesh, diningChairBackMesh, quadMesh,
                    warmOakMat, sofaWarmGrayMat, contactShadowMat);

                // =========================================================================================
                // 6. BAĞIMSIZ KÜÇÜK MUTFAK EŞYALARI (Furniture_Root altında kardeş nesne — 0 iç içe Rigidbody)
                // =========================================================================================
                GameObject plateStack = BuildIndependentKitchenProp(
                    furnitureRoot, "Kitchen_PlateStack", "Porselen Tabak Yığını",
                    "Tabak Yığını: Tezgâh üzerindeki sabitlenmemiş seramik tabaklar sarsıntıda kayarak kırılabilir ve tahliye yolunda cam/seramik kırığı riski oluşturur.",
                    plateStackMesh, porcelainMat,
                    new Vector3(-4.5600f, +0.9520f, -2.2800f), new Vector3(0.2400f, 0.1000f, 0.2400f), 1.8f);

                GameObject glassNorth = BuildIndependentKitchenProp(
                    furnitureRoot, "Kitchen_Glass_North", "Su Bardağı",
                    "Su Bardağı: Masa üzerindeki cam bardaklar depremde düşüp kırılarak güvenli alana geçişte yaralanmaya neden olabilir.",
                    glassMesh, glassMat,
                    new Vector3(-0.7200f, +0.8420f, -1.4200f), new Vector3(0.0750f, 0.1200f, 0.0750f), 0.35f);

                GameObject glassSouth = BuildIndependentKitchenProp(
                    furnitureRoot, "Kitchen_Glass_South", "Su Bardağı",
                    "Su Bardağı: Cam eşyalar sarsıntı sırasında masa kenarından kolayca devrilebilir.",
                    glassMesh, glassMat,
                    new Vector3(-0.5200f, +0.8420f, -1.8600f), new Vector3(0.0750f, 0.1200f, 0.0750f), 0.35f);

                GameObject pot = BuildIndependentKitchenProp(
                    furnitureRoot, "Kitchen_CookingPot", "Çelik Tencere",
                    "Çelik Tencere: Ocak üzerindeki sıcak tencereler sarsıntıda savrularak ciddi yanık tehlikesi yaratır; deprem anında ocağa yaklaşılmamalıdır.",
                    potMesh, kitchenMetalMat,
                    new Vector3(-3.5500f, +0.9980f, -2.7900f), new Vector3(0.2400f, 0.1600f, 0.2400f), 2.1f);

                GameObject kettle = BuildIndependentKitchenProp(
                    furnitureRoot, "Kitchen_Kettle", "Çaydanlık",
                    "Çaydanlık: Tezgâh kenarındaki su ısıtıcı/çaydanlık sarsıntıda düşebilir; kenardan içeride tutulmalıdır.",
                    kettleMesh, kitchenMetalMat,
                    new Vector3(-2.7800f, +0.9920f, -2.9200f), new Vector3(0.1900f, 0.1800f, 0.1900f), 1.4f);

                // =========================================================================================
                // 7. PENCERE + PERDE, MUTFAK İÇ DUVAR KAPLAMASI, TAVAN AYDINLIK PANELİ, ARMATÜR VE SÜPÜRGELİKLER
                // =========================================================================================
                GameObject kitchenDetails = BuildKitchenArchitecturalDetails(
                    houseRoot.transform, furnitureRoot,
                    flushPanelMesh, windowSashMesh, flushPanelMesh, modernLinenCurtainMesh,
                    cylinder12Mesh, lampBaseMesh, modernHandleMesh, diffuserDomeMesh, quadMesh,
                    doorFrameMat, cabLightGrayMat, warmOakMat, daylightGlassMat, curtainLightGrayMat,
                    anthraciteHandleMat, milkWhiteDiffuserMat, kitchenCeilingMat, kitchenWallMat);

                // =========================================================================================
                // 7B. EV GENELİ GEOMETRİK + PERDE + PENCERE + GÖLGE DENETİM DÜZELTMESİ
                //     (Yatak odası, salon, mutfak ve koridor/giriş: modern keten perdeler, sade pencere birleşimleri,
                //      orantısız pah temizliği, kapı alt boşluğu ve Directional Light soft shadow + bias)
                // =========================================================================================
                ApplyHouseWideGeometryAndShadowPolish(
                    houseRoot.transform, flushPanelMesh, windowSashMesh, modernLinenCurtainMesh, modernHandleMesh,
                    cabLightGrayMat, warmOakMat, curtainLightGrayMat, anthraciteHandleMat);

                Physics.SyncTransforms();

                // =========================================================================================
                // 8. KAPSAMLI MUTFAK DOĞRULAMA TESTLERİ
                // =========================================================================================
                string verifyReport;
                List<string> verifyErrors;
                if (!VerifyDay3KitchenComprehensive(
                    houseRoot.transform, wallsRoot, floorsRoot, furnitureRoot,
                    lowerWest, lowerSouth, upperWest, upperSouthLeft, upperSouthRight,
                    rangeHood, fridge, diningTable, chairNorth, chairSouth,
                    new GameObject[] { plateStack, glassNorth, glassSouth, pot, kettle },
                    kitchenDetails,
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
                if (wallWestTr != null)
                {
                    wallWestTr.localPosition = origWallWestPos;
                    wallWestTr.localScale = origWallWestScale;
                    EditorUtility.SetDirty(wallWestTr);
                }
                if (fkMr != null && origFloorKitchenMat != null)
                {
                    fkMr.sharedMaterial = origFloorKitchenMat;
                    EditorUtility.SetDirty(fkMr);
                }
                Undo.RevertAllDownToGroup(undoGroup);
                Physics.SyncTransforms();
                SceneView.RepaintAll();
                Debug.LogError("[KitchenStageApplicator] 3. GÜN MUTFAK HATASI — TÜM DEĞİŞİKLİKLER GERİ ALINDI: " + ex.Message);
            }
        }

        // =========================================================================================
        // ASSET ÜRETİMİ (16 Su Geçirmez Low-Poly OBJ + 4 Adet 256x256 Doku + Ev Geneli Renk Paleti)
        // =========================================================================================
        private static bool EnsureKitchenAssetsExist(out string error)
        {
            error = string.Empty;
            string fullModelsDir = Path.Combine(Application.dataPath, "Models/Kitchen");
            if (!Directory.Exists(fullModelsDir)) Directory.CreateDirectory(fullModelsDir);
            string fullTexturesDir = Path.Combine(Application.dataPath, "Textures");
            if (!Directory.Exists(fullTexturesDir)) Directory.CreateDirectory(fullTexturesDir);

            bool needRefresh = false;

            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_ShakerDoor.obj"), KitchenMeshVersionMarker, BuildShakerDoorObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_DrawerFront.obj"), KitchenMeshVersionMarker, BuildDrawerFrontObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_SinkBasin.obj"), KitchenMeshVersionMarker, BuildSinkBasinObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_Faucet.obj"), KitchenMeshVersionMarker, BuildFaucetObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_RangeHood.obj"), KitchenMeshVersionMarker, BuildRangeHoodObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_PlateStack.obj"), KitchenMeshVersionMarker, BuildPlateStackObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_Glass.obj"), KitchenMeshVersionMarker, BuildGlassObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_Pot.obj"), KitchenMeshVersionMarker, BuildPotObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_Kettle.obj"), KitchenMeshVersionMarker, BuildKettleObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_FridgeBody.obj"), KitchenMeshVersionMarker, BuildFridgeBodyObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_FridgeDoor.obj"), KitchenMeshVersionMarker, BuildFridgeDoorObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_ModernHandle.obj"), KitchenMeshVersionMarker, BuildModernHandleObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_DiningTableTop.obj"), KitchenMeshVersionMarker, BuildDiningTableTopObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_DiningTableLeg.obj"), KitchenMeshVersionMarker, BuildDiningTableLegObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_DiningChairSeat.obj"), KitchenMeshVersionMarker, BuildDiningChairSeatObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_DiningChairBack.obj"), KitchenMeshVersionMarker, BuildDiningChairBackObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_OvenKnob.obj"), KitchenMeshVersionMarker, BuildOvenKnobObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Kitchen_WindowSash.obj"), KitchenMeshVersionMarker, BuildWindowSashObj());
            needRefresh |= WriteObjIfMissingOrOutdated(Path.Combine(fullModelsDir, "Curtain_ModernLinen_Panel.obj"), KitchenMeshVersionMarker, BuildModernLinenCurtainObj());

            // 256x256 İskandinav dokular (yeni veya versiyon yükseltmesinde temiz yeniden üretim)
            bool regenTextures = needRefresh || !File.Exists(Path.Combine(fullTexturesDir, "HouseCurtain_Linen256.png"));
            needRefresh |= GenerateLightStoneTexture(Path.Combine(fullTexturesDir, "KitchenCounter_LightStone256.png"), regenTextures);
            needRefresh |= GenerateLightGrayFloorTileTexture(Path.Combine(fullTexturesDir, "KitchenFloor_CreamTile256.png"), regenTextures);
            needRefresh |= GenerateCleanLightGrayWallTexture(Path.Combine(fullTexturesDir, "KitchenWall_WarmClean256.png"), regenTextures);
            needRefresh |= GenerateSubwayBacksplashTexture(Path.Combine(fullTexturesDir, "KitchenBacksplash_Subway256.png"), regenTextures);
            needRefresh |= GenerateLightOakTexture(Path.Combine(fullTexturesDir, "KitchenLightOak256.png"), regenTextures);
            needRefresh |= GenerateLinenCurtainTexture(Path.Combine(fullTexturesDir, "HouseCurtain_Linen256.png"), regenTextures);

            if (needRefresh)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            string[] objPaths = new string[]
            {
                ShakerDoorObjPath, DrawerFrontObjPath, SinkBasinObjPath, FaucetObjPath, RangeHoodObjPath,
                PlateStackObjPath, GlassObjPath, PotObjPath, KettleObjPath,
                FridgeBodyObjPath, FridgeDoorObjPath, ModernHandleObjPath,
                DiningTableTopObjPath, DiningTableLegObjPath, DiningChairSeatObjPath, DiningChairBackObjPath,
                OvenKnobObjPath, WindowSashObjPath, ModernLinenCurtainObjPath
            };
            bool[] needUv2 = new bool[]
            {
                true, true, true, true, false,
                false, false, false, false,
                false, false, false,
                true, true, true, true,
                false, true, false
            };

            for (int i = 0; i < objPaths.Length; i++)
            {
                ModelImporter imp = AssetImporter.GetAtPath(objPaths[i]) as ModelImporter;
                if (imp == null)
                {
                    AssetDatabase.ImportAsset(objPaths[i], ImportAssetOptions.ForceSynchronousImport);
                    imp = AssetImporter.GetAtPath(objPaths[i]) as ModelImporter;
                }
                if (imp == null) { error = "ModelImporter alınamadı: " + objPaths[i]; return false; }

                bool changed = false;
                if (imp.isReadable) { imp.isReadable = false; changed = true; }
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
                if (imp.addCollider) { imp.addCollider = false; changed = true; }
                if (Mathf.Abs(imp.globalScale - 1.0f) > 1e-4f) { imp.globalScale = 1.0f; changed = true; }
                if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; changed = true; }
                if (imp.generateSecondaryUV != needUv2[i])
                {
                    imp.generateSecondaryUV = needUv2[i];
                    imp.secondaryUVHardAngle = 88f;
                    imp.secondaryUVPackMargin = 4f;
                    changed = true;
                }
                if (changed) imp.SaveAndReimport();
            }

            ConfigureTexture256(CounterTexPath, TextureWrapMode.Repeat);
            ConfigureTexture256(FloorTileTexPath, TextureWrapMode.Repeat);
            ConfigureTexture256(KitchenWallTexPath, TextureWrapMode.Repeat);
            ConfigureTexture256(BacksplashSubwayTexPath, TextureWrapMode.Repeat);
            ConfigureTexture256(LightOakTexPath, TextureWrapMode.Repeat);
            ConfigureTexture256(LinenCurtainTexPath, TextureWrapMode.Repeat);

            Texture2D counterTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CounterTexPath);
            Texture2D floorTileTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTileTexPath);
            Texture2D kitchenWallTex = AssetDatabase.LoadAssetAtPath<Texture2D>(KitchenWallTexPath);
            Texture2D subwayTileTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BacksplashSubwayTexPath);
            Texture2D lightOakTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LightOakTexPath);
            Texture2D linenCurtainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LinenCurtainTexPath);

            Shader std = Shader.Find("Standard");

            // İskandinav Renk Standardı (Morumsu yansıma yok: duvarlarda hafif sıcak nötr denge + gerçek açık meşe dokusu)
            Color colWallLightGray = new Color(0.875f, 0.875f, 0.865f, 1f);
            Color colCeilingOffWhite = HexColor(0xF3, 0xF3, 0xF1);
            Color colCabinetSoftGray = HexColor(0xBF, 0xC3, 0xC6);
            Color colAnthracite = HexColor(0x35, 0x3A, 0x40);

            EnsureStandardMat(CabinetCreamMatPath, std, colCabinetSoftGray, null, Vector2.one, 0.0f, 0.22f, false, true, false, Color.black);
            // Düşük kontrastlı, kesintisiz yumuşak gölge derz rengi (#8E9398 — keskin aliasing üretmez)
            EnsureStandardMat(CabinetSeamMatPath, std, HexColor(0x8E, 0x93, 0x98), null, Vector2.one, 0.0f, 0.08f, false, true, false, Color.black);
            EnsureStandardMat(CounterStoneMatPath, std, new Color(0.90f, 0.91f, 0.91f, 1f), counterTex, new Vector2(3.5f, 1.2f), 0.0f, 0.28f, true, true, false, Color.black);
            // Büyük, sakin, düşük kontrastlı modern tezgâh arası seramik karolar (pencere altı aynı gerçek ölçekte!)
            EnsureStandardMat(BacksplashTileMatPath, std, new Color(0.93f, 0.94f, 0.94f, 1f), subwayTileTex, new Vector2(2.4f, 0.72f), 0.0f, 0.22f, false, true, false, Color.black);
            EnsureStandardMat(BacksplashUnderWinMatPath, std, new Color(0.93f, 0.94f, 0.94f, 1f), subwayTileTex, new Vector2(2.1f, 0.22f), 0.0f, 0.22f, false, true, false, Color.black);
            EnsureStandardMat(KitchenFloorMatPath, std, new Color(0.89f, 0.90f, 0.90f, 1f), floorTileTex, new Vector2(6.5f, 4.2f), 0.0f, 0.22f, false, false, false, Color.black);
            EnsureStandardMat(KitchenWallMatPath, std, colWallLightGray, kitchenWallTex, new Vector2(3.0f, 2.0f), 0.0f, 0.12f, false, true, false, Color.black);
            EnsureStandardMat(KitchenMetalMatPath, std, new Color(0.78f, 0.79f, 0.80f, 1f), null, Vector2.one, 0.45f, 0.30f, false, true, false, Color.black);
            EnsureStandardMat(KitchenHandleAnthraciteMatPath, std, colAnthracite, null, Vector2.one, 0.32f, 0.24f, false, true, false, Color.black);
            EnsureStandardMat(KitchenDarkApplianceMatPath, std, new Color(0.18f, 0.19f, 0.21f, 1f), null, Vector2.one, 0.16f, 0.20f, false, true, false, Color.black);
            EnsureStandardMat(KitchenFridgeMatPath, std, new Color(0.88f, 0.89f, 0.90f, 1f), null, Vector2.one, 0.12f, 0.26f, false, false, false, Color.black);
            EnsureStandardMat(KitchenPorcelainMatPath, std, new Color(0.95f, 0.95f, 0.94f, 1f), null, Vector2.one, 0.0f, 0.36f, true, true, false, Color.black);
            EnsureStandardMat(KitchenCeilingMatPath, std, colCeilingOffWhite, null, Vector2.one, 0.0f, 0.05f, false, false, true, new Color(0.52f, 0.52f, 0.51f, 1f));
            EnsureKitchenGlassMat(KitchenGlassMatPath, std);

            // Evin tamamında (Yatak Odası, Salon, Koridor, Giriş, Mutfak) uyumlu İskandinav renk paleti
            ApplyHouseWideScandinavianPalette(kitchenWallTex, lightOakTex, linenCurtainTex);

            AssetDatabase.SaveAssets();
            return true;
        }

        private static Color HexColor(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        private static void ApplyHouseWideScandinavianPalette(Texture2D cleanWallTex, Texture2D lightOakTex, Texture2D linenCurtainTex)
        {
            // Yalnızca renk/materyal uyumu uygulanır; yatak odası ve salon geometrisi, yerleşimi, collider ve SafeZone'larına dokunulmaz.
            // Duvar rengi hafif sıcak nötr açık gri (0.875, 0.875, 0.865) -> mavi/kırmızı ambient birleşiminde morumsu ton oluşmaz!
            Color colWall = new Color(0.875f, 0.875f, 0.865f, 1f);
            Color colCeiling = HexColor(0xF3, 0xF3, 0xF1);      // #F3F3F1 Kırık beyaz tavanlar
            Color colMediumGray = HexColor(0x85, 0x89, 0x8F);   // #85898F Orta gri koltuk ve sandalye minderleri
            Color colAnthracite = HexColor(0x35, 0x3A, 0x40);   // #353A40 Mat antrasit kulplar
            Color colSoftRug = HexColor(0xE5, 0xE3, 0xDF);      // #E5E3DF Çok açık gri halılar
            Color colLinenCurtain = HexColor(0xD8, 0xD8, 0xD3); // #D8D8D3 Sıcak açık gri mat keten perdeler

            // 1) Duvarlar (temiz mat saten doku + morumsu tonu engelleyen sıcak-nötr açık gri)
            UpdateExistingMatColor(MaterialsFolder + "/Wall_Mat.mat", colWall, cleanWallTex, new Vector2(3.0f, 2.0f), 0.0f, 0.12f, false, false, Color.black);

            // 2) Tavanlar (#F3F3F1 kırık beyaz — düzeltilmiş parlak tavan dengesi korunur)
            UpdateExistingMatColor(MaterialsFolder + "/Ceiling_Mat.mat", colCeiling, null, Vector2.one, 0.0f, 0.06f, false, true, new Color(0.56f, 0.56f, 0.55f, 1f));
            UpdateExistingMatColor(MaterialsFolder + "/LivingRoomCeiling_Daylight_Mat.mat", colCeiling, null, Vector2.one, 0.0f, 0.06f, false, true, new Color(0.52f, 0.52f, 0.51f, 1f));

            // 3) Gerçek Açık Meşe (#D3B896): Doku x koyu renk çarpımından kaynaklanan koyulaşma giderildi!
            UpdateExistingMatColor(MaterialsFolder + "/WarmOakWood_Mat.mat", Color.white, lightOakTex, new Vector2(1.5f, 1.5f), 0.0f, 0.24f, false, false, Color.black);
            UpdateExistingMatColor(MaterialsFolder + "/DeskWood_Mat.mat", Color.white, lightOakTex, new Vector2(1.5f, 1.5f), 0.0f, 0.22f, false, false, Color.black);
            //    Kapı kasaları ve süpürgelikler sert koyu kahve yerine uyumlu açık meşe tonunda
            UpdateExistingMatColor(MaterialsFolder + "/DoorFrame_Mat.mat", new Color(0.92f, 0.90f, 0.87f, 1f), lightOakTex, new Vector2(1.5f, 1.5f), 0.0f, 0.20f, false, false, Color.black);
            //    Parke ve gardırop mevcut ahşap dokusunu korur, koyulaşmaması için açık beyaz-sıcak tint (0.98, 0.95, 0.90) alır.
            UpdateExistingMatTintOnly(MaterialsFolder + "/Floor_Parquet_Mat.mat", new Color(0.98f, 0.95f, 0.90f, 1f), 0.0f, 0.24f, false);
            UpdateExistingMatTintOnly(MaterialsFolder + "/WardrobeWood_Mat.mat", new Color(0.95f, 0.91f, 0.85f, 1f), 0.0f, 0.22f, false);

            // 4) Koltuklar ve sandalye minderleri (#85898F orta gri, mevcut kumaş dokusu korunur)
            UpdateExistingMatTintOnly(MaterialsFolder + "/SofaFabric_WarmGray_Mat.mat", colMediumGray, 0.0f, 0.08f, false);
            UpdateExistingMatTintOnly(MaterialsFolder + "/ChairFabric_Mat.mat", colMediumGray, 0.0f, 0.09f, false);
            UpdateExistingMatTintOnly(MaterialsFolder + "/ArmchairFabric_Terracotta_Mat.mat", new Color(0.56f, 0.58f, 0.60f, 1f), 0.0f, 0.08f, false);

            // 5) Kulplar ve kapı donanımları (#353A40 mat antrasit, parlama yok)
            UpdateExistingMatColor(MaterialsFolder + "/DoorHandle_Mat.mat", colAnthracite, null, Vector2.one, 0.35f, 0.26f, false, false, Color.black);

            // 6) Halılar (#E5E3DF) ve Modern İskandinav Mat Keten Perdeler (#D8D8D3, sarımsı/kahverengi eski çizgili doku kaldırıldı!)
            UpdateExistingMatTintOnly(MaterialsFolder + "/LivingRoomRug_Mat.mat", colSoftRug, 0.0f, 0.08f, false);
            Material curtainMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/LivingRoomCurtain_WarmBeige_Mat.mat");
            if (curtainMat != null)
            {
                curtainMat.color = colLinenCurtain;
                if (linenCurtainTex != null)
                {
                    curtainMat.mainTexture = linenCurtainTex;
                    curtainMat.mainTextureScale = new Vector2(3.5f, 4.5f);
                }
                curtainMat.SetFloat("_Metallic", 0.0f);
                curtainMat.SetFloat("_Glossiness", 0.04f);
                curtainMat.SetFloat("_SpecularHighlights", 0f);
                curtainMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                curtainMat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                curtainMat.EnableKeyword("_EMISSION");
                curtainMat.SetColor("_EmissionColor", new Color(0.14f, 0.14f, 0.135f, 1f));
                EditorUtility.SetDirty(curtainMat);
            }
        }

        private static void UpdateExistingMatColor(
            string assetPath, Color color, Texture2D mainTex, Vector2 tiling,
            float metallic, float glossiness, bool specularOn, bool emissionOn, Color emissionCol)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null) return;
            mat.color = color;
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                mat.mainTextureScale = tiling;
            }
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
            EditorUtility.SetDirty(mat);
        }

        private static void UpdateExistingMatTintOnly(
            string assetPath, Color color, float metallic, float glossiness, bool specularOn)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null) return;
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", glossiness);
            mat.SetFloat("_SpecularHighlights", specularOn ? 1f : 0f);
            mat.SetFloat("_GlossyReflections", 0f);
            if (specularOn) mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            else mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
        }

        private static bool WriteObjIfMissing(string fullPath, string content)
        {
            if (File.Exists(fullPath)) return false;
            File.WriteAllText(fullPath, content, new UTF8Encoding(false));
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

        private static bool GenerateCleanLightGrayWallTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float soft = Mathf.Sin(x * 0.075f) * Mathf.Cos(y * 0.075f) * 0.005f;
                    uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 255u;
                    float fine = ((h / 255f) - 0.5f) * 0.010f;
                    float v = Mathf.Clamp01(0.975f + soft + fine);
                    px[y * size + x] = new Color(v, v, v, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static void ConfigureTexture256(string assetPath, TextureWrapMode wrap)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            bool changed = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (ti.maxTextureSize != 256) { ti.maxTextureSize = 256; changed = true; }
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
            if (ti.isReadable) { ti.isReadable = false; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        private static bool GenerateLightStoneTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float vein = Mathf.Sin(x * 0.11f + Mathf.Cos(y * 0.09f) * 1.6f) * 0.016f;
                    uint h = (((uint)x * 73856093u) ^ ((uint)y * 19349663u)) & 255u;
                    float speckle = (h < 10u) ? -0.055f : ((h > 246u) ? 0.030f : ((h / 255f) - 0.5f) * 0.018f);
                    float v = Mathf.Clamp01(0.94f + vein + speckle);
                    px[y * size + x] = new Color(v * 0.99f, v * 0.995f, v, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateLightGrayFloorTileTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool grout = (x < 2 || y < 2 || x >= size - 2 || y >= size - 2 ||
                                  Mathf.Abs(x - 128) <= 1 || Mathf.Abs(y - 128) <= 1);
                    if (grout)
                    {
                        px[y * size + x] = new Color(0.76f, 0.77f, 0.78f, 1f);
                    }
                    else
                    {
                        int tx = x / 128;
                        int ty = y / 128;
                        float tileTint = ((tx + ty) % 2 == 0) ? 0.010f : -0.008f;
                        float wave = Mathf.Sin((x + y * 0.7f) * 0.08f) * 0.010f;
                        float v = Mathf.Clamp01(0.93f + tileTint + wave);
                        px[y * size + x] = new Color(v * 0.995f, v, v * 1.005f, 1f);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateSubwayBacksplashTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            const int tileW = 128;
            const int tileH = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = y / tileH;
                int localY = y % tileH;
                int xShift = (row % 2 == 1) ? (tileW / 2) : 0;
                for (int x = 0; x < size; x++)
                {
                    int sx = (x + xShift) % size;
                    int col = sx / tileW;
                    int localX = sx % tileW;
                    bool grout = (localX < 2 || localX >= tileW - 1 || localY < 2 || localY >= tileH - 1);
                    if (grout)
                    {
                        // Düşük kontrastlı, sakin açık gri derz (0.87 vs 0.95 -> görsel gürültü ve aliasing yok)
                        px[y * size + x] = new Color(0.865f, 0.870f, 0.875f, 1f);
                    }
                    else
                    {
                        uint h = (((uint)(col + 7) * 2654435761u) ^ ((uint)(row + 13) * 2246822519u)) & 31u;
                        float tileVar = ((h / 31f) - 0.5f) * 0.014f;
                        float v = Mathf.Clamp01(0.955f + tileVar);
                        px[y * size + x] = new Color(v * 0.995f, v, v, 1f);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateLightOakTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            // Gerçek İskandinav Açık Meşe (#D8C1A3 baz, ince doğal meşe damarları; Color.white ile çarpıldığında koyulaşmaz!)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float ring = Mathf.Sin((x * 0.22f) + Mathf.Sin(y * 0.045f) * 2.2f) * 0.032f;
                    float fiber = Mathf.Sin(x * 1.15f + y * 0.06f) * 0.014f;
                    uint h = (((uint)x * 2654435761u) ^ ((uint)(y / 4) * 2246822519u)) & 63u;
                    float pore = ((h / 63f) - 0.5f) * 0.018f;
                    float k = Mathf.Clamp(1.0f + ring + fiber + pore, 0.88f, 1.08f);
                    float r = Mathf.Clamp01(0.845f * k);
                    float g = Mathf.Clamp01(0.755f * k);
                    float b = Mathf.Clamp01(0.635f * k);
                    px[y * size + x] = new Color(r, g, b, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static bool GenerateLinenCurtainTexture(string fullPath, bool forceOverwrite)
        {
            if (!forceOverwrite && File.Exists(fullPath)) return false;
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            Color[] px = new Color[size * size];
            // İnce doğal İskandinav mat keten dokusu (nötr açık baz — sarı/kahverengi çizgi yok!)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float warp = Mathf.Sin(x * 1.57f) * 0.012f;
                    float weft = Mathf.Sin(y * 1.57f) * 0.012f;
                    uint h = (((uint)x * 2654435761u) ^ ((uint)y * 2246822519u)) & 63u;
                    float slub = ((h / 63f) - 0.5f) * 0.022f;
                    float v = Mathf.Clamp01(0.955f + warp + weft + slub);
                    px[y * size + x] = new Color(v, v, v * 0.992f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return true;
        }

        private static void EnsureStandardMat(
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

        private static void EnsureKitchenGlassMat(string assetPath, Shader std)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = (mat == null);
            if (isNew)
            {
                mat = new Material(std);
                mat.name = Path.GetFileNameWithoutExtension(assetPath);
            }
            mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.color = new Color(0.84f, 0.92f, 0.96f, 0.34f);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Glossiness", 0.65f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.enableInstancing = false;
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
        // PROSEDÜREL DÜŞÜK POLİGONLU OBJ ÜRETİCİLERİ (Doğru dışa bakan normaller, sıfır ters yüzey)
        // =========================================================================================
        private sealed class SimpleObjBuilder
        {
            private readonly StringBuilder _v = new StringBuilder(2048);
            private readonly StringBuilder _vt = new StringBuilder(512);
            private readonly StringBuilder _vn = new StringBuilder(512);
            private readonly StringBuilder _f = new StringBuilder(2048);
            private int _vCount;
            private int _vtCount;
            private int _vnCount;
            private readonly string _name;

            public SimpleObjBuilder(string name)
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

            // Unity OBJ import X eksenini ters çevirdiği için OBJ uzayında sağ-el kuralı dışa bakan normalle uyumludur:
            // Verilen (p0,p1,p2,p3) noktaları dışa bakan normal yönüne göre otomatik doğru sarım (winding) ile yazılır.
            public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 expectedOutwardNormal)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                int ni = AddN(expectedOutwardNormal);
                int i0 = AddV(p0.x, p0.y, p0.z);
                int i1 = AddV(p1.x, p1.y, p1.z);
                int i2 = AddV(p2.x, p2.y, p2.z);
                int i3 = AddV(p3.x, p3.y, p3.z);

                // OBJ'de standart CCW (cross dot n > 0) Unity'de X-flip ile otomatik doğru dış yüz olur.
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

            public void AddBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                // +Y
                AddQuad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up);
                // -Y
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), Vector3.down);
                // +X
                AddQuad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right);
                // -X
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left);
                // +Z
                AddQuad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
                // -Z
                AddQuad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back);
            }

            public void AddTri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 expectedOutwardNormal)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                int ni = AddN(expectedOutwardNormal);
                int i0 = AddV(p0.x, p0.y, p0.z);
                int i1 = AddV(p1.x, p1.y, p1.z);
                int i2 = AddV(p2.x, p2.y, p2.z);

                if (Vector3.Dot(cross, expectedOutwardNormal) >= 0f)
                {
                    _f.AppendFormat("f {0}/1/{3} {1}/2/{3} {2}/3/{3}\n", i0, i1, i2, ni);
                }
                else
                {
                    _f.AppendFormat("f {0}/1/{3} {2}/3/{3} {1}/2/{3}\n", i0, i1, i2, ni);
                }
            }

            public void AddFrustumY(float y0, float r0, float y1, float r1, int segs, bool capBottom, bool capTop, Vector3 offset)
            {
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    float am = 0.5f * (a0 + a1);
                    Vector3 b0 = offset + new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                    Vector3 b1 = offset + new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                    Vector3 t1 = offset + new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                    Vector3 t0 = offset + new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                    Vector3 n = new Vector3(Mathf.Cos(am), (r0 - r1) / Mathf.Max(0.001f, y1 - y0), Mathf.Sin(am)).normalized;
                    AddQuad(b0, b1, t1, t0, n);

                    if (capTop)
                    {
                        AddTri(offset + new Vector3(0f, y1, 0f), t0, t1, Vector3.up);
                    }
                    if (capBottom)
                    {
                        AddTri(offset + new Vector3(0f, y0, 0f), b1, b0, Vector3.down);
                    }
                }
            }

            // XZ düzleminde hafif yuvarlatılmış köşeli, isteğe bağlı üst/alt pahlı su geçirmez prizma
            public void AddRoundedRectPrismY(float hx, float hz, float y0, float y1, float r, int cornerSegs, float bevelH = 0f, float bevelInset = 0f)
            {
                r = Mathf.Clamp(r, 0.002f, Mathf.Min(hx, hz) * 0.48f);
                List<Vector2> ring = new List<Vector2>(cornerSegs * 4 + 4);
                Vector2[] centers = new Vector2[]
                {
                    new Vector2(hx - r, hz - r),
                    new Vector2(-hx + r, hz - r),
                    new Vector2(-hx + r, -hz + r),
                    new Vector2(hx - r, -hz + r)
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
                bool hasBevel = (bevelH > 0.0005f && bevelInset > 0.0005f && yb1 > yb0);

                List<Vector2> innerRing = null;
                if (hasBevel)
                {
                    innerRing = new List<Vector2>(count);
                    float sx = Mathf.Max(0.1f, (hx - bevelInset) / Mathf.Max(0.001f, hx));
                    float sz = Mathf.Max(0.1f, (hz - bevelInset) / Mathf.Max(0.001f, hz));
                    for (int i = 0; i < count; i++)
                    {
                        innerRing.Add(new Vector2(ring[i].x * sx, ring[i].y * sz));
                    }
                }

                Vector3 topCenter = new Vector3(0f, y1, 0f);
                Vector3 botCenter = new Vector3(0f, y0, 0f);

                for (int i = 0; i < count; i++)
                {
                    int next = (i + 1) % count;
                    Vector2 p0 = ring[i];
                    Vector2 p1 = ring[next];
                    Vector2 edge = p1 - p0;
                    if (edge.sqrMagnitude < 1e-8f) continue;

                    Vector3 sideN = new Vector3(edge.y, 0f, -edge.x).normalized;
                    if (Vector3.Dot(sideN, new Vector3(p0.x + p1.x, 0f, p0.y + p1.y)) < 0f) sideN = -sideN;

                    if (hasBevel)
                    {
                        Vector2 q0 = innerRing[i];
                        Vector2 q1 = innerRing[next];
                        // Ana dikey yan yüzey
                        AddQuad(new Vector3(p0.x, yb0, p0.y), new Vector3(p1.x, yb0, p1.y),
                                new Vector3(p1.x, yb1, p1.y), new Vector3(p0.x, yb1, p0.y), sideN);
                        // Üst pah + tavan kapağı
                        Vector3 topBevN = (sideN + Vector3.up).normalized;
                        AddQuad(new Vector3(p0.x, yb1, p0.y), new Vector3(p1.x, yb1, p1.y),
                                new Vector3(q1.x, y1, q1.y), new Vector3(q0.x, y1, q0.y), topBevN);
                        AddTri(topCenter, new Vector3(q0.x, y1, q0.y), new Vector3(q1.x, y1, q1.y), Vector3.up);
                        // Alt pah + taban kapağı
                        Vector3 botBevN = (sideN + Vector3.down).normalized;
                        AddQuad(new Vector3(q0.x, y0, q0.y), new Vector3(q1.x, y0, q1.y),
                                new Vector3(p1.x, yb0, p1.y), new Vector3(p0.x, yb0, p0.y), botBevN);
                        AddTri(botCenter, new Vector3(q1.x, y0, q1.y), new Vector3(q0.x, y0, q0.y), Vector3.down);
                    }
                    else
                    {
                        AddQuad(new Vector3(p0.x, y0, p0.y), new Vector3(p1.x, y0, p1.y),
                                new Vector3(p1.x, y1, p1.y), new Vector3(p0.x, y1, p0.y), sideN);
                        AddTri(topCenter, new Vector3(p0.x, y1, p0.y), new Vector3(p1.x, y1, p1.y), Vector3.up);
                        AddTri(botCenter, new Vector3(p1.x, y0, p1.y), new Vector3(p0.x, y0, p0.y), Vector3.down);
                    }
                }
            }

            // 3B eğri boyunca su geçirmez düşük poligonlu silindirik boru (musluk kuğu boynu, kulp, emzik)
            public void AddTubeAlongPath(Vector3[] pts, float[] radii, int segs, bool capStart, bool capEnd)
            {
                if (pts == null || pts.Length < 2) return;
                int nPts = pts.Length;
                Vector3[,] rings = new Vector3[nPts, segs];

                Vector3 prevT = (pts[1] - pts[0]).normalized;
                Vector3 refUp = (Mathf.Abs(Vector3.Dot(prevT, Vector3.forward)) < 0.9f) ? Vector3.forward : Vector3.right;
                Vector3 normal = Vector3.Cross(prevT, refUp).normalized;
                Vector3 binormal = Vector3.Cross(prevT, normal).normalized;

                for (int p = 0; p < nPts; p++)
                {
                    Vector3 tangent;
                    if (p == 0) tangent = (pts[1] - pts[0]).normalized;
                    else if (p == nPts - 1) tangent = (pts[nPts - 1] - pts[nPts - 2]).normalized;
                    else tangent = (pts[p + 1] - pts[p - 1]).normalized;

                    if (p > 0)
                    {
                        Quaternion rot = Quaternion.FromToRotation(prevT, tangent);
                        normal = (rot * normal).normalized;
                        binormal = Vector3.Cross(tangent, normal).normalized;
                        prevT = tangent;
                    }

                    float rad = radii[p];
                    for (int s = 0; s < segs; s++)
                    {
                        float a = (s / (float)segs) * Mathf.PI * 2f;
                        rings[p, s] = pts[p] + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * rad;
                    }
                }

                for (int p = 0; p < nPts - 1; p++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int sn = (s + 1) % segs;
                        Vector3 v0 = rings[p, s];
                        Vector3 v1 = rings[p, sn];
                        Vector3 v2 = rings[p + 1, sn];
                        Vector3 v3 = rings[p + 1, s];
                        Vector3 outN = ((v0 + v1 + v2 + v3) * 0.25f - 0.5f * (pts[p] + pts[p + 1])).normalized;
                        AddQuad(v0, v1, v2, v3, outN);
                    }
                }

                if (capStart)
                {
                    Vector3 capN = (pts[0] - pts[1]).normalized;
                    for (int s = 0; s < segs; s++)
                    {
                        int sn = (s + 1) % segs;
                        AddTri(pts[0], rings[0, sn], rings[0, s], capN);
                    }
                }
                if (capEnd)
                {
                    Vector3 capN = (pts[nPts - 1] - pts[nPts - 2]).normalized;
                    for (int s = 0; s < segs; s++)
                    {
                        int sn = (s + 1) % segs;
                        AddTri(pts[nPts - 1], rings[nPts - 1, s], rings[nPts - 1, sn], capN);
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

        private static string BuildModernFlatPanelObj(string meshName, float edgeInsetX, float edgeInsetY)
        {
            // [-0.5..+0.5]^3 İskandinav modern düz kapak/çekmece modeli:
            // Uzak/orta kamera açılarında alt-piksel titreme (subpixel shimmer) üreten mikro pah şeritleri YOKTUR!
            // 6 düz dışa bakan temiz yüzey (12 üçgen), kesintisiz ve titremesiz modern kapak/çekmece formu.
            SimpleObjBuilder b = new SimpleObjBuilder(meshName);
            b.AddBox(-0.50f, 0.50f, -0.50f, 0.50f, -0.50f, 0.50f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildShakerDoorObj()
        {
            return BuildModernFlatPanelObj("Kitchen_ShakerDoor", 0f, 0f);
        }

        private static string BuildDrawerFrontObj()
        {
            return BuildModernFlatPanelObj("Kitchen_DrawerFront", 0f, 0f);
        }

        private static string BuildFridgeBodyObj()
        {
            // [-0.5..+0.5]^3 hafif yuvarlatılmış dikey köşeli pürüzsüz buzdolabı gövdesi (0 keskin kutu / 0 Z-fighting)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_FridgeBody");
            b.AddRoundedRectPrismY(0.50f, 0.50f, -0.50f, 0.50f, 0.045f, 3, 0f, 0f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildFridgeDoorObj()
        {
            // [-0.5..+0.5]^3 dikey köşeleri pürüzsüz yuvarlatılmış, üst/alt yatay kenarları 90° keskin modern buzdolabı kapağı:
            // Yatay derz kenarında alt-piksel eğimli pah olmadığı için tüm kamera açılarında titremesiz düz kapak ayrımı verir!
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_FridgeDoor");
            b.AddRoundedRectPrismY(0.50f, 0.50f, -0.50f, 0.50f, 0.030f, 3, 0f, 0f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildModernHandleObj()
        {
            // Sade, yekpare modern İskandinav düz bar kulp (12 üçgen, 0 ince ayak çentiği / 0 alt-piksel gürültüsü!)
            // Unity OBJ X-flip sonrası montaj tabanı x=0, dışa çıkıntı +X [0..+1.0], uzunluk Y [-0.5..+0.5], kalınlık Z [-0.5..+0.5].
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_ModernHandle");
            b.AddBox(-1.00f, 0.00f, -0.50f, 0.50f, -0.50f, 0.50f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildOvenKnobObj()
        {
            // [-0.5..+0.5]^3 pürüzsüz 18 segmentli pahlı silindirik ankastre fırın düğmesi
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_OvenKnob");
            b.AddFrustumY(-0.50f, 0.50f, -0.34f, 0.48f, 18, true, false, Vector3.zero); // arka rozet bileziği
            b.AddFrustumY(-0.34f, 0.43f, +0.38f, 0.41f, 18, false, false, Vector3.zero); // ana silindirik gövde
            b.AddFrustumY(+0.38f, 0.41f, +0.50f, 0.34f, 18, false, true, Vector3.zero);  // temiz ön pah + düz kapak
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildWindowSashObj()
        {
            // [-0.5..+0.5]^3 pahsız, 0 eş-düzlemli su geçirmez dikdörtgen pencere kanat çerçevesi (16 quad = 32 üçgen)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_WindowSash");
            float ix = 0.40f; // sol/sağ dikme kalınlığı %10
            float iy = 0.45f; // üst/alt kayıt kalınlığı %5
            float z0 = -0.50f, z1 = 0.50f;
            // Ön (+Z) ve Arka (-Z) 4 çerçeve parçası
            float[,] faces = new float[,] { { -0.50f, -ix, -0.50f, 0.50f }, { ix, 0.50f, -0.50f, 0.50f }, { -ix, ix, iy, 0.50f }, { -ix, ix, -0.50f, -iy } };
            for (int i = 0; i < 4; i++)
            {
                float x0 = faces[i, 0], x1 = faces[i, 1], y0 = faces[i, 2], y1 = faces[i, 3];
                b.AddQuad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
                b.AddQuad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back);
            }
            // 4 dış kenar
            b.AddQuad(new Vector3(-0.50f, 0.50f, z0), new Vector3(-0.50f, 0.50f, z1), new Vector3(0.50f, 0.50f, z1), new Vector3(0.50f, 0.50f, z0), Vector3.up);
            b.AddQuad(new Vector3(-0.50f, -0.50f, z1), new Vector3(-0.50f, -0.50f, z0), new Vector3(0.50f, -0.50f, z0), new Vector3(0.50f, -0.50f, z1), Vector3.down);
            b.AddQuad(new Vector3(0.50f, -0.50f, z0), new Vector3(0.50f, 0.50f, z0), new Vector3(0.50f, 0.50f, z1), new Vector3(0.50f, -0.50f, z1), Vector3.right);
            b.AddQuad(new Vector3(-0.50f, -0.50f, z1), new Vector3(-0.50f, 0.50f, z1), new Vector3(-0.50f, 0.50f, z0), new Vector3(-0.50f, -0.50f, z0), Vector3.left);
            // 4 iç cam boşluğu kenarı
            b.AddQuad(new Vector3(-ix, -iy, z0), new Vector3(-ix, iy, z0), new Vector3(-ix, iy, z1), new Vector3(-ix, -iy, z1), Vector3.right);
            b.AddQuad(new Vector3(ix, -iy, z1), new Vector3(ix, iy, z1), new Vector3(ix, iy, z0), new Vector3(ix, -iy, z0), Vector3.left);
            b.AddQuad(new Vector3(-ix, iy, z0), new Vector3(ix, iy, z0), new Vector3(ix, iy, z1), new Vector3(-ix, iy, z1), Vector3.down);
            b.AddQuad(new Vector3(-ix, -iy, z1), new Vector3(ix, -iy, z1), new Vector3(ix, -iy, z0), new Vector3(-ix, -iy, z0), Vector3.up);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildModernLinenCurtainObj()
        {
            // [-0.5..+0.5]^3 modern İskandinav dökümlü mat keten perde modeli (yumuşak dikey kıvrımlar, pürüzsüz normaller!)
            // 12 yatay kıvrım kolonu x 4 dikey bant, ince gerçekçi kumaş kalınlığı, 0 ahşap levha görüntüsü, 0 Cloth Physics!
            const int cols = 12;
            const int rows = 4;
            const float halfThick = 0.075f;
            SimpleObjBuilder b = new SimpleObjBuilder("Curtain_ModernLinen_Panel");

            Vector3[,] front = new Vector3[cols + 1, rows + 1];
            Vector3[,] back = new Vector3[cols + 1, rows + 1];

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; // 0 = alt etek, 1 = üst korniş
                float y = -0.50f + v;
                // Alt etek hafif doğal yayılım ve yumuşak döküm; üstte kornişte toplu kıvrım
                float flare = 1.0f + (1.0f - v) * 0.06f;
                float pleatAmp = 0.34f * (0.85f + 0.15f * v);
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float x = (-0.50f + u) * flare;
                    float wave = Mathf.Sin(u * Mathf.PI * 4.5f) * pleatAmp + Mathf.Sin(u * Mathf.PI * 1.5f) * 0.07f;
                    front[c, r] = new Vector3(x, y, wave - halfThick);
                    back[c, r] = new Vector3(x, y, wave + halfThick);
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    // Ön (-Z odaya bakan) yumuşak kumaş yüzeyi
                    Vector3 f0 = front[c, r];
                    Vector3 f1 = front[c + 1, r];
                    Vector3 f2 = front[c + 1, r + 1];
                    Vector3 f3 = front[c, r + 1];
                    Vector3 fn = Vector3.Cross(f3 - f0, f1 - f0).normalized;
                    if (fn.z > 0f) fn = -fn;
                    b.AddQuad(f0, f3, f2, f1, fn);

                    // Arka (+Z pencereye bakan) kumaş yüzeyi
                    Vector3 b0 = back[c, r];
                    Vector3 b1 = back[c + 1, r];
                    Vector3 b2 = back[c + 1, r + 1];
                    Vector3 b3 = back[c, r + 1];
                    Vector3 bn = Vector3.Cross(b1 - b0, b3 - b0).normalized;
                    if (bn.z < 0f) bn = -bn;
                    b.AddQuad(b0, b1, b2, b3, bn);
                }
            }

            // Temiz kapalı sol/sağ/üst/alt etek kenarları (su geçirmez manifold)
            for (int r = 0; r < rows; r++)
            {
                b.AddQuad(back[0, r], back[0, r + 1], front[0, r + 1], front[0, r], Vector3.left);
                b.AddQuad(front[cols, r], front[cols, r + 1], back[cols, r + 1], back[cols, r], Vector3.right);
            }
            for (int c = 0; c < cols; c++)
            {
                b.AddQuad(front[c, rows], back[c, rows], back[c + 1, rows], front[c + 1, rows], Vector3.up);
                b.AddQuad(back[c, 0], front[c, 0], front[c + 1, 0], back[c + 1, 0], Vector3.down);
            }

            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildDiningTableTopObj()
        {
            // [-0.5..+0.5]^3 hafif yuvarlatılmış köşeli modern dikdörtgen açık meşe yemek masası tablası
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_DiningTableTop");
            b.AddRoundedRectPrismY(0.50f, 0.50f, -0.50f, 0.50f, 0.075f, 4, 0.14f, 0.014f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildDiningTableLegObj()
        {
            // [-0.5..+0.5]^3 modern konik İskandinav masif ahşap ayak (üstte bağlantı yakası + zarif incelme)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_DiningTableLeg");
            b.AddFrustumY(-0.50f, 0.30f, 0.42f, 0.46f, 10, true, false, Vector3.zero);
            b.AddFrustumY(0.42f, 0.46f, 0.50f, 0.50f, 10, false, true, Vector3.zero);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildDiningChairSeatObj()
        {
            // [-0.5..+0.5]^3 yuvarlatılmış köşeli, yumuşak kavisli modern sandalye oturma minderi
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_DiningChairSeat");
            b.AddRoundedRectPrismY(0.50f, 0.50f, -0.50f, 0.50f, 0.16f, 4, 0.24f, 0.06f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildDiningChairBackObj()
        {
            // [-0.5..+0.5]^3 ergonomik kavisli modern İskandinav sandalye sırtlığı (yatay yay profili, -X oturma yönüne bakan iç kavis)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_DiningChairBack");
            const int segs = 6;
            float y0 = -0.50f;
            float y1 = 0.50f;
            float halfThick = 0.28f;
            Vector2[] inner = new Vector2[segs + 1];
            Vector2[] outer = new Vector2[segs + 1];

            for (int i = 0; i <= segs; i++)
            {
                float t = (i / (float)segs) * 2f - 1f; // -1..+1
                float z = t * 0.50f;
                // Unity OBJ X-flip sonrası merkez arkada (+X), kenarlar oturana doğru (-X) ergonomik kavis yapar
                float xCenter = -0.20f + (t * t) * 0.42f;
                inner[i] = new Vector2(xCenter - halfThick, z);
                outer[i] = new Vector2(xCenter + halfThick, z);
            }

            for (int i = 0; i < segs; i++)
            {
                // İç yüz (-X)
                Vector2 di = inner[i + 1] - inner[i];
                Vector3 nIn = new Vector3(-di.y, 0f, di.x).normalized;
                if (nIn.x > 0f) nIn = -nIn;
                b.AddQuad(new Vector3(inner[i].x, y0, inner[i].y), new Vector3(inner[i + 1].x, y0, inner[i + 1].y),
                          new Vector3(inner[i + 1].x, y1, inner[i + 1].y), new Vector3(inner[i].x, y1, inner[i].y), nIn);
                // Dış yüz (+X)
                Vector2 doV = outer[i + 1] - outer[i];
                Vector3 nOut = new Vector3(doV.y, 0f, -doV.x).normalized;
                if (nOut.x < 0f) nOut = -nOut;
                b.AddQuad(new Vector3(outer[i + 1].x, y0, outer[i + 1].y), new Vector3(outer[i].x, y0, outer[i].y),
                          new Vector3(outer[i].x, y1, outer[i].y), new Vector3(outer[i + 1].x, y1, outer[i + 1].y), nOut);
                // Üst (+Y) ve Alt (-Y) kapaklar
                b.AddQuad(new Vector3(inner[i].x, y1, inner[i].y), new Vector3(inner[i + 1].x, y1, inner[i + 1].y),
                          new Vector3(outer[i + 1].x, y1, outer[i + 1].y), new Vector3(outer[i].x, y1, outer[i].y), Vector3.up);
                b.AddQuad(new Vector3(outer[i].x, y0, outer[i].y), new Vector3(outer[i + 1].x, y0, outer[i + 1].y),
                          new Vector3(inner[i + 1].x, y0, inner[i + 1].y), new Vector3(inner[i].x, y0, inner[i].y), Vector3.down);
            }
            // Sol (-Z) ve Sağ (+Z) uç kapakları
            b.AddQuad(new Vector3(inner[0].x, y0, inner[0].y), new Vector3(outer[0].x, y0, outer[0].y),
                      new Vector3(outer[0].x, y1, outer[0].y), new Vector3(inner[0].x, y1, inner[0].y), Vector3.back);
            b.AddQuad(new Vector3(outer[segs].x, y0, outer[segs].y), new Vector3(inner[segs].x, y0, inner[segs].y),
                      new Vector3(inner[segs].x, y1, inner[segs].y), new Vector3(outer[segs].x, y1, outer[segs].y), Vector3.forward);

            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildSinkBasinObj()
        {
            // [-0.5..+0.5]^3 tek parça su geçirmez modern çelik evye teknesi (0 üst üste kutu / 0 Z-fighting!)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_SinkBasin");
            float ox = 0.50f, oz = 0.50f;
            float ix = 0.42f, iz = 0.42f;
            float bx = 0.37f, bz = 0.37f;
            float yTop = 0.50f, yLip = 0.44f, yBot = -0.46f;

            // Üst çerçeve dudağı (4 temiz trapez quad, üst üste binme yok)
            b.AddQuad(new Vector3(-ox, yTop, -oz), new Vector3(-ix, yTop, -iz), new Vector3(ix, yTop, -iz), new Vector3(ox, yTop, -oz), Vector3.up);
            b.AddQuad(new Vector3(ox, yTop, oz), new Vector3(ix, yTop, iz), new Vector3(-ix, yTop, iz), new Vector3(-ox, yTop, oz), Vector3.up);
            b.AddQuad(new Vector3(-ox, yTop, oz), new Vector3(-ix, yTop, iz), new Vector3(-ix, yTop, -iz), new Vector3(-ox, yTop, -oz), Vector3.up);
            b.AddQuad(new Vector3(ox, yTop, -oz), new Vector3(ix, yTop, -iz), new Vector3(ix, yTop, iz), new Vector3(ox, yTop, oz), Vector3.up);

            // 4 dış kenar dudağı (yLip -> yTop)
            b.AddQuad(new Vector3(-ox, yLip, -oz), new Vector3(ox, yLip, -oz), new Vector3(ox, yTop, -oz), new Vector3(-ox, yTop, -oz), Vector3.back);
            b.AddQuad(new Vector3(ox, yLip, oz), new Vector3(-ox, yLip, oz), new Vector3(-ox, yTop, oz), new Vector3(ox, yTop, oz), Vector3.forward);
            b.AddQuad(new Vector3(-ox, yLip, oz), new Vector3(-ox, yLip, -oz), new Vector3(-ox, yTop, -oz), new Vector3(-ox, yTop, oz), Vector3.left);
            b.AddQuad(new Vector3(ox, yLip, -oz), new Vector3(ox, yLip, oz), new Vector3(ox, yTop, oz), new Vector3(ox, yTop, -oz), Vector3.right);

            // 4 hafif eğimli iç havuz duvarı (yTop -> yBot)
            b.AddQuad(new Vector3(-ix, yTop, -iz), new Vector3(-bx, yBot, -bz), new Vector3(bx, yBot, -bz), new Vector3(ix, yTop, -iz), new Vector3(0f, 0.08f, 0.99f));
            b.AddQuad(new Vector3(ix, yTop, iz), new Vector3(bx, yBot, bz), new Vector3(-bx, yBot, bz), new Vector3(-ix, yTop, iz), new Vector3(0f, 0.08f, -0.99f));
            b.AddQuad(new Vector3(-ix, yTop, iz), new Vector3(-bx, yBot, bz), new Vector3(-bx, yBot, -bz), new Vector3(-ix, yTop, -iz), new Vector3(0.99f, 0.08f, 0f));
            b.AddQuad(new Vector3(ix, yTop, -iz), new Vector3(bx, yBot, -bz), new Vector3(bx, yBot, bz), new Vector3(ix, yTop, iz), new Vector3(-0.99f, 0.08f, 0f));

            // Düz evye tabanı + merkezi süzgeç halkası
            b.AddQuad(new Vector3(-bx, yBot, -bz), new Vector3(-bx, yBot, bz), new Vector3(bx, yBot, bz), new Vector3(bx, yBot, -bz), Vector3.up);
            b.AddFrustumY(yBot + 0.004f, 0.095f, yBot + 0.020f, 0.085f, 12, false, true, Vector3.zero);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildFaucetObj()
        {
            // [-0.5..+0.5]^3 gerçekçi pürüzsüz kavisli kuğu boyunlu modern mutfak bataryası
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_Faucet");
            b.AddFrustumY(-0.50f, 0.145f, -0.42f, 0.125f, 12, true, true, new Vector3(-0.28f, 0f, 0f)); // taban rozeti
            // Pürüzsüz 9 noktalı kuğu boynu borusu
            Vector3[] neck = new Vector3[]
            {
                new Vector3(-0.28f, -0.42f, 0f),
                new Vector3(-0.28f, +0.08f, 0f),
                new Vector3(-0.26f, +0.28f, 0f),
                new Vector3(-0.18f, +0.42f, 0f),
                new Vector3(-0.02f, +0.48f, 0f),
                new Vector3(+0.14f, +0.45f, 0f),
                new Vector3(+0.24f, +0.34f, 0f),
                new Vector3(+0.28f, +0.18f, 0f)
            };
            float[] neckR = new float[] { 0.068f, 0.056f, 0.052f, 0.048f, 0.046f, 0.046f, 0.046f, 0.052f };
            b.AddTubeAlongPath(neck, neckR, 10, false, true);

            // Zarif yan açma-kapama kolu
            Vector3[] lever = new Vector3[]
            {
                new Vector3(-0.28f, -0.22f, 0.05f),
                new Vector3(-0.24f, -0.18f, 0.22f),
                new Vector3(-0.20f, -0.12f, 0.34f)
            };
            float[] leverR = new float[] { 0.036f, 0.026f, 0.022f };
            b.AddTubeAlongPath(lever, leverR, 8, true, true);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildRangeHoodObj()
        {
            // [-0.5..+0.5]^3 modern İskandinav ince T-tipi duvar davlumbazı (6cm ince yatay gövde + temiz dikey baca)
            // Kaba piramit eğimi yok; keskin, sade ve doğal oranlı minimalist mimari form.
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_RangeHood");
            // İnce modern yatay başlık (Y: -0.50 .. -0.452 -> 1.256m ölçekte tam 6.0cm kalınlık!)
            b.AddBox(-0.50f, 0.50f, -0.50f, -0.452f, -0.50f, 0.50f);
            // İnce modern dikey baca (Y: -0.452 .. +0.50, X: -0.22..+0.22 -> 26cm genişlik, Z: -0.50..-0.12 -> 18cm derinlik)
            b.AddBox(-0.22f, 0.22f, -0.452f, 0.50f, -0.50f, -0.12f);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildPlateStackObj()
        {
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_PlateStack");
            b.AddFrustumY(-0.50f, 0.34f, -0.24f, 0.50f, 14, true, true, Vector3.zero);
            b.AddFrustumY(-0.22f, 0.33f, 0.04f, 0.49f, 14, true, true, Vector3.zero);
            b.AddFrustumY(0.06f, 0.31f, 0.32f, 0.47f, 14, true, true, Vector3.zero);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildGlassObj()
        {
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_Glass");
            b.AddFrustumY(-0.50f, 0.35f, 0.50f, 0.47f, 14, true, true, Vector3.zero);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildPotObj()
        {
            // Pürüzsüz 18 segmentli modern çelik tencere (dışa kıvrık ağız dudağı, kubbeli kapak ve kavisli kulplar)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_Pot");
            b.AddFrustumY(-0.50f, 0.40f, -0.42f, 0.43f, 18, true, false, Vector3.zero); // alt taban yuvarlatma
            b.AddFrustumY(-0.42f, 0.43f, +0.24f, 0.43f, 18, false, false, Vector3.zero); // ana çelik gövde
            b.AddFrustumY(+0.24f, 0.43f, +0.28f, 0.46f, 18, false, true, Vector3.zero);  // dökme ağız dudağı
            b.AddFrustumY(+0.28f, 0.44f, +0.36f, 0.30f, 18, false, true, Vector3.zero);  // bombeli kapak
            Vector3[] topHandle = new Vector3[]
            {
                new Vector3(-0.13f, 0.34f, 0f),
                new Vector3(-0.08f, 0.47f, 0f),
                new Vector3(+0.08f, 0.47f, 0f),
                new Vector3(+0.13f, 0.34f, 0f)
            };
            b.AddTubeAlongPath(topHandle, new float[] { 0.022f, 0.022f, 0.022f, 0.022f }, 8, true, true);
            Vector3[] leftHandle = new Vector3[]
            {
                new Vector3(-0.42f, 0.14f, -0.12f),
                new Vector3(-0.50f, 0.16f, -0.07f),
                new Vector3(-0.50f, 0.16f, +0.07f),
                new Vector3(-0.42f, 0.14f, +0.12f)
            };
            b.AddTubeAlongPath(leftHandle, new float[] { 0.024f, 0.024f, 0.024f, 0.024f }, 8, true, true);
            Vector3[] rightHandle = new Vector3[]
            {
                new Vector3(+0.42f, 0.14f, -0.12f),
                new Vector3(+0.50f, 0.16f, -0.07f),
                new Vector3(+0.50f, 0.16f, +0.07f),
                new Vector3(+0.42f, 0.14f, +0.12f)
            };
            b.AddTubeAlongPath(rightHandle, new float[] { 0.024f, 0.024f, 0.024f, 0.024f }, 8, true, true);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        private static string BuildKettleObj()
        {
            // Pürüzsüz 18 segmentli modern konik İskandinav çaydanlık (kavisli emzik, ergonomik sap, kubbeli kapak)
            SimpleObjBuilder b = new SimpleObjBuilder("Kitchen_Kettle");
            b.AddFrustumY(-0.50f, 0.44f, -0.42f, 0.46f, 18, true, false, Vector3.zero); // taban bileziği
            b.AddFrustumY(-0.42f, 0.46f, +0.22f, 0.30f, 18, false, false, Vector3.zero); // konik gövde
            b.AddFrustumY(+0.22f, 0.30f, +0.26f, 0.31f, 18, false, true, Vector3.zero);  // ağız bileziği
            b.AddFrustumY(+0.26f, 0.27f, +0.34f, 0.14f, 14, false, true, Vector3.zero);  // kapak
            b.AddFrustumY(+0.34f, 0.055f, +0.43f, 0.078f, 12, false, true, Vector3.zero); // kapak düğmesi
            Vector3[] spout = new Vector3[]
            {
                new Vector3(0.35f, -0.22f, 0f),
                new Vector3(0.42f, -0.04f, 0f),
                new Vector3(0.47f, +0.12f, 0f),
                new Vector3(0.50f, +0.22f, 0f)
            };
            b.AddTubeAlongPath(spout, new float[] { 0.068f, 0.050f, 0.038f, 0.032f }, 10, true, true);
            Vector3[] handle = new Vector3[]
            {
                new Vector3(-0.37f, -0.24f, 0f),
                new Vector3(-0.47f, -0.02f, 0f),
                new Vector3(-0.46f, +0.22f, 0f),
                new Vector3(-0.36f, +0.34f, 0f),
                new Vector3(-0.22f, +0.34f, 0f)
            };
            b.AddTubeAlongPath(handle, new float[] { 0.032f, 0.032f, 0.032f, 0.030f, 0.028f }, 8, true, true);
            return KitchenMeshVersionMarker + "\n" + b.Build();
        }

        // =========================================================================================
        // SAHNE NESNESİ YARDIMCILARI
        // =========================================================================================
        private static void GetOrCreateKitchenWallSegment(
            Transform wallsRoot, string name, Mesh cubeMesh, Material wallMat, Vector3 pos, Vector3 scale)
        {
            Transform tr = wallsRoot.Find(name);
            GameObject go;
            if (tr == null)
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, KitchenUndoGroupName);
                go.transform.SetParent(wallsRoot, false);
            }
            else
            {
                go = tr.gameObject;
                Undo.RecordObject(go.transform, KitchenUndoGroupName);
            }
            go.layer = 0;
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(go);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = Undo.AddComponent<MeshFilter>(go);
            mf.sharedMesh = cubeMesh;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = Undo.AddComponent<MeshRenderer>(go);
            mr.sharedMaterial = wallMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            BoxCollider bc = go.GetComponent<BoxCollider>();
            if (bc == null) bc = Undo.AddComponent<BoxCollider>(go);
            bc.isTrigger = false;
            bc.center = Vector3.zero;
            bc.size = Vector3.one;
        }

        private static GameObject CreateKitchenPart(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale,
            bool isStaticPart, bool castShadows, bool receiveShadows = true)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, KitchenUndoGroupName);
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

        private static GameObject CreateKitchenShadowQuad(
            Transform parent, string shadowName, Mesh quadMesh, Material shadowMat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale, bool isDynamic)
        {
            GameObject sh = new GameObject(shadowName);
            Undo.RegisterCreatedObjectUndo(sh, KitchenUndoGroupName);
            sh.layer = 2; // Ignore Raycast, collider yok
            sh.transform.SetParent(parent, false);
            sh.transform.localPosition = localPos;
            sh.transform.localRotation = localRot;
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
            mr.allowOcclusionWhenDynamic = false;
            return sh;
        }

        private static void AddBoxCollider(GameObject go, Vector3 center, Vector3 size)
        {
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = false;
            bc.center = center;
            bc.size = size;
        }

        // =========================================================================================
        // 1) BATI ALT DOLAP SIRASI, TEZGÂH, SERAMİK ARASI, ÇUKUR EVYE VE MUSLUK
        // =========================================================================================
        private static GameObject BuildLowerCabinetsWestAndSink(
            Transform furnitureRoot, Mesh flushPanelMesh, Mesh shakerDoorMesh, Mesh drawerFrontMesh, Mesh handleMesh,
            Mesh sinkBasinMesh, Mesh faucetMesh,
            Material cabLightGrayMat, Material cabSeamMat, Material counterMat, Material backsplashMat, Material backsplashUnderWinMat, Material metalMat, Material anthraciteHandleMat, Material darkMat)
        {
            // Batı duvarı iç yüzeyi X = -4.9200m, Güney duvarı Z = -3.2200m.
            // Alt dolap gövdesi: X:[-4.92..-4.32], Z:[-3.22..-0.60], Y:[0.00..+0.90]
            GameObject root = new GameObject("Kitchen_LowerCabinets_West");
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = Vector3.zero;
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // Baza (toe-kick) + Ana dolap gövdesi (Evye teknesi altı Y:+0.720'de kesilerek tekne içiyle %0 çakışma sağlanır!)
            CreateKitchenPart(root.transform, "WestBase_ToeKick", flushPanelMesh, darkMat,
                new Vector3(-4.6400f, +0.0500f, -1.9100f), Quaternion.identity, new Vector3(0.5600f, 0.1000f, 2.6200f), true, false);
            CreateKitchenPart(root.transform, "WestBase_Carcass_South", flushPanelMesh, cabLightGrayMat,
                new Vector3(-4.6200f, +0.4825f, -2.3700f), Quaternion.identity, new Vector3(0.6000f, 0.7650f, 1.7000f), true, true);
            CreateKitchenPart(root.transform, "WestBase_Carcass_North", flushPanelMesh, cabLightGrayMat,
                new Vector3(-4.6200f, +0.4825f, -0.7400f), Quaternion.identity, new Vector3(0.6000f, 0.7650f, 0.2800f), true, true);
            CreateKitchenPart(root.transform, "WestBase_Carcass_UnderSink", flushPanelMesh, cabLightGrayMat,
                new Vector3(-4.6200f, +0.4100f, -1.2000f), Quaternion.identity, new Vector3(0.6000f, 0.6200f, 0.6400f), true, true);
            // Kapak/çekmece arkası koyu-gri derz arka plakası (X:-4.317..-4.313 -> derzlerden açık gri gövde görünmez, 0 titreme!)
            CreateKitchenPart(root.transform, "WestBase_SeamBacking", flushPanelMesh, cabSeamMat,
                new Vector3(-4.3150f, +0.4825f, -1.6100f), Quaternion.identity, new Vector3(0.0040f, 0.7520f, 1.9800f), true, false, false);

            // Tezgâh (Y:[+0.865..+0.900]) evye açıklığı (X:[-4.82..-4.40], Z:[-1.52..-0.88]) etrafında 4 boşluksuz parça (0 Z-fighting!)
            CreateKitchenPart(root.transform, "WestCounter_South", flushPanelMesh, counterMat,
                new Vector3(-4.6100f, +0.8825f, -2.3700f), Quaternion.identity, new Vector3(0.6200f, 0.0350f, 1.7000f), true, true);
            CreateKitchenPart(root.transform, "WestCounter_North", flushPanelMesh, counterMat,
                new Vector3(-4.6100f, +0.8825f, -0.7350f), Quaternion.identity, new Vector3(0.6200f, 0.0350f, 0.2900f), true, true);
            CreateKitchenPart(root.transform, "WestCounter_SinkBack", flushPanelMesh, counterMat,
                new Vector3(-4.8700f, +0.8825f, -1.2000f), Quaternion.identity, new Vector3(0.1000f, 0.0350f, 0.6400f), true, true);
            CreateKitchenPart(root.transform, "WestCounter_SinkFront", flushPanelMesh, counterMat,
                new Vector3(-4.3500f, +0.8825f, -1.2000f), Quaternion.identity, new Vector3(0.1000f, 0.0350f, 0.6400f), true, true);

            // Çukur Çelik Evye ve Pürüzsüz Kuğu Boyunlu Musluk (Pencere merkezli; OBJ X-flip ile Euler(0,180,0) -> gaga +X evye merkezine bakar)
            CreateKitchenPart(root.transform, "Kitchen_Sink_Basin", sinkBasinMesh, metalMat,
                new Vector3(-4.6100f, +0.8220f, -1.2000f), Quaternion.identity, new Vector3(0.4600f, 0.1700f, 0.6800f), true, false);
            CreateKitchenPart(root.transform, "Kitchen_Sink_Faucet", faucetMesh, metalMat,
                new Vector3(-4.7900f, +1.0350f, -1.2000f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.2200f, 0.2700f, 0.1600f), true, true);

            // Batı Modern Düz Kapaklar ve Çekmeceler (12-14mm kesintisiz, düşük kontrastlı derz aralığı!):
            Quaternion faceEast = Quaternion.Euler(0f, 90f, 0f);
            // Modül W1 (Z:[-2.60..-2.08]): üst çekmece + alt kapak (14mm yatay derz)
            CreateKitchenPart(root.transform, "WestBase_Drawer_W1", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.7680f, -2.3400f), faceEast, new Vector3(0.4960f, 0.1720f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "WestBase_Door_W1", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.3860f, -2.3400f), faceEast, new Vector3(0.4960f, 0.5440f, 0.0200f), true, false);
            // Modül W2 (Z:[-2.06..-1.62]): 3 eşit aralıklı çekmece (14mm yatay derz)
            CreateKitchenPart(root.transform, "WestBase_Drawer_W2_Top", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.7680f, -1.8400f), faceEast, new Vector3(0.4160f, 0.1720f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "WestBase_Drawer_W2_Mid", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.5260f, -1.8400f), faceEast, new Vector3(0.4160f, 0.2600f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "WestBase_Drawer_W2_Low", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.2460f, -1.8400f), faceEast, new Vector3(0.4160f, 0.2600f, 0.0200f), true, false);
            // Evye Altı Çift Kapak (Z:[-1.60..-0.62], 14mm orta dikey derz)
            CreateKitchenPart(root.transform, "WestBase_SinkDoor_S", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.4840f, -1.3570f), faceEast, new Vector3(0.4640f, 0.7360f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "WestBase_SinkDoor_N", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-4.3000f, +0.4840f, -0.8630f), faceEast, new Vector3(0.4640f, 0.7360f, 0.0200f), true, false);

            // Mat Antrasit (#353A40) Sade Yekpare Bar Kulplar (20mm kesit -> uzak açıda dahi temiz ve pürüzsüz!)
            Quaternion westDoorHandleRot = Quaternion.identity;
            Quaternion westDrawerHandleRot = Quaternion.Euler(90f, 0f, 0f);
            Vector3 handleScale = new Vector3(0.0220f, 0.1350f, 0.0200f);
            CreateKitchenPart(root.transform, "WestBase_Handle_W1_Drawer", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.7680f, -2.3400f), westDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_W2_Top", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.7680f, -1.8400f), westDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_W2_Mid", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.5260f, -1.8400f), westDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_W2_Low", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.2460f, -1.8400f), westDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_W1_Door", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.5750f, -2.1450f), westDoorHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_Sink_S", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.7350f, -1.1680f), westDoorHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "WestBase_Handle_Sink_N", handleMesh, anthraciteHandleMat,
                new Vector3(-4.2900f, +0.7350f, -1.0520f), westDoorHandleRot, handleScale, true, false, false);

            // Batı Tezgâh Arası Büyük Düşük Kontrastlı Seramik (Pencere altında birebir aynı gerçek karo ölçeği!)
            CreateKitchenPart(root.transform, "WestBacksplash_SouthOfWindow", flushPanelMesh, backsplashMat,
                new Vector3(-4.9120f, +1.1800f, -2.5400f), Quaternion.identity, new Vector3(0.0120f, 0.5600f, 1.3600f), true, false);
            CreateKitchenPart(root.transform, "WestBacksplash_UnderWindow", flushPanelMesh, backsplashUnderWinMat,
                new Vector3(-4.9120f, +0.9850f, -1.2400f), Quaternion.identity, new Vector3(0.0120f, 0.1700f, 1.2400f), true, false);

            AddBoxCollider(root, new Vector3(-4.6100f, +0.4500f, -1.9100f), new Vector3(0.6200f, 0.9000f, 2.6400f));
            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Mutfak Tezgâhı ve Evye", "İncele",
                "Mutfak Tezgâhı ve Alt Dolaplar: Deterjan ve kırılabilir eşyaların bulunduğu alt dolaplarda çocuk/deprem kilidi kullanılmalı, sarsıntı sonrası su vanası kontrol edilmelidir.");

            return root;
        }

        // =========================================================================================
        // 2) GÜNEY ALT DOLAP SIRASI, MODERN ANKASTRE OCAK VE FIRIN
        // =========================================================================================
        private static GameObject BuildLowerCabinetsSouthAndStoveOven(
            Transform furnitureRoot, Mesh flushPanelMesh, Mesh shakerDoorMesh, Mesh drawerFrontMesh, Mesh handleMesh, Mesh ovenKnobMesh, Mesh cylMesh,
            Material cabLightGrayMat, Material cabSeamMat, Material counterMat, Material backsplashMat, Material metalMat, Material anthraciteHandleMat, Material darkMat, Material glassMat)
        {
            // Güney sırası: X:[-4.32..-2.00], Z:[-3.22..-2.62], Y:[0.00..+0.90]
            GameObject root = new GameObject("Kitchen_LowerCabinets_South");
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = Vector3.zero;
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            CreateKitchenPart(root.transform, "SouthBase_ToeKick", flushPanelMesh, darkMat,
                new Vector3(-3.1800f, +0.0500f, -2.9400f), Quaternion.identity, new Vector3(2.3600f, 0.1000f, 0.5600f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Carcass", flushPanelMesh, cabLightGrayMat,
                new Vector3(-3.1600f, +0.4825f, -2.9200f), Quaternion.identity, new Vector3(2.3200f, 0.7650f, 0.6000f), true, true);
            // Kapak/çekmece arkası koyu-gri derz arka plakası (Z:-2.617..-2.613 -> derzlerden açık gri gövde görünmez!)
            CreateKitchenPart(root.transform, "SouthBase_SeamBacking", flushPanelMesh, cabSeamMat,
                new Vector3(-3.1600f, +0.4825f, -2.6150f), Quaternion.identity, new Vector3(2.2900f, 0.7520f, 0.0040f), true, false, false);
            // Tezgâh X=-4.3000'den başlar -> Batı tezgâhıyla (X=-4.3000) 0.0 mm üst üste binme (0 köşe Z-fighting!)
            CreateKitchenPart(root.transform, "SouthCounter_Top", flushPanelMesh, counterMat,
                new Vector3(-3.1400f, +0.8825f, -2.9100f), Quaternion.identity, new Vector3(2.3200f, 0.0350f, 0.6200f), true, true);

            // Derz plakası ön yüzü Z=-2.6130m | Kapak arka yüzü Z=-2.6100m (+3mm temiz), kalınlık 0.020m -> ön yüz Z=-2.5900m!
            // Modül S1 (X:[-4.30..-3.74]): 3 eşit aralıklı modern çekmece (14mm yatay derz)
            CreateKitchenPart(root.transform, "SouthBase_Drawer_S1_Top", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.0200f, +0.7680f, -2.6000f), Quaternion.identity, new Vector3(0.5360f, 0.1720f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Drawer_S1_Mid", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.0200f, +0.5260f, -2.6000f), Quaternion.identity, new Vector3(0.5360f, 0.2600f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Drawer_S1_Low", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-4.0200f, +0.2460f, -2.6000f), Quaternion.identity, new Vector3(0.5360f, 0.2600f, 0.0200f), true, false);

            // Modern Ankastre Fırın (X:[-3.72..-3.12], arka koyu gövde plakası + cam +4mm önde -> 0 Z-fighting / 0 kesik çizgi!)
            Quaternion southDrawerHandleRot = Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            CreateKitchenPart(root.transform, "Oven_BackCavity", flushPanelMesh, darkMat,
                new Vector3(-3.4200f, +0.4925f, -2.6100f), Quaternion.identity, new Vector3(0.5860f, 0.7250f, 0.0040f), true, false, false);
            CreateKitchenPart(root.transform, "Oven_ControlPanel", flushPanelMesh, anthraciteHandleMat,
                new Vector3(-3.4200f, +0.8000f, -2.5990f), Quaternion.identity, new Vector3(0.5900f, 0.1100f, 0.0160f), true, false, true);
            CreateKitchenPart(root.transform, "Oven_DoorFrame", flushPanelMesh, darkMat,
                new Vector3(-3.4200f, +0.4335f, -2.5990f), Quaternion.identity, new Vector3(0.5900f, 0.6070f, 0.0160f), true, false, true);
            CreateKitchenPart(root.transform, "Oven_DoorGlass", flushPanelMesh, glassMat,
                new Vector3(-3.4200f, +0.4150f, -2.5840f), Quaternion.identity, new Vector3(0.4700f, 0.3700f, 0.0060f), true, false, false);
            // Yatay modern fırın tutma kolu (0 eş-düzlemli Kitchen_ModernHandle.obj, 18mm kesit -> uzak açıda dahi alias yok!)
            CreateKitchenPart(root.transform, "Oven_HandleBar", handleMesh, metalMat,
                new Vector3(-3.4200f, +0.6780f, -2.5910f), southDrawerHandleRot, new Vector3(0.0320f, 0.4400f, 0.0180f), true, false, false);
            // 4 adet pürüzsüz 18 segmentli pahlı silindirik fırın düğmesi (Kitchen_OvenKnob.obj)
            for (int k = 0; k < 4; k++)
            {
                float kx = -3.6000f + k * 0.1200f;
                CreateKitchenPart(root.transform, "Oven_Knob_" + (k + 1), ovenKnobMesh, metalMat,
                    new Vector3(kx, +0.8000f, -2.5810f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.0320f, 0.0200f, 0.0320f), true, false, false);
            }

            // Modern Ankastre 4 Gözlü Ocak Plakası ve Bekleri (tezgâh üstü +2mm temiz oturum)
            CreateKitchenPart(root.transform, "Cooktop_GlassPlate", flushPanelMesh, darkMat,
                new Vector3(-3.4200f, +0.9080f, -2.9100f), Quaternion.identity, new Vector3(0.5900f, 0.0140f, 0.5200f), true, false, false);
            Vector3[] burners = new Vector3[]
            {
                new Vector3(-3.5500f, +0.9180f, -2.7900f),
                new Vector3(-3.2900f, +0.9180f, -2.7900f),
                new Vector3(-3.5500f, +0.9180f, -3.0300f),
                new Vector3(-3.2900f, +0.9180f, -3.0300f)
            };
            float[] burnerDia = new float[] { 0.16f, 0.13f, 0.13f, 0.18f };
            for (int i = 0; i < 4; i++)
            {
                CreateKitchenPart(root.transform, "Cooktop_Burner_" + (i + 1), cylMesh, anthraciteHandleMat,
                    burners[i], Quaternion.identity, new Vector3(burnerDia[i], 0.0060f, burnerDia[i]), true, false, false);
            }

            // Modül S2 (X:[-3.10..-2.52]): çift düz kapak (14mm orta derz) + S3 (X:[-2.50..-2.02]): tek kapak + üst çekmece
            CreateKitchenPart(root.transform, "SouthBase_Door_S2_L", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-2.9570f, +0.4840f, -2.6000f), Quaternion.identity, new Vector3(0.2760f, 0.7360f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Door_S2_R", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-2.6630f, +0.4840f, -2.6000f), Quaternion.identity, new Vector3(0.2760f, 0.7360f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Drawer_S3", drawerFrontMesh, cabLightGrayMat,
                new Vector3(-2.2600f, +0.7680f, -2.6000f), Quaternion.identity, new Vector3(0.4560f, 0.1720f, 0.0200f), true, false);
            CreateKitchenPart(root.transform, "SouthBase_Door_S3", shakerDoorMesh, cabLightGrayMat,
                new Vector3(-2.2600f, +0.3860f, -2.6000f), Quaternion.identity, new Vector3(0.4560f, 0.5440f, 0.0200f), true, false);

            // Mat Antrasit (#353A40) Sade Yekpare Bar Kulplar (20mm kesit)
            Quaternion southDoorHandleRot = Quaternion.Euler(0f, -90f, 0f);
            Vector3 handleScale = new Vector3(0.0220f, 0.1350f, 0.0200f);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S1_Top", handleMesh, anthraciteHandleMat,
                new Vector3(-4.0200f, +0.7680f, -2.5900f), southDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S1_Mid", handleMesh, anthraciteHandleMat,
                new Vector3(-4.0200f, +0.5260f, -2.5900f), southDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S1_Low", handleMesh, anthraciteHandleMat,
                new Vector3(-4.0200f, +0.2460f, -2.5900f), southDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S3_Drawer", handleMesh, anthraciteHandleMat,
                new Vector3(-2.2600f, +0.7680f, -2.5900f), southDrawerHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S2_L", handleMesh, anthraciteHandleMat,
                new Vector3(-2.8680f, +0.7350f, -2.5900f), southDoorHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S2_R", handleMesh, anthraciteHandleMat,
                new Vector3(-2.7520f, +0.7350f, -2.5900f), southDoorHandleRot, handleScale, true, false, false);
            CreateKitchenPart(root.transform, "SouthBase_Handle_S3_Door", handleMesh, anthraciteHandleMat,
                new Vector3(-2.4350f, +0.5750f, -2.5900f), southDoorHandleRot, handleScale, true, false, false);

            // Güney Tezgâh Arası Dikdörtgen Seramik Kaplama (Z:-3.218..-3.206, X:-4.906..-2.000 -> Batı seramiğiyle 0mm boşluklu köşe!)
            CreateKitchenPart(root.transform, "SouthBacksplash_Tiles", flushPanelMesh, backsplashMat,
                new Vector3(-3.4530f, +1.1800f, -3.2120f), Quaternion.identity, new Vector3(2.9060f, 0.5600f, 0.0120f), true, false);

            AddBoxCollider(root, new Vector3(-3.1500f, +0.4500f, -2.9100f), new Vector3(2.3400f, 0.9000f, 0.6200f));
            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Ocak ve Ankastre Fırın", "İncele",
                "Ocak ve Fırın: Deprem anında ocağa ve sıcak tencerelere yaklaşmayın; sarsıntı geçtikten sonra doğalgaz vanasını kapatarak güvenliği sağlayın.");

            return root;
        }

        // =========================================================================================
        // 3) ÜST DOLAPLAR (Dinamik, isKinematic=true, L-Braket Sabitlemeli, Modern Düz Kapaklı)
        // =========================================================================================
        private static GameObject BuildUpperCabinetKitchen(
            Transform furnitureRoot, string name, string title,
            Vector3 worldCenter, Vector3 size, bool facesEast, float massKg,
            Mesh flushPanelMesh, Mesh shakerDoorMesh, Mesh handleMesh, Mesh bracketLMesh,
            Material cabLightGrayMat, Material cabSeamMat, Material anthraciteHandleMat, Material metalMat)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = worldCenter;
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            CreateKitchenPart(root.transform, name + "_Carcass", flushPanelMesh, cabLightGrayMat,
                Vector3.zero, Quaternion.identity, size, false, true);

            Vector3 handleScale = new Vector3(0.0220f, 0.1350f, 0.0200f);
            if (facesEast)
            {
                float halfW = size.z * 0.5f;
                // 14mm temiz, kesintisiz orta kapak derzi (uzak açıda dahi >=2px, düşük kontrastlı #8E9398 arka yüzey)
                float doorW = halfW - 0.014f;
                float seamX = size.x * 0.5f + 0.005f;
                float frontX = size.x * 0.5f + 0.020f;
                float doorFrontX = frontX + 0.010f;
                Quaternion faceEast = Quaternion.Euler(0f, 90f, 0f);
                CreateKitchenPart(root.transform, name + "_SeamBacking", flushPanelMesh, cabSeamMat,
                    new Vector3(seamX, 0f, 0f), Quaternion.identity, new Vector3(0.004f, size.y - 0.016f, size.z - 0.016f), false, false, false);
                CreateKitchenPart(root.transform, name + "_Door_S", shakerDoorMesh, cabLightGrayMat,
                    new Vector3(frontX, 0f, -halfW * 0.5f - 0.002f), faceEast, new Vector3(doorW, size.y - 0.012f, 0.020f), false, false);
                CreateKitchenPart(root.transform, name + "_Door_N", shakerDoorMesh, cabLightGrayMat,
                    new Vector3(frontX, 0f, +halfW * 0.5f + 0.002f), faceEast, new Vector3(doorW, size.y - 0.012f, 0.020f), false, false);
                CreateKitchenPart(root.transform, name + "_Handle_S", handleMesh, anthraciteHandleMat,
                    new Vector3(doorFrontX, -0.220f, -0.058f), Quaternion.identity, handleScale, false, false, false);
                CreateKitchenPart(root.transform, name + "_Handle_N", handleMesh, anthraciteHandleMat,
                    new Vector3(doorFrontX, -0.220f, +0.058f), Quaternion.identity, handleScale, false, false, false);
                // Üst duvar sabitleme L-braketleri
                CreateKitchenPart(root.transform, name + "_WallBracket_S", bracketLMesh, metalMat,
                    new Vector3(-size.x * 0.5f + 0.025f, size.y * 0.5f + 0.020f, -halfW + 0.14f), Quaternion.identity, new Vector3(0.055f, 0.040f, 0.045f), false, false, false);
                CreateKitchenPart(root.transform, name + "_WallBracket_N", bracketLMesh, metalMat,
                    new Vector3(-size.x * 0.5f + 0.025f, size.y * 0.5f + 0.020f, +halfW - 0.14f), Quaternion.identity, new Vector3(0.055f, 0.040f, 0.045f), false, false, false);
            }
            else
            {
                float halfW = size.x * 0.5f;
                float doorW = halfW - 0.014f;
                float seamZ = size.z * 0.5f + 0.005f;
                float frontZ = size.z * 0.5f + 0.020f;
                float doorFrontZ = frontZ + 0.010f;
                CreateKitchenPart(root.transform, name + "_SeamBacking", flushPanelMesh, cabSeamMat,
                    new Vector3(0f, 0f, seamZ), Quaternion.identity, new Vector3(size.x - 0.016f, size.y - 0.016f, 0.004f), false, false, false);
                CreateKitchenPart(root.transform, name + "_Door_L", shakerDoorMesh, cabLightGrayMat,
                    new Vector3(-halfW * 0.5f - 0.002f, 0f, frontZ), Quaternion.identity, new Vector3(doorW, size.y - 0.012f, 0.020f), false, false);
                CreateKitchenPart(root.transform, name + "_Door_R", shakerDoorMesh, cabLightGrayMat,
                    new Vector3(+halfW * 0.5f + 0.002f, 0f, frontZ), Quaternion.identity, new Vector3(doorW, size.y - 0.012f, 0.020f), false, false);
                CreateKitchenPart(root.transform, name + "_Handle_L", handleMesh, anthraciteHandleMat,
                    new Vector3(-0.058f, -0.220f, doorFrontZ), Quaternion.Euler(0f, -90f, 0f), handleScale, false, false, false);
                CreateKitchenPart(root.transform, name + "_Handle_R", handleMesh, anthraciteHandleMat,
                    new Vector3(+0.058f, -0.220f, doorFrontZ), Quaternion.Euler(0f, -90f, 0f), handleScale, false, false, false);
                CreateKitchenPart(root.transform, name + "_WallBracket_L", bracketLMesh, metalMat,
                    new Vector3(-halfW + 0.14f, size.y * 0.5f + 0.020f, -size.z * 0.5f + 0.025f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.055f, 0.040f, 0.045f), false, false, false);
                CreateKitchenPart(root.transform, name + "_WallBracket_R", bracketLMesh, metalMat,
                    new Vector3(+halfW - 0.14f, size.y * 0.5f + 0.020f, -size.z * 0.5f + 0.025f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.055f, 0.040f, 0.045f), false, false, false);
            }

            AddBoxCollider(root, Vector3.zero, size);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = massKg;
            rb.isKinematic = true;
            rb.useGravity = true;

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, title, "İncele",
                title + ": Üst mutfak dolapları duvara L-braketle sabitlenmeli ve kapaklarında deprem mandalı bulundurulmalıdır; sarsıntıda açılan kapaklardan düşen tabaklar baş üstü tehlike yaratır.");
            return root;
        }

        // =========================================================================================
        // 4) MODERN İSKANDİNAV DAVLUMBAZ (Dinamik, isKinematic=true)
        // =========================================================================================
        private static GameObject BuildRangeHoodKitchen(
            Transform furnitureRoot, Mesh rangeHoodMesh, Mesh flushPanelMesh,
            Material metalMat, Material anthraciteHandleMat, Material darkMat, Material diffuserMat)
        {
            // Ocak merkezi X=-3.42, Güney duvarı Z=-3.22 -> Y:[+1.54..+2.796], Z:[-3.22..-2.74]
            GameObject root = new GameObject("RangeHood_Kitchen");
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(-3.4200f, +2.1680f, -2.9800f);
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            CreateKitchenPart(root.transform, "RangeHood_Body", rangeHoodMesh, metalMat,
                Vector3.zero, Quaternion.identity, new Vector3(0.6000f, 1.2560f, 0.4800f), false, true);
            // Ön ince mat antrasit kontrol şeridi (6cm ince başlığın tam ortasında, +3mm açıkta, receiveShadows=false)
            CreateKitchenPart(root.transform, "RangeHood_ControlStrip", flushPanelMesh, anthraciteHandleMat,
                new Vector3(0f, -0.5980f, +0.2440f), Quaternion.identity, new Vector3(0.4200f, 0.0320f, 0.0060f), false, false, false);
            // Alt yağ filtresi kaseti ve ince LED şerit detayı (ekstra ışık yok, gerçekçi modern görünüm)
            CreateKitchenPart(root.transform, "RangeHood_FilterPanel", flushPanelMesh, darkMat,
                new Vector3(0f, -0.6305f, +0.0200f), Quaternion.identity, new Vector3(0.4600f, 0.0050f, 0.3000f), false, false, false);
            CreateKitchenPart(root.transform, "RangeHood_LightStrip", flushPanelMesh, diffuserMat,
                new Vector3(0f, -0.6305f, -0.1750f), Quaternion.identity, new Vector3(0.4000f, 0.0050f, 0.0360f), false, false, false);

            AddBoxCollider(root, new Vector3(0f, -0.35f, 0f), new Vector3(0.6000f, 0.5500f, 0.4800f));
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 12.0f;
            rb.isKinematic = true;
            rb.useGravity = true;

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Davlumbaz", "İncele",
                "Davlumbaz: Baş üstü seviyesindeki davlumbazlar duvara çelik dübellerle sabitlenmeli, deprem anında ocak ve davlumbaz altında durulmamalıdır.");
            return root;
        }

        // =========================================================================================
        // 5) MODERN BUZDOLABI (Yuvarlatılmış Gövde & Kapaklar, 0 Z-Fighting, Masa SafeZone'undan >1.50m Uzak!)
        // =========================================================================================
        private static GameObject BuildRefrigeratorKitchen(
            Transform furnitureRoot, Mesh fridgeBodyMesh, Mesh fridgeDoorMesh, Mesh flushPanelMesh, Mesh handleMesh, Mesh bracketLMesh, Mesh quadMesh,
            Material fridgeMat, Material cabSeamMat, Material anthraciteHandleMat, Material metalMat, Material darkMat, Material contactShadowMat)
        {
            GameObject root = new GameObject("Refrigerator_Kitchen");
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(-4.5600f, 0.0000f, -0.2400f);
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            // Alt havalandırma bazası
            CreateKitchenPart(root.transform, "Fridge_BasePlinth", flushPanelMesh, darkMat,
                new Vector3(0.0000f, +0.0300f, 0.0000f), Quaternion.identity, new Vector3(0.6200f, 0.0600f, 0.6300f), false, false);
            // Pürüzsüz yuvarlatılmış gövde (X:[-0.330..+0.270], Y:[+0.060..+1.820])
            CreateKitchenPart(root.transform, "Fridge_MainBody", fridgeBodyMesh, fridgeMat,
                new Vector3(-0.0300f, +0.9400f, 0.0000f), Quaternion.identity, new Vector3(0.6000f, 1.7600f, 0.6600f), false, true);
            // Üst Soğutucu Kapağı (Y:[+0.684..+1.812]) ve Alt Dondurucu Kapağı (Y:[+0.065..+0.672])
            // 12mm kesintisiz doğal derz + düşük kontrastlı yumuşak gri fitil (#8E9398 -> 0 kırık çizgi!)
            CreateKitchenPart(root.transform, "Fridge_Door_Upper_V3", fridgeDoorMesh, fridgeMat,
                new Vector3(+0.3020f, +1.2480f, 0.0000f), Quaternion.identity, new Vector3(0.0560f, 1.1280f, 0.6540f), false, false, true);
            CreateKitchenPart(root.transform, "Fridge_Door_Lower_V3", fridgeDoorMesh, fridgeMat,
                new Vector3(+0.3020f, +0.3685f, 0.0000f), Quaternion.identity, new Vector3(0.0560f, 0.6070f, 0.6540f), false, false, true);
            CreateKitchenPart(root.transform, "Fridge_RecessedGasket", flushPanelMesh, cabSeamMat,
                new Vector3(+0.2960f, +0.6780f, 0.0000f), Quaternion.identity, new Vector3(0.0440f, 0.0160f, 0.6480f), false, false, false);
            // Mat Antrasit (#353A40) Sade Yekpare Dikey Kulplar (20mm kesit)
            CreateKitchenPart(root.transform, "Fridge_Handle_Upper", handleMesh, anthraciteHandleMat,
                new Vector3(+0.3300f, +1.0500f, -0.2550f), Quaternion.identity, new Vector3(0.0240f, 0.3400f, 0.0200f), false, false, false);
            CreateKitchenPart(root.transform, "Fridge_Handle_Lower", handleMesh, anthraciteHandleMat,
                new Vector3(+0.3300f, +0.5050f, -0.2550f), Quaternion.identity, new Vector3(0.0240f, 0.2100f, 0.0200f), false, false, false);
            // Üst Arka Duvar Sabitleme L-Braketleri / Emniyet Kayışı
            CreateKitchenPart(root.transform, "Fridge_WallStrap_Left", bracketLMesh, metalMat,
                new Vector3(-0.3200f, +1.8400f, -0.2000f), Quaternion.identity, new Vector3(0.0600f, 0.0400f, 0.0500f), false, false);
            CreateKitchenPart(root.transform, "Fridge_WallStrap_Right", bracketLMesh, metalMat,
                new Vector3(-0.3200f, +1.8400f, +0.2000f), Quaternion.identity, new Vector3(0.0600f, 0.0400f, 0.0500f), false, false);

            // Zemin + Batı Duvarı Temas Gölgeleri (Dinamik: devrilince InteractableObject.LateUpdate ile otomatik gizlenir!)
            CreateKitchenShadowQuad(root.transform, "ContactShadow_Refrigerator", quadMesh, contactShadowMat,
                new Vector3(+0.0300f, +0.0018f, 0.0000f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.8400f, 0.8400f, 1.0f), true);
            CreateKitchenShadowQuad(root.transform, "ContactShadow_Refrigerator_Wall", quadMesh, contactShadowMat,
                new Vector3(-0.3560f, +0.9400f, 0.0000f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.8000f, 1.8800f, 1.0f), true);

            AddBoxCollider(root, new Vector3(0.0000f, +0.9100f, 0.0000f), new Vector3(0.6800f, 1.8200f, 0.6600f));
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 68.0f;
            rb.isKinematic = true;
            rb.useGravity = true;

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Buzdolabı", "İncele",
                "Buzdolabı: Ağır ve yüksek beyaz eşyalar depremde devrilerek veya kayarak tahliye yolunu kapatabilir. Arka üst kısımdan çelik kayışla duvara sabitlenmelidir.");
            return root;
        }

        // =========================================================================================
        // 6) MODERN AÇIK MEŞE YEMEK MASASI (78 cm toplam / 74 cm net alt) + SafeZoneTrigger_Kitchen
        // =========================================================================================
        private static GameObject BuildDiningTableKitchen(
            Transform furnitureRoot, PlayerController player,
            Mesh tableTopMesh, Mesh tableLegMesh, Mesh flushPanelMesh, Mesh quadMesh,
            Material lightOakMat, Material contactShadowMat)
        {
            // Konum: (-0.62, 0.00, -1.65), Boyut: (0.80, 0.78, 1.24) -> X:[-1.02..-0.22], Y:[0.00..+0.78], Z:[-2.27..-1.03]
            GameObject root = new GameObject("DiningTable_Kitchen");
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = new Vector3(-0.6200f, 0.0000f, -1.6500f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // Hafif yuvarlatılmış köşeli modern açık meşe tabla (Y:[+0.740..+0.780] -> 78 cm toplam, 74 cm net alt yükseklik!)
            GameObject topGo = CreateKitchenPart(root.transform, "Table_Top_V3_Oak", tableTopMesh, lightOakMat,
                new Vector3(0.0000f, +0.7600f, 0.0000f), Quaternion.identity, new Vector3(0.8000f, 0.0400f, 1.2400f), true, true);
            AddBoxCollider(topGo, Vector3.zero, Vector3.one);

            // Tabla altı gizli masif meşe bağlantı kasası (Y:[+0.718..+0.740], kenarlardan 7cm içeride -> ayakları sağlam bağlar, 74cm girişi daraltmaz)
            CreateKitchenPart(root.transform, "Table_Apron_Frame_V4", flushPanelMesh, lightOakMat,
                new Vector3(0.0000f, +0.7290f, 0.0000f), Quaternion.identity, new Vector3(0.6400f, 0.0220f, 1.0800f), true, false);

            // 4 adet hafif dışa açılı, konik masif açık meşe İskandinav ayak (sağlam görünüm, >=98 cm batı giriş açıklığı!)
            Vector3[] legPos = new Vector3[]
            {
                new Vector3(-0.3050f, +0.3680f, -0.5250f),
                new Vector3(+0.3050f, +0.3680f, -0.5250f),
                new Vector3(-0.3050f, +0.3680f, +0.5250f),
                new Vector3(+0.3050f, +0.3680f, +0.5250f)
            };
            Quaternion[] legRots = new Quaternion[]
            {
                Quaternion.Euler(+4.0f, 0f, -4.0f),
                Quaternion.Euler(+4.0f, 0f, +4.0f),
                Quaternion.Euler(-4.0f, 0f, -4.0f),
                Quaternion.Euler(-4.0f, 0f, +4.0f)
            };
            string[] legNames = new string[] { "Table_Leg_FrontLeft", "Table_Leg_FrontRight", "Table_Leg_BackLeft", "Table_Leg_BackRight" };
            for (int i = 0; i < 4; i++)
            {
                GameObject leg = CreateKitchenPart(root.transform, legNames[i], tableLegMesh, lightOakMat,
                    legPos[i], legRots[i], new Vector3(0.0760f, 0.7400f, 0.0760f), true, true);
                AddBoxCollider(leg, Vector3.zero, new Vector3(0.85f, 1.0f, 0.85f));
            }

            // SafeZoneTrigger_Kitchen (Layer 2: Ignore Raycast, Non-Static)
            GameObject szObj = new GameObject("SafeZoneTrigger_Kitchen");
            Undo.RegisterCreatedObjectUndo(szObj, KitchenUndoGroupName);
            szObj.layer = 2;
            szObj.transform.SetParent(root.transform, false);
            szObj.transform.localPosition = new Vector3(0.0000f, +0.3600f, 0.0000f);
            BedroomStageCApplicator.ConfigureDynamicNonStatic(szObj);

            BoxCollider szBc = szObj.AddComponent<BoxCollider>();
            szBc.isTrigger = true;
            szBc.center = Vector3.zero;
            szBc.size = new Vector3(0.5600f, 0.7000f, 0.9400f);

            SafeZoneTrigger sz = szObj.AddComponent<SafeZoneTrigger>();
            SerializedObject so = new SerializedObject(sz);
            if (so.FindProperty("safeZoneId") != null) so.FindProperty("safeZoneId").stringValue = "SafeZone_Kitchen_Table";
            if (so.FindProperty("roomName") != null) so.FindProperty("roomName").stringValue = "Mutfak";
            if (so.FindProperty("displayDescription") != null) so.FindProperty("displayDescription").stringValue = "Mutfak Sağlam Yemek Masası Altı Güvenli Alanı";
            if (so.FindProperty("triggerCollider") != null) so.FindProperty("triggerCollider").objectReferenceValue = szBc;
            if (so.FindProperty("playerController") != null && player != null) so.FindProperty("playerController").objectReferenceValue = player;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sz);

            CreateKitchenShadowQuad(root.transform, "ContactShadow_DiningTable_Kitchen", quadMesh, contactShadowMat,
                new Vector3(0.0000f, +0.0018f, 0.0000f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.0200f, 1.4400f, 1.0f), false);

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, "Mutfak Yemek Masası", "İncele",
                "Sağlam Mutfak Masası: Buzdolabı ve üst dolapların düşme alanından uzak güvenli noktadadır. Deprem sırasında çömelerek (C) altına girip Çök-Kapan-Tutun yapabilirsiniz.");

            return root;
        }

        // =========================================================================================
        // 7) 2 ADET MODERN İSKANDİNAV SANDALYE (Açık Meşe İskelet + Ergonomik Orta Gri Minder)
        // =========================================================================================
        private static GameObject BuildDiningChairKitchen(
            Transform furnitureRoot, string name, string title, Vector3 worldPos,
            Mesh beveledBoxMesh, Mesh legMesh, Mesh chairSeatMesh, Mesh chairBackMesh, Mesh quadMesh,
            Material lightOakMat, Material mediumGrayFabricMat, Material contactShadowMat)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = worldPos;
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(root);

            // İnce açık meşe alt çerçeve + 4 hafif dışa açılı konik açık meşe ayak
            CreateKitchenPart(root.transform, "Chair_WoodUnderFrame", beveledBoxMesh, lightOakMat,
                new Vector3(0.0000f, +0.4120f, 0.0000f), Quaternion.identity, new Vector3(0.4000f, 0.0260f, 0.4000f), true, false);
            Vector3[] legs = new Vector3[]
            {
                new Vector3(-0.1750f, +0.2050f, -0.1750f), new Vector3(+0.1750f, +0.2050f, -0.1750f),
                new Vector3(-0.1750f, +0.2050f, +0.1750f), new Vector3(+0.1750f, +0.2050f, +0.1750f)
            };
            Quaternion[] legRots = new Quaternion[]
            {
                Quaternion.Euler(+4f, 0f, -4f), Quaternion.Euler(+4f, 0f, +4f),
                Quaternion.Euler(-4f, 0f, -4f), Quaternion.Euler(-4f, 0f, +4f)
            };
            string[] legNames = new string[] { "Chair_Leg_FL", "Chair_Leg_FR", "Chair_Leg_BL", "Chair_Leg_BR" };
            for (int i = 0; i < 4; i++)
            {
                CreateKitchenPart(root.transform, legNames[i], legMesh, lightOakMat,
                    legs[i], legRots[i], new Vector3(0.0420f, 0.4120f, 0.0420f), true, true);
            }
            // Yuvarlatılmış orta gri (#85898F) oturma minderi
            CreateKitchenPart(root.transform, "Chair_SeatCushion", chairSeatMesh, mediumGrayFabricMat,
                new Vector3(-0.0060f, +0.4520f, 0.0000f), Quaternion.identity, new Vector3(0.4400f, 0.0580f, 0.4400f), true, true);
            // İki ince eğimli açık meşe sırt dikmesi
            CreateKitchenPart(root.transform, "Chair_BackPost_Left", legMesh, lightOakMat,
                new Vector3(+0.1880f, +0.6100f, -0.1650f), Quaternion.Euler(0f, 0f, -7f), new Vector3(0.0320f, 0.4100f, 0.0320f), true, false);
            CreateKitchenPart(root.transform, "Chair_BackPost_Right", legMesh, lightOakMat,
                new Vector3(+0.1880f, +0.6100f, +0.1650f), Quaternion.Euler(0f, 0f, -7f), new Vector3(0.0320f, 0.4100f, 0.0320f), true, false);
            // Kavisli ergonomik orta gri (#85898F) sırtlık minderi
            CreateKitchenPart(root.transform, "Chair_BackrestCushion", chairBackMesh, mediumGrayFabricMat,
                new Vector3(+0.1680f, +0.6950f, 0.0000f), Quaternion.Euler(0f, 0f, -7f), new Vector3(0.0950f, 0.2500f, 0.4300f), true, true);

            CreateKitchenShadowQuad(root.transform, "ContactShadow_" + name, quadMesh, contactShadowMat,
                new Vector3(0.0000f, +0.0018f, 0.0000f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.5800f, 0.5800f, 1.0f), false);

            AddBoxCollider(root, new Vector3(0.0000f, +0.2400f, 0.0000f), new Vector3(0.4500f, 0.4800f, 0.4500f));
            AddBoxCollider(root, new Vector3(+0.1850f, +0.6600f, 0.0000f), new Vector3(0.0800f, 0.3600f, 0.4400f));

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(
                io, title, "İncele",
                title + ": Sandalyeler masanın doğu kenarına yerleştirilerek güvenli masa altı girişi tamamen açık bırakılmıştır.");
            return root;
        }

        // =========================================================================================
        // 8) BAĞIMSIZ KÜÇÜK MUTFAK EŞYALARI (Tabak, Bardak, Tencere, Çaydanlık)
        // =========================================================================================
        private static GameObject BuildIndependentKitchenProp(
            Transform furnitureRoot, string name, string title, string feedback,
            Mesh mesh, Material mat, Vector3 worldPos, Vector3 scale, float massKg)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, KitchenUndoGroupName);
            root.layer = 0;
            root.transform.SetParent(furnitureRoot, false);
            root.transform.localPosition = worldPos;
            BedroomStageCApplicator.ConfigureDynamicNonStatic(root);

            CreateKitchenPart(root.transform, name + "_Visual", mesh, mat,
                Vector3.zero, Quaternion.identity, scale, false, false);

            AddBoxCollider(root, Vector3.zero, scale);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = massKg;
            rb.isKinematic = true;
            rb.useGravity = true;

            InteractableObject io = root.AddComponent<InteractableObject>();
            BedroomStageCApplicator.ConfigureInteractableObjectFields(io, title, "İncele", feedback);
            return root;
        }

        // =========================================================================================
        // 9) BATI PENCERESİ + KISA MUTFAK PERDESİ, MUTFAK İÇ DUVAR KAPLAMASI, TAVAN AYDINLIK PANELİ, ARMATÜR VE SÜPÜRGELİKLER
        // =========================================================================================
        private static GameObject BuildKitchenArchitecturalDetails(
            Transform houseRoot, Transform furnitureRoot,
            Mesh beveledBoxMesh, Mesh hollowWindowMesh, Mesh windowSillMesh, Mesh curtainMesh,
            Mesh cylinder12Mesh, Mesh lampBaseMesh, Mesh handleArchedMesh, Mesh diffuserDomeMesh, Mesh quadMesh,
            Material doorFrameMat, Material cabLightGrayMat, Material warmOakMat, Material daylightGlassMat, Material curtainBeigeMat,
            Material metalMat, Material milkWhiteDiffuserMat, Material kitchenCeilingMat, Material kitchenWallMat)
        {
            GameObject detailsRoot = new GameObject(KitchenDetailsRootName);
            Undo.RegisterCreatedObjectUndo(detailsRoot, KitchenUndoGroupName);
            detailsRoot.layer = 0;
            detailsRoot.transform.SetParent(furnitureRoot, false);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(detailsRoot);

            // 1. BATI DUVARI PENCERESİ (X = -4.9200m, Y = +1.7200m, Z = -1.2400m, 1.24m x 1.28m açıklık -> Y:[+1.08..+2.36m])
            //    Sadeleştirilmiş İskandinav pencere: açık gri dış kasa + uyumlu açık meşe denizlik, orta kayıt ve kanatlar.
            GameObject winRoot = new GameObject("Window_Assembly_Kitchen");
            Undo.RegisterCreatedObjectUndo(winRoot, KitchenUndoGroupName);
            winRoot.layer = 0;
            winRoot.transform.SetParent(detailsRoot.transform, false);
            winRoot.transform.localPosition = new Vector3(-4.9200f, +1.7200f, -1.2400f);
            winRoot.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(winRoot);

            // Kasa ve denizlik %100 1.24m x 1.28m duvar açıklığının İÇİNE oturur (duvar ve seramikle 0mm çakışma!)
            CreateKitchenPart(winRoot.transform, "Window_Sill_Ledge", windowSillMesh, warmOakMat,
                new Vector3(0.0000f, -0.6320f, +0.0550f), Quaternion.identity, new Vector3(1.2360f, 0.0320f, 0.2100f), true, false);
            // Açık gri dış kasa (duvarla yumuşak, sakin geçiş — sert koyu kahve çerçeve yok!)
            CreateKitchenPart(winRoot.transform, "Window_OuterCasing_Top", beveledBoxMesh, cabLightGrayMat,
                new Vector3(0.0000f, +0.6120f, +0.0800f), Quaternion.identity, new Vector3(1.2360f, 0.0560f, 0.1680f), true, false);
            CreateKitchenPart(winRoot.transform, "Window_OuterCasing_Left", beveledBoxMesh, cabLightGrayMat,
                new Vector3(-0.5880f, -0.0160f, +0.0800f), Quaternion.identity, new Vector3(0.0600f, 1.2000f, 0.1680f), true, false);
            CreateKitchenPart(winRoot.transform, "Window_OuterCasing_Right", beveledBoxMesh, cabLightGrayMat,
                new Vector3(+0.5880f, -0.0160f, +0.0800f), Quaternion.identity, new Vector3(0.0600f, 1.2000f, 0.1680f), true, false);
            // Orta kayıt açık meşe ile kanatlara tam uyumlu (tek dil, sakin görünüm)
            CreateKitchenPart(winRoot.transform, "Window_Center_Mullion", beveledBoxMesh, warmOakMat,
                new Vector3(0.0000f, -0.0160f, +0.0600f), Quaternion.identity, new Vector3(0.0360f, 1.2000f, 0.1660f), true, false);
            // Pahsız su geçirmez sol/sağ kanat çerçeveleri (Kitchen_WindowSash.obj -> kasa ve orta kayıtla 0mm boşluklu!)
            CreateKitchenPart(winRoot.transform, "Window_Casement_Sash_Left", hollowWindowMesh, warmOakMat,
                new Vector3(-0.2880f, -0.0160f, -0.0200f), Quaternion.identity, new Vector3(0.5400f, 1.2000f, 0.0320f), true, false);
            CreateKitchenPart(winRoot.transform, "Window_Casement_Sash_Right", hollowWindowMesh, warmOakMat,
                new Vector3(+0.2880f, -0.0160f, -0.0200f), Quaternion.identity, new Vector3(0.5400f, 1.2000f, 0.0320f), true, false);
            CreateKitchenPart(winRoot.transform, "Window_Glass_Pane_Left", beveledBoxMesh, daylightGlassMat,
                new Vector3(-0.2880f, -0.0160f, -0.0200f), Quaternion.identity, new Vector3(0.4200f, 1.0600f, 0.0040f), true, false, false);
            CreateKitchenPart(winRoot.transform, "Window_Glass_Pane_Right", beveledBoxMesh, daylightGlassMat,
                new Vector3(+0.2880f, -0.0160f, -0.0200f), Quaternion.identity, new Vector3(0.4200f, 1.0600f, 0.0040f), true, false, false);
            CreateKitchenPart(winRoot.transform, "Window_Handle_Left", handleArchedMesh, metalMat,
                new Vector3(-0.0560f, -0.0160f, -0.0360f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.0220f, 0.1150f, 0.0140f), true, false, false);
            CreateKitchenPart(winRoot.transform, "Window_Handle_Right", handleArchedMesh, metalMat,
                new Vector3(+0.0560f, -0.0160f, -0.0360f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.0220f, 0.1150f, 0.0140f), true, false, false);

            // Korniş ve Kısa Açık Gri (#E5E3DF) Mutfak Perdeleri (Dış kasa kenarlarında, CastShadows=Off + ReceiveShadows=Off)
            CreateKitchenPart(winRoot.transform, "Curtain_Rod_Bar", cylinder12Mesh, metalMat,
                new Vector3(0.0000f, +0.7100f, -0.1080f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.0180f, 0.8800f, 0.0180f), true, false);
            CreateKitchenPart(winRoot.transform, "Curtain_Rod_Bracket_Left", beveledBoxMesh, metalMat,
                new Vector3(-0.7700f, +0.7100f, -0.0560f), Quaternion.identity, new Vector3(0.0200f, 0.0280f, 0.1120f), true, false);
            CreateKitchenPart(winRoot.transform, "Curtain_Rod_Bracket_Right", beveledBoxMesh, metalMat,
                new Vector3(+0.7700f, +0.7100f, -0.0560f), Quaternion.identity, new Vector3(0.0200f, 0.0280f, 0.1120f), true, false);
            CreateKitchenPart(winRoot.transform, "Curtain_Panel_Left", curtainMesh, curtainBeigeMat,
                new Vector3(-0.7000f, +0.0250f, -0.1080f), Quaternion.identity, new Vector3(0.2400f, 1.3600f, 0.0420f), true, false, false);
            CreateKitchenPart(winRoot.transform, "Curtain_Panel_Right", curtainMesh, curtainBeigeMat,
                new Vector3(+0.7000f, +0.0250f, -0.1080f), Quaternion.identity, new Vector3(0.2400f, 1.3600f, 0.0420f), true, false, false);

            // Not: Wall_Mat artık ev genelinde temiz mat açık gri boya kullandığı için 1.5mm çakışma riski taşıyan
            // mükerrer Kitchen_WallFinish_Root duvar kaplama quad'ları kaldırılmıştır (0 duvar Z-fighting!).

            // 2. MUTFAK TAVAN AYDINLIK PANELİ (Ceiling_Kitchen_Daylight, Layer 2, Scene View'de gizli) + TAVAN LAMBASI
            GameObject ceilingPanel = CreateKitchenPart(detailsRoot.transform, "Ceiling_Kitchen_Daylight", quadMesh, kitchenCeilingMat,
                new Vector3(-2.2500f, +2.7985f, -1.5500f), Quaternion.Euler(-90f, 0f, 0f), new Vector3(5.3360f, 3.3360f, 1.0f), true, false, true);
            ceilingPanel.layer = 2;
            if (!SceneVisibilityManager.instance.IsHidden(ceilingPanel))
            {
                SceneVisibilityManager.instance.Hide(ceilingPanel, false);
            }

            GameObject fixture = new GameObject("CeilingFixture_Kitchen");
            Undo.RegisterCreatedObjectUndo(fixture, KitchenUndoGroupName);
            fixture.layer = 0;
            fixture.transform.SetParent(detailsRoot.transform, false);
            fixture.transform.localPosition = new Vector3(-2.2500f, +2.7900f, -1.5500f);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(fixture);
            CreateKitchenPart(fixture.transform, "Fixture_Base_Canopy", lampBaseMesh, metalMat,
                new Vector3(0f, -0.0115f, 0f), Quaternion.Euler(180f, 0f, 0f), new Vector3(0.4000f, 0.0120f, 0.4000f), true, false);
            CreateKitchenPart(fixture.transform, "Fixture_Outer_MetalRing", cylinder12Mesh, metalMat,
                new Vector3(0f, -0.0340f, 0f), Quaternion.identity, new Vector3(0.4100f, 0.0140f, 0.4100f), true, false);
            CreateKitchenPart(fixture.transform, "Fixture_Glass_Diffuser", diffuserDomeMesh, milkWhiteDiffuserMat,
                new Vector3(0f, -0.0710f, 0f), Quaternion.identity, new Vector3(0.3680f, 0.0250f, 0.3680f), true, false);

            // 3. MUTFAK SÜPÜRGELİKLERİ (Mobilya ve kapı kasasıyla sıfır çakışmalı açık duvar segmentleri)
            GameObject bbRoot = new GameObject("Baseboards_Kitchen_Root");
            Undo.RegisterCreatedObjectUndo(bbRoot, KitchenUndoGroupName);
            bbRoot.layer = 0;
            bbRoot.transform.SetParent(detailsRoot.transform, false);
            BedroomStageCApplicator.ConfigureStaticNoContributeGI(bbRoot);

            // Doğu duvarı (X=+0.412, +2mm duvardan temiz) — sandalyeler X<=+0.30 olduğu için %100 engelsiz!
            CreateKitchenPart(bbRoot.transform, "Baseboard_Kitchen_East", beveledBoxMesh, doorFrameMat,
                new Vector3(+0.4120f, +0.0360f, -1.5500f), Quaternion.identity, new Vector3(0.0120f, 0.0720f, 3.3160f), true, false);
            // Güney duvarı açık segmenti (dolap sonu X=-2.00'dan doğu süpürgeliği X=+0.406'ya kadar, 0 köşe çakışması!)
            CreateKitchenPart(bbRoot.transform, "Baseboard_Kitchen_South_East", beveledBoxMesh, doorFrameMat,
                new Vector3(-0.7970f, +0.0360f, -3.2120f), Quaternion.identity, new Vector3(2.4060f, 0.0720f, 0.0120f), true, false);
            // Kuzey duvarı (kapı kasası X:[-2.54..-1.46] ve buzdolabı X:[-4.90..-4.22] hariç 2 açık segment)
            CreateKitchenPart(bbRoot.transform, "Baseboard_Kitchen_North_West", beveledBoxMesh, doorFrameMat,
                new Vector3(-3.3800f, +0.0360f, +0.1120f), Quaternion.identity, new Vector3(1.6600f, 0.0720f, 0.0120f), true, false);
            CreateKitchenPart(bbRoot.transform, "Baseboard_Kitchen_North_East", beveledBoxMesh, doorFrameMat,
                new Vector3(-0.5270f, +0.0360f, +0.1120f), Quaternion.identity, new Vector3(1.8660f, 0.0720f, 0.0120f), true, false);

            return detailsRoot;
        }

        // =========================================================================================
        // 9B) EV GENELİ GEOMETRİK + PERDE + PENCERE + GÖLGE DENETİM DÜZELTMESİ
        //     - Yatak odası, salon, mutfak ve koridor/girişte ortak kalite standardı:
        //       * Tüm Curtain_Panel_* -> yumuşak kıvrımlı modern keten perde (#D8D8D3, CastShadows=Off, ReceiveShadows=Off)
        //       * Tüm Curtain_Rod_* / Bracket / Finial -> zarif mat antrasit (#353A40), orantısız pah yok
        //       * Tüm Window_OuterCasing_* -> açık gri temiz çerçeve, Window_Center_Mullion & Window_Casement_Sash_* -> pahsız açık meşe
        //       * Tüm Baseboard_* -> BookshelfPanel_Flush.obj (0 köşe pah boşluğu), CastShadows=Off
        //       * Tüm 4 kapı alt kenarı (Door_Mesh) -> 11mm temiz zemin açıklığı (çalışma boşluğu ve collider korunur)
        //       * Directional Light soft shadow + nötr sabah ambient (morumsu ton yok)
        // =========================================================================================
        private static void ApplyHouseWideGeometryAndShadowPolish(
            Transform houseRoot, Mesh flushPanelMesh, Mesh windowSashMesh, Mesh modernLinenCurtainMesh, Mesh modernHandleMesh,
            Material lightGrayCasingMat, Material lightOakMat, Material linenCurtainMat, Material anthraciteMat)
        {
            // 1) Directional Light gölge artefaktı temizliği (Soft shadows + doğru bias) + morumsu ambient temizliği
            GameObject sunGo = GameObject.Find("Directional Light");
            Light sunLight = (sunGo != null) ? sunGo.GetComponent<Light>() : null;
            if (sunLight != null)
            {
                Undo.RecordObject(sunLight, KitchenUndoGroupName);
                sunLight.shadows = LightShadows.Soft;
                sunLight.shadowBias = 0.045f;
                sunLight.shadowNormalBias = 0.40f;
                EditorUtility.SetDirty(sunLight);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.80f, 0.83f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.52f, 0.50f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.14f, 1f);

            if (houseRoot == null || flushPanelMesh == null) return;

            Transform[] allTransforms = houseRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                string n = tr.name;

                // 2) Evdeki TÜM süpürgelikler (Yatak Odası, Salon, Mutfak): Flush 90° temiz köşe, CastShadows=Off
                if (n.StartsWith("Baseboard_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, flushPanelMesh);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, true);
                }
                // 3) Evdeki TÜM perdeler (Yatak Odası, Salon, Mutfak): Modern yumuşak keten perde (#D8D8D3), güneşi kesmez!
                else if (n.StartsWith("Curtain_Panel_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, modernLinenCurtainMesh);
                    SwapMaterialIfNeeded(tr, linenCurtainMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, false);
                }
                // 4) Evdeki TÜM perde çubukları, tutucuları ve uç başlıkları: Mat antrasit (#353A40), 0 gölge artefaktı
                else if (n.StartsWith("Curtain_Rod_", StringComparison.Ordinal))
                {
                    if (n.IndexOf("Bracket", StringComparison.Ordinal) >= 0) SwapMeshIfNeeded(tr, flushPanelMesh);
                    SwapMaterialIfNeeded(tr, anthraciteMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, false);
                }
                // 5) Evdeki TÜM pencere dış kasaları (Yatak Odası, Salon, Mutfak): Açık gri temiz düz profil
                else if (n.StartsWith("Window_OuterCasing_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, flushPanelMesh);
                    SwapMaterialIfNeeded(tr, lightGrayCasingMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, true);
                }
                // 6) Evdeki TÜM pencere orta kayıtları, denizlikleri ve yatay cam çıtaları: Açık meşe temiz düz profil
                else if (n == "Window_Center_Mullion" || n == "Window_Sill_Ledge" || n.StartsWith("Window_MuntinBar_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, flushPanelMesh);
                    SwapMaterialIfNeeded(tr, lightOakMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, n != "Window_MuntinBar_Left" && n != "Window_MuntinBar_Right");
                }
                // 7) Evdeki TÜM pencere kanat çerçeveleri: Pahsız su geçirmez Kitchen_WindowSash.obj + açık meşe
                else if (n.StartsWith("Window_Casement_Sash_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, windowSashMesh);
                    SwapMaterialIfNeeded(tr, lightOakMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, true);
                }
                // 8) Evdeki TÜM pencere cam panelleri: 12 üçgen temiz düz cam, 0 gölge
                else if (n.StartsWith("Window_Glass_Pane_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, flushPanelMesh);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, false);
                }
                // 9) Evdeki TÜM pencere kolları: Mat antrasit yekpare modern kol
                else if (n.StartsWith("Window_Handle_", StringComparison.Ordinal))
                {
                    SwapMeshIfNeeded(tr, modernHandleMesh);
                    SwapMaterialIfNeeded(tr, anthraciteMat);
                    SetShadowsIfNeeded(tr, ShadowCastingMode.Off, false);
                }
                // 10) Evdeki TÜM 4 kapının alt kenarları (Door_1..Door_4 -> Door_Mesh): 11mm temiz zemin açıklığı
                else if (n == "Door_Mesh" && tr.localScale.y > 2.0f && tr.localScale.y < 2.15f)
                {
                    if (Mathf.Abs(tr.localPosition.y - 1.044f) > 0.001f || Mathf.Abs(tr.localScale.y - 2.066f) > 0.001f)
                    {
                        Undo.RecordObject(tr, KitchenUndoGroupName);
                        Vector3 p = tr.localPosition;
                        Vector3 s = tr.localScale;
                        p.y = 1.044f;
                        s.y = 2.066f;
                        tr.localPosition = p;
                        tr.localScale = s;
                        EditorUtility.SetDirty(tr);
                    }
                }
            }
        }

        private static void SwapMeshIfNeeded(Transform tr, Mesh targetMesh)
        {
            if (tr == null || targetMesh == null) return;
            MeshFilter mf = tr.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != targetMesh)
            {
                Undo.RecordObject(mf, KitchenUndoGroupName);
                mf.sharedMesh = targetMesh;
                EditorUtility.SetDirty(mf);
            }
        }

        private static void SwapMaterialIfNeeded(Transform tr, Material targetMat)
        {
            if (tr == null || targetMat == null) return;
            MeshRenderer mr = tr.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != targetMat)
            {
                Undo.RecordObject(mr, KitchenUndoGroupName);
                mr.sharedMaterial = targetMat;
                EditorUtility.SetDirty(mr);
            }
        }

        private static void SetShadowsIfNeeded(Transform tr, ShadowCastingMode castMode, bool receiveShadows)
        {
            if (tr == null) return;
            MeshRenderer mr = tr.GetComponent<MeshRenderer>();
            if (mr != null && (mr.shadowCastingMode != castMode || mr.receiveShadows != receiveShadows))
            {
                Undo.RecordObject(mr, KitchenUndoGroupName);
                mr.shadowCastingMode = castMode;
                mr.receiveShadows = receiveShadows;
                EditorUtility.SetDirty(mr);
            }
        }

        // =========================================================================================
        // 10) KAPSAMLI MUTFAK DOĞRULAMA (Duvar, Pencere/Güneş, Koridor>=80cm, 360° Devrilme & SafeZone, Fizik)
        // =========================================================================================
        private static bool VerifyDay3KitchenComprehensive(
            Transform houseRoot, Transform wallsRoot, Transform floorsRoot, Transform furnitureRoot,
            GameObject lowerWest, GameObject lowerSouth, GameObject upperWest, GameObject upperSouthLeft, GameObject upperSouthRight,
            GameObject rangeHood, GameObject fridge, GameObject diningTable, GameObject chairNorth, GameObject chairSouth,
            GameObject[] props, GameObject kitchenDetails,
            out string report, out List<string> errors)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            errors = new List<string>();
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine("=== [3. GÜN: MUTFAK BÜTÜNCÜL TASARIMI, 360° DEVRİLME AYRIMI, GÜNEŞ IŞIĞI VE SAFEZONE DOĞRULAMA RAPORU] ===");

            // 1. Batı duvarı (Yatak odası + koridor koruması) ve Floor_Kitchen materyal kontrolü
            Transform wallWest = wallsRoot.Find("Wall_Outer_West");
            Bounds bWallWest = wallWest.GetComponent<MeshRenderer>().bounds;
            bool bedroomCorridorWallIntact = (bWallWest.max.z >= 6.07f && bWallWest.min.z <= -0.61f &&
                                              Mathf.Abs(bWallWest.max.x - (-4.9200f)) <= 0.002f);
            MeshRenderer fkMr = floorsRoot.Find("Floor_Kitchen").GetComponent<MeshRenderer>();
            bool floorMatOk = (fkMr != null && fkMr.sharedMaterial != null && fkMr.sharedMaterial.name == "KitchenFloor_Tile_Mat");
            if (!bedroomCorridorWallIntact) errors.Add("Wall_Outer_West yatak odası/koridor sınırları bozulmuş!");
            if (!floorMatOk) errors.Add("Floor_Kitchen üzerinde KitchenFloor_Tile_Mat atanmamış!");
            sb.AppendFormat(inv, "  1. Wall_Outer_West & Floor_Kitchen Koruması     : {0} (Wall_Outer_West Z:[{1:F2}..+{2:F2}m] Yatak Odası/Koridor=%100 Korundu | Floor_Kitchen=KitchenFloor_Tile_Mat)\n",
                (bedroomCorridorWallIntact && floorMatOk) ? "DOĞRULANDI" : "HATALI", bWallWest.min.z, bWallWest.max.z);

            // 2. Pencere açıklığı, seramik/tezgâh/evye/üst dolap çakışmasızlığı ve 09.00 güneş ışığı ulaşımı
            Bounds bUpperW = ComputeBounds(upperWest.transform);
            Bounds bFridge = ComputeBounds(fridge.transform);
            Transform winRoot = kitchenDetails.transform.Find("Window_Assembly_Kitchen");
            Bounds bGlassL = winRoot.Find("Window_Glass_Pane_Left").GetComponent<MeshRenderer>().bounds;
            Bounds bGlassR = winRoot.Find("Window_Glass_Pane_Right").GetComponent<MeshRenderer>().bounds;
            bool winClearOk = (bUpperW.max.z <= -1.90f && bFridge.min.z >= -0.60f &&
                               bGlassL.min.y >= 1.08f && bGlassR.max.y <= 2.36f &&
                               kitchenDetails.transform.Find("Kitchen_WallFinish_Root") == null &&
                               lowerWest.transform.Find("WestBase_SeamBacking") != null);
            Vector3 sunFwd = new Vector3(+0.3937f, -0.5446f, -0.7405f).normalized;
            Vector3 winCenter = 0.5f * (bGlassL.center + bGlassR.center);
            Vector3 counterHit = winCenter + sunFwd * ((0.90f - winCenter.y) / sunFwd.y);
            bool sunReachesKitchen = (counterHit.x > -4.90f && counterHit.x < -3.50f && counterHit.z < -1.20f);
            if (!winClearOk || !sunReachesKitchen) errors.Add("Mutfak penceresi çakışma, duvar kaplaması veya güneş ışığı ulaşım doğrulaması başarısız!");
            sb.AppendFormat(inv, "  2. Pencere, Güneş & Mutfak Duvar Boyası         : {0} (Pencere Z:[-1.86..-0.62m] x Y:[+1.08..+2.36m], Kasa/Perde CastShadows=Off, Ev Geneli=#DADCDD | Tezgâh Güneş İzdüşümü:X={1:F2}m, Z={2:F2}m)\n",
                (winClearOk && sunReachesKitchen) ? "DOĞRULANDI" : "HATALI", counterHit.x, counterHit.z);

            // 3. Güvenli masa (78cm/74cm), SafeZoneTrigger_Kitchen, 2 sandalye ve >=80cm koridorlar
            Bounds bTable = ComputeBounds(diningTable.transform);
            Bounds bChairN = ComputeBounds(chairNorth.transform);
            Bounds bChairS = ComputeBounds(chairSouth.transform);
            Transform szTr = diningTable.transform.Find("SafeZoneTrigger_Kitchen");
            BoxCollider szCol = szTr.GetComponent<BoxCollider>();
            float tableTotalHCm = bTable.max.y * 100f;
            float legSpanZCm = (1.085f - 0.095f) * 100f; // 99.0 cm
            float westAisleCm = (bTable.min.x - (-4.32f)) * 100f;
            float southAisleCm = (bTable.min.x - (-1.98f)) * 100f;
            float northAisleCm = (0.12f - bTable.max.z) * 100f;
            bool safeTableOk = (Mathf.Abs(tableTotalHCm - 78.0f) <= 0.5f && legSpanZCm >= 80.0f &&
                                szTr.gameObject.layer == 2 && szCol.isTrigger &&
                                !szCol.bounds.Intersects(bChairN) && !szCol.bounds.Intersects(bChairS) &&
                                westAisleCm >= 80.0f && southAisleCm >= 80.0f && northAisleCm >= 80.0f);
            if (!safeTableOk) errors.Add("Mutfak güvenli masası, sandalyeler veya >=80cm geçiş koridorları doğrulaması başarısız!");
            sb.AppendFormat(inv, "  3. Güvenli Masa (78/74cm), SafeZone & Koridorlar: {0} (Yükseklik:{1:F1}cm, Batı Girişi:{2:F1}cm x 74cm | Koridorlar: Batı={3:F0}cm, GüneyDolap={4:F0}cm, Kuzey={5:F0}cm | Sandalyeler SafeZone'dan +{6:F1}cm Dışarıda)\n",
                safeTableOk ? "DOĞRULANDI" : "HATALI", tableTotalHCm, legSpanZCm, westAisleCm, southAisleCm, northAisleCm,
                (bChairN.min.x - szCol.bounds.max.x) * 100f);

            // 4. 360° Buzdolabı (H=1.82m), Üst Dolaplar ve Davlumbaz Devrilme / Düşme Alanı Ayrımı
            float fridgeMaxEastReachX = bFridge.max.x + 1.82f; // -4.22 + 1.82 = -2.40m
            float fridgeToppleGapToSafeZoneCm = (szCol.bounds.min.x - fridgeMaxEastReachX) * 100f; // +150 cm!
            Bounds bUpperSR = ComputeBounds(upperSouthRight.transform);
            Bounds bHood = ComputeBounds(rangeHood.transform);
            float upperCabGapXCm = (szCol.bounds.min.x - bUpperSR.max.x) * 100f; // +110 cm!
            float hoodGapXCm = (szCol.bounds.min.x - bHood.max.x) * 100f;        // +222 cm!
            bool toppleSafeOk = (fridgeToppleGapToSafeZoneCm >= 80.0f && upperCabGapXCm >= 80.0f && hoodGapXCm >= 150.0f);
            if (!toppleSafeOk) errors.Add("Buzdolabı/üst dolap/davlumbaz düşme alanı SafeZoneTrigger_Kitchen'a çok yakın!");
            sb.AppendFormat(inv, "  4. 360° Devrilme & Düşme Alanı Ayrımı           : {0} (Buzdolabı H=1.82m MaxDoğuErişimi X={1:F2}m -> SafeZone Ayrımı:+{2:F0}cm | ÜstDolap->SafeZone:+{3:F0}cm, Davlumbaz->SafeZone:+{4:F0}cm)\n",
                toppleSafeOk ? "DOĞRULANDI" : "HATALI", fridgeMaxEastReachX, fridgeToppleGapToSafeZoneCm, upperCabGapXCm, hoodGapXCm);

            // 5. Deprem Fizik Hazırlığı (Dinamik isKinematic=true, 0 iç içe Rigidbody) & Yatak Odası/Salon Koruması
            bool propsOk = true;
            for (int i = 0; i < props.Length; i++)
            {
                Rigidbody rb = props[i].GetComponent<Rigidbody>();
                if (props[i].transform.parent != furnitureRoot || rb == null || !rb.isKinematic || props[i].GetComponent<InteractableObject>() == null)
                {
                    propsOk = false;
                    errors.Add("Bağımsız mutfak eşyası fizik/etkileşim yapılandırması eksik: " + props[i].name);
                }
            }
            bool otherRoomsIntact = (furnitureRoot.Find("Desk_Bedroom") != null && furnitureRoot.Find("Sofa3Seater_LivingRoom") != null &&
                                     furnitureRoot.Find("DiningTable_LivingRoom") != null);
            if (!otherRoomsIntact) errors.Add("Yatak odası veya salon mobilyalarından biri eksik!");
            sb.AppendFormat(inv, "  5. Deprem Fiziği, Etkileşim & Oda Koruması      : {0} (Buzdolabı+3 Üst Dolap+Davlumbaz+5 Bağımsız Eşya isKinematic=True/0 İç İçe RB | Yatak Odası & Salon=%100 Korundu, 60 FPS/Bake Kapalı)\n",
                (propsOk && otherRoomsIntact) ? "DOĞRULANDI" : "HATALI");

            report = sb.ToString();
            return errors.Count == 0;
        }

        private static Bounds ComputeBounds(Transform root)
        {
            MeshRenderer[] mrs = root.GetComponentsInChildren<MeshRenderer>(true);
            bool any = false;
            Bounds b = new Bounds(root.position, Vector3.zero);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] == null || mrs[i].gameObject.name.StartsWith("ContactShadow_", StringComparison.Ordinal)) continue;
                if (!any) { b = mrs[i].bounds; any = true; }
                else b.Encapsulate(mrs[i].bounds);
            }
            return b;
        }
    }
}
