using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using DepremSimulasyonu.Earthquake;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// 4. Gün: Ana çıkış kapısı dışındaki alanı zemin kat taş terası, bahçe yürüyüş yolu,
    /// doğal çim alan, organik dallı ağaçlar (3 form), yumuşak normalli çalılar/saksı bitkileri ve
    /// modern apartmanlardan oluşan 09:00 sabah dış mekânına dönüştürür.
    /// Performans: En fazla 512x512 dokular, ortak materyaller, birleştirilmiş düşük poligonlu mesh'ler, yeni Light yok.
    /// </summary>
    public static class Day4ExteriorEnvironmentBuilder
    {
        private const string TexturesFolder = "Assets/Textures/Exterior";
        private const string MaterialsFolder = "Assets/Materials/Exterior";
        private const string MeshesFolder = "Assets/Meshes/Exterior";

        private struct BranchSpec
        {
            public Vector3 Start;
            public Vector3 Mid;
            public Vector3 End;
            public float StartRadius;
            public float EndRadius;
        }

        private struct PuffSpec
        {
            public Vector3 Center;
            public Vector3 Radii;
            public int ToneIndex; // 0 = koyu iç, 1 = orta, 2 = açık güneş alan üst
            public float Seed;
        }

        public static void BuildResidentialExterior(GameObject evacRoot, Vector3 doorThreshold)
        {
            if (evacRoot == null)
            {
                return;
            }

            // İdempotent kurulum: önceki dış mekân alt nesnelerini temizle (tekrarlı çalıştırmada çoğalma olmaz)
            for (int i = evacRoot.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = evacRoot.transform.GetChild(i);
                if (child != null)
                {
                    Undo.DestroyObjectImmediate(child.gameObject);
                }
            }

            evacRoot.transform.position = Vector3.zero;
            evacRoot.transform.rotation = Quaternion.identity;

            // Paylaşılan 512x512 dokular ve ortak materyaller (V2 bitki dokuları eski önbellekten bağımsızdır)
            EnsureFolderHierarchy();
            Texture2D texStone = GetOrCreateStonePaverTexture();
            Texture2D texLawn = GetOrCreateGardenLawnTexture();
            Texture2D texFacade = GetOrCreateBuildingFacadeTexture();
            Texture2D texAsphalt = GetOrCreateAsphaltTexture();
            Texture2D texBarkV2 = GetOrCreateTreeBarkTextureV2();
            Texture2D texFoliageV2 = GetOrCreateBotanicalFoliageTextureV2();

            Material matStone = GetOrCreateMaterial("Exterior_StonePaver_Mat", new Color32(228, 230, 232, 255), 0.10f, 0f, texStone, new Vector2(2.2f, 2.2f));
            Material matWalkway = GetOrCreateMaterial("Exterior_WalkwayStone_Mat", new Color32(218, 221, 224, 255), 0.10f, 0f, texStone, new Vector2(1.4f, 6.5f));
            Material matCurb = GetOrCreateMaterial("Exterior_ConcreteCurb_Mat", new Color32(198, 202, 206, 255), 0.08f, 0f, null, Vector2.one);
            Material matLawn = GetOrCreateMaterial("Exterior_GardenLawn_Mat", new Color32(230, 236, 224, 255), 0.04f, 0f, texLawn, new Vector2(18f, 18f));
            Material matAsphalt = GetOrCreateMaterial("Exterior_RoadAsphalt_Mat", new Color32(210, 212, 216, 255), 0.08f, 0f, texAsphalt, new Vector2(12f, 3f));
            Material matAnthracite = GetOrCreateMaterial("Exterior_AnthraciteMetal_Mat", new Color32(53, 58, 64, 255), 0.24f, 0.15f, null, Vector2.one);
            Material matOffFixtureGlass = GetOrCreateMaterial("Exterior_OffLampGlass_Mat", new Color32(168, 174, 178, 255), 0.18f, 0f, null, Vector2.one);
            Material matPlanter = GetOrCreateMaterial("Exterior_PlanterConcrete_Mat", new Color32(204, 207, 210, 255), 0.09f, 0f, null, Vector2.one);
            Material matSoil = GetOrCreateMaterial("Exterior_Soil_Mat", new Color32(76, 65, 54, 255), 0.03f, 0f, null, Vector2.one);
            Material matWallPlaster = GetOrCreateMaterial("Exterior_GardenWall_Mat", new Color32(220, 222, 224, 255), 0.07f, 0f, null, Vector2.one);
            Material matBldgLight = GetOrCreateMaterial("Exterior_ApartmentLight_Mat", new Color32(236, 238, 240, 255), 0.10f, 0f, texFacade, new Vector2(3f, 4f));
            Material matBldgWarm = GetOrCreateMaterial("Exterior_ApartmentWarm_Mat", new Color32(226, 222, 214, 255), 0.09f, 0f, texFacade, new Vector2(4f, 5f));
            Material matBldgCool = GetOrCreateMaterial("Exterior_ApartmentCool_Mat", new Color32(214, 219, 224, 255), 0.10f, 0f, texFacade, new Vector2(3f, 3f));

            // V2 Doğal Kabuk ve 3 Tonlu Yaprak Materyalleri (Açık / Orta / Koyu yeşil geçişi)
            Material matBarkV2 = GetOrCreateMaterial("Exterior_TreeBark_V2_Mat", new Color32(218, 202, 186, 255), 0.05f, 0f, texBarkV2, new Vector2(1.5f, 3.0f));
            Material matStemV2 = GetOrCreateMaterial("Exterior_PlantStem_V2_Mat", new Color32(166, 152, 126, 255), 0.06f, 0f, texBarkV2, new Vector2(1.0f, 1.5f));
            Material matLeafDarkV2 = GetOrCreateMaterial("Exterior_LeafDark_V2_Mat", new Color32(158, 196, 146, 255), 0.05f, 0f, texFoliageV2, new Vector2(2.2f, 2.2f));
            Material matLeafMidV2 = GetOrCreateMaterial("Exterior_LeafMid_V2_Mat", new Color32(194, 226, 174, 255), 0.06f, 0f, texFoliageV2, new Vector2(2.2f, 2.2f));
            Material matLeafLightV2 = GetOrCreateMaterial("Exterior_LeafLight_V2_Mat", new Color32(224, 244, 196, 255), 0.07f, 0f, texFoliageV2, new Vector2(2.0f, 2.0f));
            Material[] leafToneMats = new[] { matLeafDarkV2, matLeafMidV2, matLeafLightV2 };

            // V2 Düşük Poligonlu, Yumuşak Normalli Bitki Mesh Varlıkları
            Mesh planterMesh = GetOrCreateTaperedPlanterMesh();
            Mesh planterStemsMesh = GetOrCreatePlanterStemsMeshV2();
            Mesh planterBladesDarkMesh = GetOrCreatePlanterLeavesMeshV2(false);
            Mesh planterBladesLightMesh = GetOrCreatePlanterLeavesMeshV2(true);
            Mesh shrubDarkMesh = GetOrCreateDenseShrubMeshV2(false);
            Mesh shrubLightMesh = GetOrCreateDenseShrubMeshV2(true);

            // 3 Farklı Ağaç Formu (Her form: 1 dallı gövde mesh + 3 yeşil tonu için birleştirilmiş yaprak tacı mesh)
            Mesh[] treeFormA = GetOrCreateTreeFormAssetsV2(0); // Geniş Park Ağacı
            Mesh[] treeFormB = GetOrCreateTreeFormAssetsV2(1); // Uzun Zarif Süs Ağacı
            Mesh[] treeFormC = GetOrCreateTreeFormAssetsV2(2); // Yayvan Bahçe Ağacı

            float tx = doorThreshold.x; // ~ +2.75
            float tz = doorThreshold.z; // ~ -3.312

            // =========================================================================
            // 1. GÖRÜNMEZ TAHLİYE TETİKLEYİCİSİ (Bina dışındaki açık alana çıkışta tamamlanır)
            // =========================================================================
            GameObject triggerObj = new GameObject("Evacuation_ExitTrigger");
            Undo.RegisterCreatedObjectUndo(triggerObj, "Create Evacuation_ExitTrigger");
            triggerObj.transform.SetParent(evacRoot.transform, false);
            triggerObj.layer = 2; // Ignore Raycast
            triggerObj.transform.position = new Vector3(tx, 1.05f, tz - 2.20f);
            triggerObj.transform.rotation = Quaternion.identity;

            BoxCollider trigCol = triggerObj.AddComponent<BoxCollider>();
            trigCol.isTrigger = true;
            trigCol.size = new Vector3(3.60f, 2.20f, 3.20f);
            trigCol.center = Vector3.zero;
            triggerObj.AddComponent<EvacuationExitTrigger>();

            // =========================================================================
            // 2. ZEMİN KAT DOĞAL BAHÇE, TAŞ TERAS, YÜRÜYÜŞ YOLU VE SOKAK
            // =========================================================================
            CreateStaticBox(
                evacRoot.transform, "Exterior_GardenLawn",
                new Vector3(tx - 1.0f, -0.14f, tz - 22.0f),
                new Vector3(76.0f, 0.16f, 68.0f),
                matLawn, true, false);

            const float terraceW = 3.70f;
            const float terraceD = 2.75f;
            float terraceCenterZ = tz - (terraceD * 0.5f);
            CreateStaticBox(
                evacRoot.transform, "Exterior_StoneTerrace_Floor",
                new Vector3(tx, -0.045f, terraceCenterZ),
                new Vector3(terraceW, 0.09f, terraceD),
                matStone, true, true);

            CreateStaticBox(evacRoot.transform, "Exterior_TerraceCurb_West", new Vector3(tx - terraceW * 0.5f - 0.06f, -0.03f, terraceCenterZ), new Vector3(0.12f, 0.08f, terraceD + 0.12f), matCurb, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_TerraceCurb_East", new Vector3(tx + terraceW * 0.5f + 0.06f, -0.03f, terraceCenterZ), new Vector3(0.12f, 0.08f, terraceD + 0.12f), matCurb, false, false);

            const float walkW = 1.70f;
            const float walkLen = 12.6f;
            float walkCenterZ = tz - terraceD - (walkLen * 0.5f);
            CreateStaticBox(
                evacRoot.transform, "Exterior_GardenWalkway",
                new Vector3(tx, -0.052f, walkCenterZ),
                new Vector3(walkW, 0.07f, walkLen),
                matWalkway, true, false);

            CreateStaticBox(evacRoot.transform, "Exterior_WalkwayCurb_West", new Vector3(tx - walkW * 0.5f - 0.05f, -0.045f, walkCenterZ), new Vector3(0.10f, 0.08f, walkLen), matCurb, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_WalkwayCurb_East", new Vector3(tx + walkW * 0.5f + 0.05f, -0.045f, walkCenterZ), new Vector3(0.10f, 0.08f, walkLen), matCurb, false, false);

            float sidewalkZ = tz - terraceD - walkLen - 1.1f;
            CreateStaticBox(evacRoot.transform, "Exterior_NeighborhoodSidewalk", new Vector3(tx - 1.0f, -0.045f, sidewalkZ), new Vector3(70.0f, 0.08f, 2.2f), matCurb, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_NeighborhoodRoad", new Vector3(tx - 1.0f, -0.085f, sidewalkZ - 4.6f), new Vector3(72.0f, 0.05f, 7.2f), matAsphalt, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_OppositeSidewalk", new Vector3(tx - 1.0f, -0.045f, sidewalkZ - 9.2f), new Vector3(70.0f, 0.08f, 2.2f), matCurb, false, false);

            // =========================================================================
            // 3. DIŞ CEPHE BÜTÜNLEŞTİRME: SUBASMAN, MODERN SAÇAK, KAPALI APLİK VE YAN KORKULUK
            // =========================================================================
            CreateStaticBox(evacRoot.transform, "Exterior_FacadePlinth_West", new Vector3(-1.45f, 0.16f, tz - 0.04f), new Vector3(7.15f, 0.36f, 0.08f), matCurb, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_FacadePlinth_East", new Vector3(tx + 1.15f, 0.16f, tz - 0.04f), new Vector3(1.25f, 0.36f, 0.08f), matCurb, false, false);

            CreateStaticBox(evacRoot.transform, "Exterior_PorchCanopy", new Vector3(tx, 2.40f, tz - 0.56f), new Vector3(2.10f, 0.07f, 1.08f), matAnthracite, false, true);
            CreateRotatedBox(evacRoot.transform, "Exterior_CanopyRod_West", new Vector3(tx - 0.88f, 2.66f, tz - 0.48f), new Vector3(0.025f, 0.025f, 0.96f), Quaternion.Euler(30f, 0f, 0f), matAnthracite);
            CreateRotatedBox(evacRoot.transform, "Exterior_CanopyRod_East", new Vector3(tx + 0.88f, 2.66f, tz - 0.48f), new Vector3(0.025f, 0.025f, 0.96f), Quaternion.Euler(30f, 0f, 0f), matAnthracite);

            // Gündüz 09:00 için KAPALI, emissive olmayan dış aplik (Light bileşeni yok)
            CreateStaticBox(evacRoot.transform, "Exterior_WallSconce_Body", new Vector3(tx + 0.76f, 1.88f, tz - 0.06f), new Vector3(0.11f, 0.24f, 0.09f), matAnthracite, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_WallSconce_GlassOff", new Vector3(tx + 0.76f, 1.88f, tz - 0.095f), new Vector3(0.08f, 0.16f, 0.03f), matOffFixtureGlass, false, false);

            BuildSideRailing(evacRoot.transform, "Exterior_Railing_West", tx - terraceW * 0.5f + 0.04f, tz - 0.10f, tz - terraceD + 0.08f, matAnthracite);
            BuildSideRailing(evacRoot.transform, "Exterior_Railing_East", tx + terraceW * 0.5f - 0.04f, tz - 0.10f, tz - terraceD + 0.08f, matAnthracite);

            // =========================================================================
            // 4. V2 MODERN SAKSILAR (BELİRGİN GÖVDE + YAPRAK), DOĞAL ÇALILAR VE BAHÇE DUVARI
            // =========================================================================
            BuildNaturalPlanterV2(evacRoot.transform, "Exterior_Planter_WestEntry", new Vector3(tx - 1.38f, 0.00f, tz - 0.52f), 0.96f, 14f, planterMesh, planterStemsMesh, planterBladesDarkMesh, planterBladesLightMesh, matPlanter, matSoil, matStemV2, matLeafMidV2, matLeafLightV2);
            BuildNaturalPlanterV2(evacRoot.transform, "Exterior_Planter_EastEntry", new Vector3(tx + 1.38f, 0.00f, tz - 0.52f), 0.96f, 128f, planterMesh, planterStemsMesh, planterBladesDarkMesh, planterBladesLightMesh, matPlanter, matSoil, matStemV2, matLeafDarkV2, matLeafMidV2);
            BuildNaturalPlanterV2(evacRoot.transform, "Exterior_Planter_WalkWest", new Vector3(tx - 1.34f, -0.05f, tz - 4.20f), 1.04f, 215f, planterMesh, planterStemsMesh, planterBladesDarkMesh, planterBladesLightMesh, matPlanter, matSoil, matStemV2, matLeafMidV2, matLeafLightV2);
            BuildNaturalPlanterV2(evacRoot.transform, "Exterior_Planter_WalkEast", new Vector3(tx + 1.34f, -0.05f, tz - 4.20f), 1.04f, 305f, planterMesh, planterStemsMesh, planterBladesDarkMesh, planterBladesLightMesh, matPlanter, matSoil, matStemV2, matLeafDarkV2, matLeafLightV2);

            float yardWallZ = tz - terraceD - walkLen + 0.25f;
            CreateStaticBox(evacRoot.transform, "Exterior_YardWall_West", new Vector3(tx - 7.8f, 0.42f, yardWallZ), new Vector3(13.2f, 0.95f, 0.24f), matWallPlaster, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_YardWallCap_West", new Vector3(tx - 7.8f, 0.92f, yardWallZ), new Vector3(13.25f, 0.06f, 0.30f), matAnthracite, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_YardWall_East", new Vector3(tx + 7.8f, 0.42f, yardWallZ), new Vector3(13.2f, 0.95f, 0.24f), matWallPlaster, false, false);
            CreateStaticBox(evacRoot.transform, "Exterior_YardWallCap_East", new Vector3(tx + 7.8f, 0.92f, yardWallZ), new Vector3(13.25f, 0.06f, 0.30f), matAnthracite, false, false);

            // Yoğun, organik, yumuşak normalli çalı kümeleri (yürüyüş yolundan uzak)
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_1", new Vector3(tx - 3.6f, -0.06f, tz - 3.8f), new Vector3(1.15f, 1.05f, 1.10f), 22f, shrubDarkMesh, shrubLightMesh, matLeafDarkV2, matLeafMidV2);
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_2", new Vector3(tx - 4.9f, -0.06f, tz - 5.3f), new Vector3(0.95f, 0.90f, 1.02f), 118f, shrubDarkMesh, shrubLightMesh, matLeafMidV2, matLeafLightV2);
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_3", new Vector3(tx + 3.8f, -0.06f, tz - 4.5f), new Vector3(1.12f, 0.98f, 1.06f), 204f, shrubDarkMesh, shrubLightMesh, matLeafDarkV2, matLeafLightV2);
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_4", new Vector3(tx + 5.2f, -0.06f, tz - 6.8f), new Vector3(1.02f, 0.94f, 0.96f), 285f, shrubDarkMesh, shrubLightMesh, matLeafMidV2, matLeafLightV2);
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_5", new Vector3(tx - 2.9f, -0.06f, yardWallZ + 0.78f), new Vector3(0.92f, 0.86f, 0.92f), 64f, shrubDarkMesh, shrubLightMesh, matLeafDarkV2, matLeafMidV2);
            BuildNaturalShrubV2(evacRoot.transform, "Exterior_Shrub_6", new Vector3(tx + 2.9f, -0.06f, yardWallZ + 0.78f), new Vector3(0.96f, 0.90f, 0.94f), 152f, shrubDarkMesh, shrubLightMesh, matLeafMidV2, matLeafLightV2);

            // =========================================================================
            // 5. V2 DOĞAL DALLI AĞAÇLAR (3 FARKLI FORM, ÇEŞİTLİ BOYUT VE DÖNÜŞ AÇILARI)
            // =========================================================================
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_GardenW1", new Vector3(tx - 5.6f, -0.06f, tz - 7.8f), new Vector3(1.02f, 1.06f, 1.00f), 18f, treeFormA, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_GardenW2", new Vector3(tx - 9.4f, -0.06f, tz - 12.2f), new Vector3(1.12f, 1.18f, 1.10f), 142f, treeFormB, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_GardenE1", new Vector3(tx + 6.2f, -0.06f, tz - 8.6f), new Vector3(1.08f, 1.04f, 1.12f), 76f, treeFormC, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_GardenE2", new Vector3(tx + 10.2f, -0.06f, tz - 13.4f), new Vector3(1.18f, 1.24f, 1.15f), 228f, treeFormA, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_StreetW", new Vector3(tx - 12.0f, -0.06f, sidewalkZ - 9.6f), new Vector3(1.26f, 1.32f, 1.24f), 305f, treeFormC, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_StreetC", new Vector3(tx - 2.4f, -0.06f, sidewalkZ - 10.2f), new Vector3(1.10f, 1.16f, 1.08f), 54f, treeFormB, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_StreetE", new Vector3(tx + 9.5f, -0.06f, sidewalkZ - 9.8f), new Vector3(1.22f, 1.26f, 1.20f), 192f, treeFormA, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_FarW", new Vector3(tx - 16.5f, -0.06f, tz - 4.5f), new Vector3(1.16f, 1.22f, 1.14f), 112f, treeFormB, matBarkV2, leafToneMats);
            BuildNaturalTreeV2(evacRoot.transform, "Exterior_Tree_FarE", new Vector3(tx + 14.5f, -0.06f, tz - 5.2f), new Vector3(1.14f, 1.12f, 1.18f), 264f, treeFormC, matBarkV2, leafToneMats);

            // =========================================================================
            // 6. ARKA PLAN MODERN APARTMANLAR
            // =========================================================================
            float farRowZ = sidewalkZ - 16.5f;
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_SW", new Vector3(tx - 18.5f, -0.06f, farRowZ + 1.5f), new Vector3(11.5f, 15.5f, 9.5f), matBldgWarm, matAnthracite, matCurb);
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_S1", new Vector3(tx - 5.2f, -0.06f, farRowZ - 1.5f), new Vector3(10.5f, 19.0f, 9.0f), matBldgLight, matAnthracite, matCurb);
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_S2", new Vector3(tx + 7.2f, -0.06f, farRowZ + 0.5f), new Vector3(11.0f, 14.0f, 9.2f), matBldgCool, matAnthracite, matCurb);
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_SE", new Vector3(tx + 20.0f, -0.06f, farRowZ + 2.5f), new Vector3(10.8f, 17.5f, 9.4f), matBldgWarm, matAnthracite, matCurb);
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_SideW", new Vector3(tx - 24.0f, -0.06f, tz - 11.5f), new Vector3(9.5f, 12.5f, 12.0f), matBldgCool, matAnthracite, matCurb);
            BuildModernApartment(evacRoot.transform, "Exterior_Apartment_SideE", new Vector3(tx + 22.5f, -0.06f, tz - 10.5f), new Vector3(9.5f, 13.5f, 11.5f), matBldgLight, matAnthracite, matCurb);

            // =========================================================================
            // 7. GÖRÜNMEZ YÜRÜME SINIRLARI
            // =========================================================================
            CreateInvisibleBoundary(evacRoot.transform, "Exterior_WalkBound_South", new Vector3(tx, 1.25f, tz - 9.8f), new Vector3(6.0f, 2.6f, 0.25f));
            CreateInvisibleBoundary(evacRoot.transform, "Exterior_WalkBound_West", new Vector3(tx - terraceW * 0.5f - 0.05f, 1.25f, tz - 4.9f), new Vector3(0.25f, 2.6f, 10.2f));
            CreateInvisibleBoundary(evacRoot.transform, "Exterior_WalkBound_East", new Vector3(tx + terraceW * 0.5f + 0.05f, 1.25f, tz - 4.9f), new Vector3(0.25f, 2.6f, 10.2f));
        }

        // =========================================================================
        // V2 DOĞAL BİTKİ, ÇALI VE AĞAÇ YERLEŞTİRME YARDIMCILARI
        // =========================================================================
        private static void BuildNaturalTreeV2(
            Transform parent, string name, Vector3 basePos, Vector3 scale, float yawDeg,
            Mesh[] formMeshes, Material matBark, Material[] leafToneMats)
        {
            // formMeshes: [0]=Trunk+Branches, [1]=DarkCanopy, [2]=MidCanopy, [3]=LightCanopy
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Create " + name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.transform.localScale = scale;

            CreateCustomMeshObj(root.transform, "TrunkAndBranches", Vector3.zero, Vector3.one, Quaternion.identity, formMeshes[0], matBark, false);
            if (formMeshes[1] != null) CreateCustomMeshObj(root.transform, "Canopy_Dark", Vector3.zero, Vector3.one, Quaternion.identity, formMeshes[1], leafToneMats[0], false);
            if (formMeshes[2] != null) CreateCustomMeshObj(root.transform, "Canopy_Mid", Vector3.zero, Vector3.one, Quaternion.identity, formMeshes[2], leafToneMats[1], false);
            if (formMeshes[3] != null) CreateCustomMeshObj(root.transform, "Canopy_Light", Vector3.zero, Vector3.one, Quaternion.identity, formMeshes[3], leafToneMats[2], false);
        }

        private static void BuildNaturalShrubV2(
            Transform parent, string name, Vector3 basePos, Vector3 scale, float yawDeg,
            Mesh darkMesh, Mesh lightMesh, Material matDark, Material matLight)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Create " + name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.transform.localScale = scale;

            CreateCustomMeshObj(root.transform, "Shrub_Base", Vector3.zero, Vector3.one, Quaternion.identity, darkMesh, matDark, false);
            CreateCustomMeshObj(root.transform, "Shrub_Top", Vector3.zero, Vector3.one, Quaternion.identity, lightMesh, matLight, false);
        }

        private static void BuildNaturalPlanterV2(
            Transform parent, string name, Vector3 basePos, float scale, float yawDeg,
            Mesh planterMesh, Mesh stemsMesh, Mesh leavesDarkMesh, Mesh leavesLightMesh,
            Material matPlanter, Material matSoil, Material matStem, Material matLeafA, Material matLeafB)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Create " + name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.transform.localScale = Vector3.one * scale;

            CreateCustomMeshObj(root.transform, "PlanterPot", Vector3.zero, Vector3.one, Quaternion.identity, planterMesh, matPlanter, false);
            CreateStaticBox(root.transform, "SoilBed", new Vector3(0f, 0.41f, 0f), new Vector3(0.42f, 0.03f, 0.42f), matSoil, false, false);
            CreateCustomMeshObj(root.transform, "PlantStems", new Vector3(0f, 0.41f, 0f), Vector3.one, Quaternion.identity, stemsMesh, matStem, false);
            CreateCustomMeshObj(root.transform, "PlantLeaves_Inner", new Vector3(0f, 0.41f, 0f), Vector3.one, Quaternion.identity, leavesDarkMesh, matLeafA, false);
            CreateCustomMeshObj(root.transform, "PlantLeaves_Outer", new Vector3(0f, 0.41f, 0f), Vector3.one, Quaternion.identity, leavesLightMesh, matLeafB, false);
        }

        // =========================================================================
        // MİMARİ YARDIMCILAR (Korkuluk, Apartman, Temel Statik Geometri)
        // =========================================================================
        private static void BuildSideRailing(Transform parent, string groupName, float x, float startZ, float endZ, Material matMetal)
        {
            GameObject group = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(group, "Create " + groupName);
            group.transform.SetParent(parent, false);

            float length = Mathf.Abs(startZ - endZ);
            float midZ = (startZ + endZ) * 0.5f;

            CreateStaticBox(group.transform, "TopRail", new Vector3(x, 0.90f, midZ), new Vector3(0.045f, 0.04f, length + 0.04f), matMetal, false, false);
            CreateStaticBox(group.transform, "BottomRail", new Vector3(x, 0.12f, midZ), new Vector3(0.035f, 0.03f, length), matMetal, false, false);

            const int postCount = 5;
            for (int i = 0; i < postCount; i++)
            {
                float t = (float)i / (postCount - 1);
                float pz = Mathf.Lerp(startZ, endZ, t);
                bool isEnd = (i == 0 || i == postCount - 1);
                float thickness = isEnd ? 0.042f : 0.022f;
                CreateStaticBox(group.transform, "Post_" + i, new Vector3(x, 0.45f, pz), new Vector3(thickness, 0.90f, thickness), matMetal, false, false);
            }
        }

        private static void BuildModernApartment(
            Transform parent, string name, Vector3 baseCenter, Vector3 size,
            Material matFacade, Material matAnthracite, Material matTrim)
        {
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Create " + name);
            root.transform.SetParent(parent, false);
            root.transform.position = baseCenter;

            CreateStaticBox(root.transform, "MainMass", new Vector3(0f, size.y * 0.5f, 0f), size, matFacade, false, false);
            CreateStaticBox(root.transform, "RoofParapet", new Vector3(0f, size.y + 0.25f, 0f), new Vector3(size.x + 0.22f, 0.50f, size.z + 0.22f), matAnthracite, false, false);
            CreateStaticBox(root.transform, "RoofPenthouse", new Vector3(-size.x * 0.18f, size.y + 1.15f, 0.3f), new Vector3(size.x * 0.42f, 1.40f, size.z * 0.48f), matTrim, false, false);
            CreateStaticBox(root.transform, "GroundBand", new Vector3(0f, 1.35f, size.z * 0.5f + 0.06f), new Vector3(size.x + 0.10f, 2.70f, 0.14f), matTrim, false, false);

            int floorCount = Mathf.Max(2, Mathf.FloorToInt(size.y / 3.4f));
            for (int f = 1; f < floorCount; f++)
            {
                float fy = f * 3.35f;
                CreateStaticBox(root.transform, "BalconySlab_" + f, new Vector3(size.x * 0.16f, fy, size.z * 0.5f + 0.34f), new Vector3(size.x * 0.44f, 0.18f, 0.68f), matTrim, false, false);
                CreateStaticBox(root.transform, "BalconyRail_" + f, new Vector3(size.x * 0.16f, fy + 0.48f, size.z * 0.5f + 0.66f), new Vector3(size.x * 0.44f, 0.78f, 0.06f), matAnthracite, false, false);
            }
        }

        private static void CreateStaticBox(
            Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, bool keepCollider, bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.layer = 0;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            Collider col = go.GetComponent<Collider>();
            if (col != null && !keepCollider)
            {
                Object.DestroyImmediate(col);
            }

            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void CreateRotatedBox(
            Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void CreateCustomMeshObj(
            Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot,
            Mesh mesh, Material mat, bool castShadows)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void CreateInvisibleBoundary(Transform parent, string name, Vector3 worldPos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.layer = 0;

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.size = size;
            col.center = Vector3.zero;
        }

        // =========================================================================
        // V2 PROSEDÜREL ORGANİK AĞAÇ, ÇALI VE SAKSI BİTKİSİ MESH ÜRETİMİ
        // =========================================================================
        private static Mesh[] GetOrCreateTreeFormAssetsV2(int formIndex)
        {
            string tag = formIndex == 0 ? "FormA" : (formIndex == 1 ? "FormB" : "FormC");
            string pTrunk = MeshesFolder + "/Exterior_TreeTrunk_" + tag + "_V2.asset";
            string pDark = MeshesFolder + "/Exterior_TreeCanopyDark_" + tag + "_V2.asset";
            string pMid = MeshesFolder + "/Exterior_TreeCanopyMid_" + tag + "_V2.asset";
            string pLight = MeshesFolder + "/Exterior_TreeCanopyLight_" + tag + "_V2.asset";

            Mesh mTrunk = AssetDatabase.LoadAssetAtPath<Mesh>(pTrunk);
            Mesh mDark = AssetDatabase.LoadAssetAtPath<Mesh>(pDark);
            Mesh mMid = AssetDatabase.LoadAssetAtPath<Mesh>(pMid);
            Mesh mLight = AssetDatabase.LoadAssetAtPath<Mesh>(pLight);

            if (mTrunk != null && mDark != null && mMid != null && mLight != null)
            {
                return new[] { mTrunk, mDark, mMid, mLight };
            }

            List<BranchSpec> branches;
            List<PuffSpec> puffs;
            BuildTreeFormBlueprint(formIndex, out branches, out puffs);

            mTrunk = BuildBranchingTreeMesh(branches, "Exterior_TreeTrunk_" + tag + "_V2");
            mDark = BuildCanopyToneMesh(puffs, 0, "Exterior_TreeCanopyDark_" + tag + "_V2");
            mMid = BuildCanopyToneMesh(puffs, 1, "Exterior_TreeCanopyMid_" + tag + "_V2");
            mLight = BuildCanopyToneMesh(puffs, 2, "Exterior_TreeCanopyLight_" + tag + "_V2");

            SaveMeshAsset(mTrunk, pTrunk);
            SaveMeshAsset(mDark, pDark);
            SaveMeshAsset(mMid, pMid);
            SaveMeshAsset(mLight, pLight);

            return new[] { mTrunk, mDark, mMid, mLight };
        }

        private static void BuildTreeFormBlueprint(int formIndex, out List<BranchSpec> branches, out List<PuffSpec> puffs)
        {
            branches = new List<BranchSpec>();
            puffs = new List<PuffSpec>();

            if (formIndex == 0)
            {
                // FORM A: Doğal Geniş Yapraklı Park Ağacı (hafif eğimli gövde + 4 ana dal + 10 organik yaprak kümesi)
                branches.Add(new BranchSpec { Start = new Vector3(0f, 0f, 0f), Mid = new Vector3(0.06f, 1.25f, 0.04f), End = new Vector3(0.02f, 2.55f, -0.02f), StartRadius = 0.21f, EndRadius = 0.11f });
                branches.Add(new BranchSpec { Start = new Vector3(0.04f, 1.85f, 0.01f), Mid = new Vector3(-0.48f, 2.55f, 0.22f), End = new Vector3(-1.05f, 3.15f, 0.42f), StartRadius = 0.10f, EndRadius = 0.04f });
                branches.Add(new BranchSpec { Start = new Vector3(0.03f, 2.00f, 0.00f), Mid = new Vector3(0.54f, 2.65f, -0.20f), End = new Vector3(1.12f, 3.25f, -0.38f), StartRadius = 0.10f, EndRadius = 0.04f });
                branches.Add(new BranchSpec { Start = new Vector3(0.02f, 2.15f, -0.01f), Mid = new Vector3(0.18f, 2.85f, 0.56f), End = new Vector3(0.35f, 3.55f, 1.02f), StartRadius = 0.09f, EndRadius = 0.04f });
                branches.Add(new BranchSpec { Start = new Vector3(0.02f, 2.25f, -0.02f), Mid = new Vector3(-0.22f, 2.95f, -0.52f), End = new Vector3(-0.42f, 3.65f, -0.96f), StartRadius = 0.09f, EndRadius = 0.04f });

                puffs.Add(new PuffSpec { Center = new Vector3(0.00f, 3.15f, 0.00f), Radii = new Vector3(1.02f, 0.78f, 0.98f), ToneIndex = 0, Seed = 1.1f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.95f, 3.25f, 0.40f), Radii = new Vector3(0.86f, 0.68f, 0.82f), ToneIndex = 1, Seed = 2.3f });
                puffs.Add(new PuffSpec { Center = new Vector3(1.05f, 3.32f, -0.35f), Radii = new Vector3(0.88f, 0.70f, 0.84f), ToneIndex = 1, Seed = 3.7f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.32f, 3.55f, 0.96f), Radii = new Vector3(0.80f, 0.66f, 0.82f), ToneIndex = 1, Seed = 4.9f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.40f, 3.62f, -0.92f), Radii = new Vector3(0.84f, 0.68f, 0.80f), ToneIndex = 0, Seed = 5.5f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.55f, 3.85f, 0.25f), Radii = new Vector3(0.76f, 0.62f, 0.74f), ToneIndex = 2, Seed = 6.2f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.52f, 3.92f, 0.15f), Radii = new Vector3(0.78f, 0.64f, 0.74f), ToneIndex = 2, Seed = 7.4f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.05f, 4.28f, -0.08f), Radii = new Vector3(0.82f, 0.66f, 0.78f), ToneIndex = 2, Seed = 8.8f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.88f, 2.88f, -0.45f), Radii = new Vector3(0.66f, 0.54f, 0.64f), ToneIndex = 0, Seed = 9.3f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.78f, 2.92f, 0.62f), Radii = new Vector3(0.64f, 0.52f, 0.66f), ToneIndex = 1, Seed = 10.6f });
            }
            else if (formIndex == 1)
            {
                // FORM B: Uzun ve Zarif Avlu Süs Ağacı (ince kıvrımlı gövde + yükselen dallar + katmanlı uzun taç)
                branches.Add(new BranchSpec { Start = new Vector3(0f, 0f, 0f), Mid = new Vector3(-0.07f, 1.55f, 0.05f), End = new Vector3(0.04f, 3.35f, -0.03f), StartRadius = 0.17f, EndRadius = 0.08f });
                branches.Add(new BranchSpec { Start = new Vector3(-0.03f, 2.05f, 0.02f), Mid = new Vector3(-0.42f, 2.75f, 0.18f), End = new Vector3(-0.76f, 3.45f, 0.34f), StartRadius = 0.08f, EndRadius = 0.035f });
                branches.Add(new BranchSpec { Start = new Vector3(0.00f, 2.35f, 0.00f), Mid = new Vector3(0.45f, 3.05f, -0.16f), End = new Vector3(0.82f, 3.78f, -0.32f), StartRadius = 0.08f, EndRadius = 0.035f });
                branches.Add(new BranchSpec { Start = new Vector3(0.02f, 2.75f, -0.01f), Mid = new Vector3(0.12f, 3.48f, 0.44f), End = new Vector3(0.24f, 4.18f, 0.72f), StartRadius = 0.07f, EndRadius = 0.03f });
                branches.Add(new BranchSpec { Start = new Vector3(0.03f, 2.95f, -0.02f), Mid = new Vector3(-0.18f, 3.68f, -0.40f), End = new Vector3(-0.32f, 4.35f, -0.68f), StartRadius = 0.07f, EndRadius = 0.03f });

                puffs.Add(new PuffSpec { Center = new Vector3(0.00f, 3.35f, 0.00f), Radii = new Vector3(0.84f, 0.76f, 0.82f), ToneIndex = 0, Seed = 11.2f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.72f, 3.48f, 0.32f), Radii = new Vector3(0.72f, 0.64f, 0.70f), ToneIndex = 1, Seed = 12.5f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.76f, 3.78f, -0.30f), Radii = new Vector3(0.74f, 0.66f, 0.72f), ToneIndex = 1, Seed = 13.8f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.24f, 4.15f, 0.68f), Radii = new Vector3(0.68f, 0.62f, 0.68f), ToneIndex = 1, Seed = 14.4f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.32f, 4.32f, -0.64f), Radii = new Vector3(0.70f, 0.64f, 0.68f), ToneIndex = 0, Seed = 15.1f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.32f, 4.68f, 0.14f), Radii = new Vector3(0.66f, 0.62f, 0.64f), ToneIndex = 2, Seed = 16.7f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.28f, 4.82f, -0.10f), Radii = new Vector3(0.64f, 0.60f, 0.62f), ToneIndex = 2, Seed = 17.3f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.04f, 5.25f, 0.02f), Radii = new Vector3(0.62f, 0.66f, 0.60f), ToneIndex = 2, Seed = 18.9f });
            }
            else
            {
                // FORM C: Yayvan Bahçe Ağacı (alçaktan çatallanan geniş dallar + şemsiye formlu dolgun taç)
                branches.Add(new BranchSpec { Start = new Vector3(0f, 0f, 0f), Mid = new Vector3(0.08f, 1.05f, -0.05f), End = new Vector3(0.02f, 2.05f, 0.02f), StartRadius = 0.23f, EndRadius = 0.13f });
                branches.Add(new BranchSpec { Start = new Vector3(0.04f, 1.55f, 0.00f), Mid = new Vector3(-0.62f, 2.22f, 0.34f), End = new Vector3(-1.35f, 2.72f, 0.64f), StartRadius = 0.11f, EndRadius = 0.045f });
                branches.Add(new BranchSpec { Start = new Vector3(0.04f, 1.62f, 0.00f), Mid = new Vector3(0.68f, 2.28f, -0.28f), End = new Vector3(1.42f, 2.82f, -0.58f), StartRadius = 0.11f, EndRadius = 0.045f });
                branches.Add(new BranchSpec { Start = new Vector3(0.03f, 1.72f, 0.01f), Mid = new Vector3(0.24f, 2.38f, 0.72f), End = new Vector3(0.46f, 2.95f, 1.28f), StartRadius = 0.10f, EndRadius = 0.04f });
                branches.Add(new BranchSpec { Start = new Vector3(0.02f, 1.78f, 0.02f), Mid = new Vector3(-0.28f, 2.42f, -0.68f), End = new Vector3(-0.54f, 2.98f, -1.24f), StartRadius = 0.10f, EndRadius = 0.04f });

                puffs.Add(new PuffSpec { Center = new Vector3(0.00f, 2.85f, 0.00f), Radii = new Vector3(1.18f, 0.72f, 1.14f), ToneIndex = 0, Seed = 21.1f });
                puffs.Add(new PuffSpec { Center = new Vector3(-1.26f, 2.82f, 0.58f), Radii = new Vector3(0.92f, 0.62f, 0.88f), ToneIndex = 1, Seed = 22.4f });
                puffs.Add(new PuffSpec { Center = new Vector3(1.34f, 2.88f, -0.52f), Radii = new Vector3(0.94f, 0.64f, 0.90f), ToneIndex = 1, Seed = 23.7f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.44f, 3.02f, 1.20f), Radii = new Vector3(0.88f, 0.60f, 0.86f), ToneIndex = 1, Seed = 24.3f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.50f, 3.05f, -1.16f), Radii = new Vector3(0.88f, 0.60f, 0.84f), ToneIndex = 0, Seed = 25.8f });
                puffs.Add(new PuffSpec { Center = new Vector3(-0.78f, 3.38f, -0.35f), Radii = new Vector3(0.84f, 0.58f, 0.80f), ToneIndex = 2, Seed = 26.2f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.76f, 3.42f, 0.42f), Radii = new Vector3(0.84f, 0.58f, 0.82f), ToneIndex = 2, Seed = 27.6f });
                puffs.Add(new PuffSpec { Center = new Vector3(0.02f, 3.72f, -0.04f), Radii = new Vector3(0.96f, 0.62f, 0.92f), ToneIndex = 2, Seed = 28.9f });
            }
        }

        private static Mesh BuildBranchingTreeMesh(List<BranchSpec> branches, string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            const int radialSegs = 7;
            const int lengthSegs = 4;

            for (int b = 0; b < branches.Count; b++)
            {
                BranchSpec br = branches[b];
                int baseVert = verts.Count;

                for (int i = 0; i <= lengthSegs; i++)
                {
                    float t = (float)i / lengthSegs;
                    Vector3 center = QuadBezier(br.Start, br.Mid, br.End, t);
                    Vector3 tangent = QuadBezierTangent(br.Start, br.Mid, br.End, t).normalized;
                    Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                    Vector3 sideA = Vector3.Cross(tangent, refUp).normalized;
                    Vector3 sideB = Vector3.Cross(tangent, sideA).normalized;

                    // Kök kısmında hafif doğal genişleme
                    float flare = (b == 0 && i == 0) ? 1.32f : 1.0f;
                    float r = Mathf.Lerp(br.StartRadius, br.EndRadius, t) * flare;

                    for (int s = 0; s <= radialSegs; s++)
                    {
                        float ang = (float)s / radialSegs * Mathf.PI * 2f;
                        Vector3 dir = sideA * Mathf.Cos(ang) + sideB * Mathf.Sin(ang);
                        verts.Add(center + dir * r);
                        uvs.Add(new Vector2((float)s / radialSegs, t));
                    }
                }

                int ringStride = radialSegs + 1;
                for (int i = 0; i < lengthSegs; i++)
                {
                    for (int s = 0; s < radialSegs; s++)
                    {
                        int a = baseVert + i * ringStride + s;
                        int c = baseVert + (i + 1) * ringStride + s;
                        int d = c + 1;
                        int e = a + 1;
                        tris.Add(a); tris.Add(d); tris.Add(c);
                        tris.Add(a); tris.Add(e); tris.Add(d);
                    }
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCanopyToneMesh(List<PuffSpec> puffs, int toneIndex, string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            for (int i = 0; i < puffs.Count; i++)
            {
                if (puffs[i].ToneIndex != toneIndex) continue;
                AppendSmoothOrganicPuff(verts, uvs, tris, puffs[i].Center, puffs[i].Radii, puffs[i].Seed, 9, 6);
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Yumuşak normalli, paylaşımlı köşeli, keskin kaya köşesi oluşturmayan organik yaprak kümesi üretir.
        /// </summary>
        private static void AppendSmoothOrganicPuff(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 center, Vector3 radii, float seed, int lonSegs, int latSegs)
        {
            int baseIdx = verts.Count;

            for (int y = 0; y <= latSegs; y++)
            {
                float v = (float)y / latSegs;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x <= lonSegs; x++)
                {
                    float u = (float)x / lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 unit = new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta));

                    // Çok katmanlı yumuşak botanik dalgalanma (taş/küre/blok görünümünü kırar)
                    float lobe1 = Mathf.Sin(unit.x * 3.1f + seed) * Mathf.Cos(unit.z * 2.9f - seed * 0.7f);
                    float lobe2 = Mathf.Sin((unit.y * 3.6f + unit.x * 2.2f) + seed * 1.4f);
                    float organicScale = 1.0f + 0.14f * lobe1 + 0.08f * lobe2;

                    // Alt kısım hafifçe yataylaşır (doğal yaprak tacı ağırlığı)
                    float yBias = unit.y < 0f ? 0.86f : 1.04f;
                    Vector3 p = new Vector3(
                        unit.x * radii.x * organicScale,
                        unit.y * radii.y * organicScale * yBias,
                        unit.z * radii.z * organicScale
                    );

                    verts.Add(center + p);
                    uvs.Add(new Vector2(u * 1.5f, v * 1.5f));
                }
            }

            int stride = lonSegs + 1;
            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < lonSegs; x++)
                {
                    int a = baseIdx + y * stride + x;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    tris.Add(a); tris.Add(d); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(b);
                }
            }
        }

        private static Mesh GetOrCreateDenseShrubMeshV2(bool isUpperLightLayer)
        {
            string path = MeshesFolder + (isUpperLightLayer ? "/Exterior_ShrubTop_V2.asset" : "/Exterior_ShrubBase_V2.asset");
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            if (!isUpperLightLayer)
            {
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.00f, 0.30f, 0.00f), new Vector3(0.56f, 0.36f, 0.52f), 31.2f, 8, 5);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(-0.38f, 0.24f, 0.18f), new Vector3(0.38f, 0.28f, 0.36f), 32.6f, 8, 5);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.40f, 0.25f, -0.14f), new Vector3(0.40f, 0.29f, 0.36f), 33.9f, 8, 5);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.12f, 0.22f, 0.36f), new Vector3(0.34f, 0.25f, 0.34f), 34.4f, 8, 5);
            }
            else
            {
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(-0.16f, 0.50f, 0.06f), new Vector3(0.36f, 0.26f, 0.34f), 35.7f, 8, 5);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.24f, 0.46f, 0.12f), new Vector3(0.32f, 0.24f, 0.32f), 36.1f, 8, 5);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.04f, 0.56f, -0.18f), new Vector3(0.30f, 0.24f, 0.28f), 37.5f, 8, 5);
            }

            Mesh mesh = new Mesh { name = isUpperLightLayer ? "Exterior_ShrubTop_V2" : "Exterior_ShrubBase_V2" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, path);
            return mesh;
        }

        private static Mesh GetOrCreatePlanterStemsMeshV2()
        {
            string path = MeshesFolder + "/Exterior_PlanterStems_V2.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            List<BranchSpec> stems = new List<BranchSpec>
            {
                new BranchSpec { Start = new Vector3(0.00f, 0.00f, 0.00f), Mid = new Vector3(0.02f, 0.18f, 0.01f), End = new Vector3(0.01f, 0.36f, -0.01f), StartRadius = 0.024f, EndRadius = 0.012f },
                new BranchSpec { Start = new Vector3(-0.04f, 0.00f, 0.03f), Mid = new Vector3(-0.10f, 0.15f, 0.07f), End = new Vector3(-0.15f, 0.28f, 0.10f), StartRadius = 0.018f, EndRadius = 0.009f },
                new BranchSpec { Start = new Vector3(0.04f, 0.00f, -0.02f), Mid = new Vector3(0.11f, 0.16f, -0.06f), End = new Vector3(0.16f, 0.30f, -0.09f), StartRadius = 0.018f, EndRadius = 0.009f },
                new BranchSpec { Start = new Vector3(0.02f, 0.00f, 0.04f), Mid = new Vector3(0.05f, 0.14f, 0.11f), End = new Vector3(0.08f, 0.26f, 0.15f), StartRadius = 0.016f, EndRadius = 0.008f },
                new BranchSpec { Start = new Vector3(-0.02f, 0.00f, -0.04f), Mid = new Vector3(-0.06f, 0.14f, -0.10f), End = new Vector3(-0.09f, 0.25f, -0.14f), StartRadius = 0.016f, EndRadius = 0.008f }
            };

            Mesh mesh = BuildBranchingTreeMesh(stems, "Exterior_PlanterStems_V2");
            SaveMeshAsset(mesh, path);
            return mesh;
        }

        private static Mesh GetOrCreatePlanterLeavesMeshV2(bool isOuterLightLayer)
        {
            string path = MeshesFolder + (isOuterLightLayer ? "/Exterior_PlanterLeavesOuter_V2.asset" : "/Exterior_PlanterLeavesInner_V2.asset");
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            // Belirgin kavisli yapraklar + yumuşak tepe yaprak kümeleri
            int bladeCount = isOuterLightLayer ? 10 : 8;
            for (int i = 0; i < bladeCount; i++)
            {
                float yaw = (float)i / bladeCount * Mathf.PI * 2f + (isOuterLightLayer ? 0.32f : 0f);
                float baseY = isOuterLightLayer ? 0.20f + (i % 3) * 0.05f : 0.12f + (i % 2) * 0.06f;
                float length = isOuterLightLayer ? 0.28f + (i % 3) * 0.04f : 0.24f + (i % 2) * 0.04f;
                float rise = isOuterLightLayer ? 0.20f : 0.14f;
                float droop = isOuterLightLayer ? 0.05f : 0.08f;
                float width = isOuterLightLayer ? 0.055f : 0.065f;

                AppendCurvedLeafBlade(verts, uvs, tris, new Vector3(Mathf.Cos(yaw) * 0.06f, baseY, Mathf.Sin(yaw) * 0.06f), yaw, length, rise, droop, width);
            }

            // Gövde uçlarında doğal küçük yaprak demetleri
            if (!isOuterLightLayer)
            {
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(-0.15f, 0.30f, 0.10f), new Vector3(0.11f, 0.09f, 0.11f), 41.2f, 7, 4);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.16f, 0.32f, -0.09f), new Vector3(0.11f, 0.09f, 0.11f), 42.5f, 7, 4);
            }
            else
            {
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.01f, 0.40f, -0.01f), new Vector3(0.13f, 0.11f, 0.13f), 43.8f, 7, 4);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(0.08f, 0.29f, 0.15f), new Vector3(0.10f, 0.08f, 0.10f), 44.1f, 7, 4);
                AppendSmoothOrganicPuff(verts, uvs, tris, new Vector3(-0.09f, 0.28f, -0.14f), new Vector3(0.10f, 0.08f, 0.10f), 45.4f, 7, 4);
            }

            Mesh mesh = new Mesh { name = isOuterLightLayer ? "Exterior_PlanterLeavesOuter_V2" : "Exterior_PlanterLeavesInner_V2" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, path);
            return mesh;
        }

        private static void AppendCurvedLeafBlade(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 rootPos, float yawRad, float length, float rise, float tipDroop, float halfWidth)
        {
            Vector3 fwd = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
            Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);

            Vector3 p0 = rootPos;
            Vector3 p1 = rootPos + fwd * (length * 0.45f) + Vector3.up * rise;
            Vector3 p2 = rootPos + fwd * length + Vector3.up * (rise - tipDroop);

            // Çift taraflı (üst + alt) hafif kalınlıklı yaprak şeridi (tek yüz görünmezliği olmaz)
            int b = verts.Count;
            verts.Add(p0 - right * (halfWidth * 0.45f)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(p0 + right * (halfWidth * 0.45f)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(p1 - right * halfWidth);           uvs.Add(new Vector2(0f, 0.5f));
            verts.Add(p1 + right * halfWidth);           uvs.Add(new Vector2(1f, 0.5f));
            verts.Add(p2);                               uvs.Add(new Vector2(0.5f, 1f));

            // Üst yüzey
            tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 3);
            tris.Add(b + 0); tris.Add(b + 3); tris.Add(b + 1);
            tris.Add(b + 2); tris.Add(b + 4); tris.Add(b + 3);
            // Alt yüzey
            tris.Add(b + 0); tris.Add(b + 3); tris.Add(b + 2);
            tris.Add(b + 0); tris.Add(b + 1); tris.Add(b + 3);
            tris.Add(b + 2); tris.Add(b + 3); tris.Add(b + 4);
        }

        private static Mesh GetOrCreateTaperedPlanterMesh()
        {
            string path = MeshesFolder + "/Exterior_TaperedPlanter.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            float b = 0.18f;
            float t = 0.24f;
            float h = 0.44f;

            Vector3[] v = new Vector3[]
            {
                new Vector3(-b, 0, -b), new Vector3(b, 0, -b), new Vector3(t, h, -t), new Vector3(-t, h, -t),
                new Vector3(b, 0, b), new Vector3(-b, 0, b), new Vector3(-t, h, t), new Vector3(t, h, t),
                new Vector3(-b, 0, b), new Vector3(-b, 0, -b), new Vector3(-t, h, -t), new Vector3(-t, h, t),
                new Vector3(b, 0, -b), new Vector3(b, 0, b), new Vector3(t, h, t), new Vector3(t, h, -t),
                new Vector3(-t, h, -t), new Vector3(t, h, -t), new Vector3(t, h, t), new Vector3(-t, h, t)
            };

            int[] tris = new int[]
            {
                0,2,1, 0,3,2,
                4,6,5, 4,7,6,
                8,10,9, 8,11,10,
                12,14,13, 12,15,14,
                16,18,17, 16,19,18
            };

            Mesh mesh = new Mesh { name = "Exterior_TaperedPlanter" };
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, path);
            return mesh;
        }

        private static void SaveMeshAsset(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
        }

        private static Vector3 QuadBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
        }

        private static Vector3 QuadBezierTangent(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            return 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
        }

        // =========================================================================
        // 512x512 PROSEDÜREL DOKULAR VE ORTAK MATERYALLER
        // =========================================================================
        private static Texture2D GetOrCreateTreeBarkTextureV2()
        {
            string path = TexturesFolder + "/Exterior_TreeBark_V2_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Dikey ağaç kabuğu olukları + doğal kahverengi ton varyasyonu
                    float ridge = Mathf.PerlinNoise(x * 0.14f, y * 0.022f);
                    float fine = Mathf.PerlinNoise(x * 0.35f + 7.1f, y * 0.08f + 3.3f);
                    float v = ridge * 0.70f + fine * 0.30f;

                    byte r = (byte)Mathf.Clamp(82 + Mathf.RoundToInt(v * 46f), 64, 134);
                    byte g = (byte)Mathf.Clamp(64 + Mathf.RoundToInt(v * 38f), 50, 108);
                    byte b = (byte)Mathf.Clamp(48 + Mathf.RoundToInt(v * 28f), 38, 82);
                    pixels[y * size + x] = new Color32(r, g, b, 255);
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D GetOrCreateBotanicalFoliageTextureV2()
        {
            string path = TexturesFolder + "/Exterior_FoliageLeaf_V2_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            // Taban doğal yaprak gölgesi
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                    byte r = (byte)Mathf.Clamp(58 + Mathf.RoundToInt(n * 24f), 46, 88);
                    byte g = (byte)Mathf.Clamp(86 + Mathf.RoundToInt(n * 30f), 70, 122);
                    byte b = (byte)Mathf.Clamp(46 + Mathf.RoundToInt(n * 18f), 38, 70);
                    pixels[y * size + x] = new Color32(r, g, b, 255);
                }
            }

            // Üst üste binen küçük organik yaprak dokusu benekleri (kaya/düz yüzey görünümünü tamamen giderir)
            System.Random rng = new System.Random(202605);
            const int leafCount = 950;
            for (int i = 0; i < leafCount; i++)
            {
                int cx = rng.Next(0, size);
                int cy = rng.Next(0, size);
                float rx = 7f + (float)rng.NextDouble() * 11f;
                float ry = 4f + (float)rng.NextDouble() * 6f;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float cosA = Mathf.Cos(ang);
                float sinA = Mathf.Sin(ang);

                float bright = (float)rng.NextDouble();
                byte lr = (byte)Mathf.Clamp(68 + Mathf.RoundToInt(bright * 48f), 58, 126);
                byte lg = (byte)Mathf.Clamp(102 + Mathf.RoundToInt(bright * 58f), 88, 172);
                byte lb = (byte)Mathf.Clamp(52 + Mathf.RoundToInt(bright * 34f), 44, 96);

                int pad = Mathf.CeilToInt(Mathf.Max(rx, ry)) + 1;
                for (int dy = -pad; dy <= pad; dy++)
                {
                    int py = (cy + dy + size) % size;
                    for (int dx = -pad; dx <= pad; dx++)
                    {
                        float lx = dx * cosA + dy * sinA;
                        float ly = -dx * sinA + dy * cosA;
                        float d2 = (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry);
                        if (d2 <= 1.0f)
                        {
                            int px = (cx + dx + size) % size;
                            float edge = 1.0f - d2 * 0.28f;
                            pixels[py * size + px] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(lr * edge), 40, 200),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(lg * edge), 60, 220),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(lb * edge), 36, 160),
                                255);
                        }
                    }
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D GetOrCreateStonePaverTexture()
        {
            string path = TexturesFolder + "/Exterior_StonePaver_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                int row = y / 128;
                int localY = y % 128;
                for (int x = 0; x < size; x++)
                {
                    int shiftedX = (x + (row % 2 == 0 ? 0 : 128)) % size;
                    int col = shiftedX / 256;
                    int localX = shiftedX % 256;

                    bool isJoint = localY < 4 || localX < 4;
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.65f + Mathf.PerlinNoise(x * 0.22f, y * 0.22f) * 0.35f;
                    int tileShift = ((row * 7 + col * 13) % 5) * 2 - 4;

                    int baseVal = isJoint ? 176 : Mathf.Clamp(210 + tileShift + Mathf.RoundToInt((n - 0.5f) * 18f), 185, 232);
                    pixels[y * size + x] = new Color32((byte)baseVal, (byte)(baseVal + 1), (byte)(baseVal + 3), 255);
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D GetOrCreateGardenLawnTexture()
        {
            string path = TexturesFolder + "/Exterior_GardenLawn_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float coarse = Mathf.PerlinNoise(x * 0.025f, y * 0.025f);
                    float fine = Mathf.PerlinNoise(x * 0.19f + 13.7f, y * 0.19f + 7.1f);
                    float v = coarse * 0.55f + fine * 0.45f;

                    byte r = (byte)Mathf.Clamp(92 + Mathf.RoundToInt(v * 30f), 82, 132);
                    byte g = (byte)Mathf.Clamp(112 + Mathf.RoundToInt(v * 34f), 102, 152);
                    byte b = (byte)Mathf.Clamp(74 + Mathf.RoundToInt(v * 22f), 68, 106);
                    pixels[y * size + x] = new Color32(r, g, b, 255);
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D GetOrCreateBuildingFacadeTexture()
        {
            string path = TexturesFolder + "/Exterior_BuildingFacade_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                int ly = y % 128;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % 128;
                    bool inWindow = lx >= 24 && lx <= 104 && ly >= 28 && ly <= 104;
                    bool isFrame = inWindow && (lx < 29 || lx > 99 || ly < 33 || ly > 99 || (lx >= 62 && lx <= 66));
                    bool isFloorBand = ly < 8;

                    if (isFrame)
                    {
                        pixels[y * size + x] = new Color32(58, 63, 70, 255);
                    }
                    else if (inWindow)
                    {
                        float grad = (float)(ly - 28) / 76f;
                        byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(104f, 146f, grad));
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(116f, 158f, grad));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(128f, 170f, grad));
                        pixels[y * size + x] = new Color32(r, g, b, 255);
                    }
                    else if (isFloorBand)
                    {
                        pixels[y * size + x] = new Color32(198, 201, 205, 255);
                    }
                    else
                    {
                        float grain = (Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.5f) * 10f;
                        byte v = (byte)Mathf.Clamp(226 + Mathf.RoundToInt(grain), 214, 236);
                        pixels[y * size + x] = new Color32(v, v, (byte)(v + 1), 255);
                    }
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D GetOrCreateAsphaltTexture()
        {
            string path = TexturesFolder + "/Exterior_RoadAsphalt_512.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.14f, y * 0.14f) * 0.6f + Mathf.PerlinNoise(x * 0.42f, y * 0.42f) * 0.4f;
                    byte v = (byte)Mathf.Clamp(92 + Mathf.RoundToInt((n - 0.5f) * 24f), 74, 112);
                    pixels[y * size + x] = new Color32(v, (byte)(v + 2), (byte)(v + 5), 255);
                }
            }

            return SaveAndImportTexture(tex, pixels, path);
        }

        private static Texture2D SaveAndImportTexture(Texture2D tex, Color32[] pixels, string assetPath)
        {
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material GetOrCreateMaterial(
            string matName, Color32 tint, float smoothness, float metallic, Texture2D mainTex, Vector2 tiling)
        {
            string path = MaterialsFolder + "/" + matName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Standard");
                mat = new Material(shader != null ? shader : Shader.Find("Diffuse"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.color = tint;
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                mat.mainTextureScale = tiling;
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolderHierarchy()
        {
            EnsureFolder("Assets", "Textures");
            EnsureFolder("Assets/Textures", "Exterior");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Exterior");
            EnsureFolder("Assets", "Meshes");
            EnsureFolder("Assets/Meshes", "Exterior");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
