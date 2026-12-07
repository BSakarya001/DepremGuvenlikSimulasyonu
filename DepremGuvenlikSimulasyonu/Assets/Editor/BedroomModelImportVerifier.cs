using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// Aşama B2 – Bölüm 2: Assets/Models/Bedroom altındaki 25 düşük poligonlu OBJ modelinin
    /// Unity 2020.3.49f1 tarafından import edilme durumunu, ModelImporter ayarlarını (isReadable=false,
    /// materialImportMode=None, addCollider=false), Mesh.AcquireReadOnlyMeshData ile vertex/UV/normal/üçgen
    /// verilerini, gerçek Bounds karşılaştırmalarını ve sahnedeki 56 görsel mobilya parçasıyla eşleşmesini
    /// %100 SALT-OKUNUR (Read-Only) olarak doğrular ve sonuçları yalnızca Unity Console ekranına yazdırır.
    /// Hiçbir sahneyi, modeli, materyali veya ayarı değiştirmez; ek rapor dosyası oluşturmaz.
    /// </summary>
    public static class BedroomModelImportVerifier
    {
        private const string ModelsFolder = "Assets/Models/Bedroom";
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string HouseRootName = "Environment_House_Root";

        private struct FurniturePartMapping
        {
            public string FurnitureRootName;
            public string PartName;
            public string TargetObjName; // null veya boş ise mevcut Unity Cube korunur (örn. Monitor_ScreenGlass)

            public FurniturePartMapping(string furnitureRootName, string partName, string targetObjName)
            {
                FurnitureRootName = furnitureRootName;
                PartName = partName;
                TargetObjName = targetObjName;
            }
        }

        private static readonly string[] ExpectedUniqueObjNames = new string[]
        {
            "Pillow_Soft",
            "Blanket_Draped",
            "FoldStrip_Soft",
            "Mattress_Beveled",
            "Headboard_Rounded",
            "Headboard_Cushion_Tufted",
            "BeveledBox_Furniture",
            "DeskTop_Beveled",
            "DeskLeg_Tapered",
            "Chair_Seat_Ergonomic",
            "Chair_Back_Ergonomic",
            "Chair_Armrest_Curved",
            "Chair_BaseArm_Wheeled",
            "Cylinder_LowPoly12",
            "DoorPanel_Framed",
            "DrawerFront_Beveled",
            "Handle_Arched",
            "Bracket_LShape",
            "Lamp_Base_Turned",
            "Lamp_Shade_Cone",
            "Monitor_SlimFrame",
            "Monitor_Base_Sleek",
            "Monitor_Neck_Angled",
            "Keyboard_Slanted",
            "Mouse_Contoured"
        };

        private static readonly FurniturePartMapping[] PartMappings = new FurniturePartMapping[]
        {
            // 1. Bed_Main (13 görsel parça)
            new FurniturePartMapping("Bed_Main", "Bed_Pillow_Left", "Pillow_Soft"),
            new FurniturePartMapping("Bed_Main", "Bed_Pillow_Right", "Pillow_Soft"),
            new FurniturePartMapping("Bed_Main", "Bed_Blanket_Cover", "Blanket_Draped"),
            new FurniturePartMapping("Bed_Main", "Bed_Blanket_FoldStrip", "FoldStrip_Soft"),
            new FurniturePartMapping("Bed_Main", "Bed_Mattress", "Mattress_Beveled"),
            new FurniturePartMapping("Bed_Main", "Bed_Headboard_Wood", "Headboard_Rounded"),
            new FurniturePartMapping("Bed_Main", "Bed_Footboard_Wood", "Headboard_Rounded"),
            new FurniturePartMapping("Bed_Main", "Bed_Headboard_Cushion", "Headboard_Cushion_Tufted"),
            new FurniturePartMapping("Bed_Main", "Bed_WoodFrame", "BeveledBox_Furniture"),
            new FurniturePartMapping("Bed_Main", "Bed_Leg_FL", "BeveledBox_Furniture"),
            new FurniturePartMapping("Bed_Main", "Bed_Leg_FR", "BeveledBox_Furniture"),
            new FurniturePartMapping("Bed_Main", "Bed_Leg_BL", "BeveledBox_Furniture"),
            new FurniturePartMapping("Bed_Main", "Bed_Leg_BR", "BeveledBox_Furniture"),

            // 2. Desk_Bedroom (5 görsel parça)
            new FurniturePartMapping("Desk_Bedroom", "Desk_Top", "DeskTop_Beveled"),
            new FurniturePartMapping("Desk_Bedroom", "Desk_Leg_FrontLeft", "DeskLeg_Tapered"),
            new FurniturePartMapping("Desk_Bedroom", "Desk_Leg_FrontRight", "DeskLeg_Tapered"),
            new FurniturePartMapping("Desk_Bedroom", "Desk_Leg_BackLeft", "DeskLeg_Tapered"),
            new FurniturePartMapping("Desk_Bedroom", "Desk_Leg_BackRight", "DeskLeg_Tapered"),

            // 3. Chair_Bedroom (9 görsel parça)
            new FurniturePartMapping("Chair_Bedroom", "Chair_SeatCushion", "Chair_Seat_Ergonomic"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_Backrest", "Chair_Back_Ergonomic"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_Armrest_Left", "Chair_Armrest_Curved"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_Armrest_Right", "Chair_Armrest_Curved"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_ArmSupport_Left", "BeveledBox_Furniture"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_ArmSupport_Right", "BeveledBox_Furniture"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_BaseCross_X", "Chair_BaseArm_Wheeled"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_BaseCross_Z", "Chair_BaseArm_Wheeled"),
            new FurniturePartMapping("Chair_Bedroom", "Chair_GasCylinder", "Cylinder_LowPoly12"),

            // 4. Wardrobe_Bedroom (13 görsel parça)
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_Door_Left", "DoorPanel_Framed"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_Door_Right", "DoorPanel_Framed"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_Drawer_LowerLeft", "DrawerFront_Beveled"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_Drawer_LowerRight", "DrawerFront_Beveled"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Handle_Door_Left", "Handle_Arched"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Handle_Door_Right", "Handle_Arched"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Handle_Drawer_Left", "Handle_Arched"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Handle_Drawer_Right", "Handle_Arched"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_Plinth_Base", "BeveledBox_Furniture"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_MainCarcass", "BeveledBox_Furniture"),
            new FurniturePartMapping("Wardrobe_Bedroom", "Wardrobe_TopCrown", "BeveledBox_Furniture"),
            new FurniturePartMapping("Wardrobe_Bedroom", "WallBracket_L_Left", "Bracket_LShape"),
            new FurniturePartMapping("Wardrobe_Bedroom", "WallBracket_L_Right", "Bracket_LShape"),

            // 5. Nightstand_Bedroom (9 görsel parça)
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_Body", "BeveledBox_Furniture"),
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_TopPlate", "BeveledBox_Furniture"),
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_Drawer_Upper", "DrawerFront_Beveled"),
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_Drawer_Lower", "DrawerFront_Beveled"),
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_Handle_Upper", "Handle_Arched"),
            new FurniturePartMapping("Nightstand_Bedroom", "Nightstand_Handle_Lower", "Handle_Arched"),
            new FurniturePartMapping("Nightstand_Bedroom", "Lamp_Base", "Lamp_Base_Turned"),
            new FurniturePartMapping("Nightstand_Bedroom", "Lamp_Stem", "Cylinder_LowPoly12"),
            new FurniturePartMapping("Nightstand_Bedroom", "Lamp_Shade", "Lamp_Shade_Cone"),

            // 6. Monitor_Bedroom (7 görsel parça: 6 yeni OBJ + 1 mevcut Cube)
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_OuterFrame", "Monitor_SlimFrame"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_BasePlate", "Monitor_Base_Sleek"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_StandNeck", "Monitor_Neck_Angled"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_SecurityStrap", "BeveledBox_Furniture"),
            new FurniturePartMapping("Monitor_Bedroom", "Desk_Keyboard_Visual", "Keyboard_Slanted"),
            new FurniturePartMapping("Monitor_Bedroom", "Desk_Mouse_Visual", "Mouse_Contoured"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_ScreenGlass", null)
        };

        private struct ImportedModelStats
        {
            public string Name;
            public string AssetPath;
            public Mesh ImportedMesh;
            public int UnityVertexCount;
            public int UnityTriangleCount;
            public Bounds MeshBounds;
            public bool IsReadable;
            public ModelImporterMaterialImportMode MaterialImportMode;
            public bool AddCollider;
            public float GlobalScale;
            public ModelImporterNormals ImportNormals;
            public bool HasValidUVs;
            public bool HasValidNormals;
            public int InvertedNormalTris;
            public int DegenerateTris;
            public float SignedVolume;
        }

        [MenuItem("Deprem Simulasyonu/Asama B2 - Yatak Odasi OBJ Import Dogrulamasini Calistir (Salt-Okunur)")]
        public static void RunReadOnlyImportVerificationFromMenu()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[BedroomModelImportVerifier] HATA: Doğrulama Play modundayken çalıştırılamaz!");
                return;
            }

            CultureInfo inv = CultureInfo.InvariantCulture;
            Debug.Log("=== [AŞAMA B2 - BÖLÜM 2: YATAK ODASI 25 OBJ MODEL IMPORT DOĞRULAMASI (SALT-OKUNUR) BAŞLADI] ===");

            Dictionary<string, ImportedModelStats> loadedModels = new Dictionary<string, ImportedModelStats>();
            int importPassCount = 0;
            int importerSettingsPassCount = 0;
            int geometryNormalUvPassCount = 0;
            int uniqueUnityVertsSum = 0;
            int uniqueUnityTrisSum = 0;

            StringBuilder modelTableReport = new StringBuilder();
            modelTableReport.AppendLine("[BedroomModelImportVerifier] 25 Tekil OBJ Modelinin Unity Import Sonuçları:");

            for (int i = 0; i < ExpectedUniqueObjNames.Length; i++)
            {
                string modelName = ExpectedUniqueObjNames[i];
                string assetPath = ModelsFolder + "/" + modelName + ".obj";

                ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                Mesh mesh = LoadMeshFromModelAsset(assetPath);

                if (importer == null || mesh == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelImportVerifier] HATA: '{0}' Unity tarafından import edilmemiş veya Mesh yüklenemedi! (Importer={1}, Mesh={2})",
                        assetPath, importer != null, mesh != null));
                    continue;
                }

                importPassCount++;

                ImportedModelStats stats = new ImportedModelStats();
                stats.Name = modelName;
                stats.AssetPath = assetPath;
                stats.ImportedMesh = mesh;
                stats.MeshBounds = mesh.bounds;
                stats.IsReadable = importer.isReadable;
                stats.MaterialImportMode = importer.materialImportMode;
                stats.AddCollider = importer.addCollider;
                stats.GlobalScale = importer.globalScale;
                stats.ImportNormals = importer.importNormals;

                bool settingsOk =
                    !stats.IsReadable &&
                    stats.MaterialImportMode == ModelImporterMaterialImportMode.None &&
                    !stats.AddCollider &&
                    Mathf.Abs(stats.GlobalScale - 1.0f) < 1e-4f &&
                    stats.ImportNormals == ModelImporterNormals.Import;

                if (settingsOk)
                {
                    importerSettingsPassCount++;
                }
                else
                {
                    Debug.LogWarning(string.Format(inv,
                        "[BedroomModelImportVerifier] UYARI ({0} Importer Ayarları): isReadable={1} (Beklenen:False), materialImportMode={2} (Beklenen:None), addCollider={3} (Beklenen:False), globalScale={4:F2} (Beklenen:1.0), importNormals={5} (Beklenen:Import)",
                        modelName, stats.IsReadable, stats.MaterialImportMode, stats.AddCollider, stats.GlobalScale, stats.ImportNormals));
                }

                // Read/Write kapalı (isReadable=false) modellerin vertex, normal, UV ve üçgen verilerini
                // import ayarlarını değiştirmeden Mesh.AcquireReadOnlyMeshData API'si ile güvenli şekilde oku
                InspectMeshDataReadOnly(
                    mesh,
                    out stats.UnityVertexCount,
                    out stats.UnityTriangleCount,
                    out stats.HasValidUVs,
                    out stats.HasValidNormals,
                    out stats.InvertedNormalTris,
                    out stats.DegenerateTris,
                    out stats.SignedVolume);

                uniqueUnityVertsSum += stats.UnityVertexCount;
                uniqueUnityTrisSum += stats.UnityTriangleCount;

                bool geomOk =
                    stats.UnityVertexCount > 0 &&
                    stats.UnityTriangleCount > 0 &&
                    stats.HasValidUVs &&
                    stats.HasValidNormals &&
                    stats.InvertedNormalTris == 0 &&
                    stats.DegenerateTris == 0;

                if (geomOk)
                {
                    geometryNormalUvPassCount++;
                }
                else
                {
                    Debug.LogWarning(string.Format(inv,
                        "[BedroomModelImportVerifier] UYARI ({0} Geometri/Normal/UV): Verts={1}, Tris={2}, ValidUV={3}, ValidNorm={4}, InvertedNormalTris={5}, DegenerateTris={6}, SignedVol={7:F4}",
                        modelName, stats.UnityVertexCount, stats.UnityTriangleCount, stats.HasValidUVs, stats.HasValidNormals,
                        stats.InvertedNormalTris, stats.DegenerateTris, stats.SignedVolume));
                }

                loadedModels[modelName] = stats;

                modelTableReport.AppendFormat(inv,
                    "  #{0,2} {1,-26} | UnityVerts: {2,4} | UnityTris: {3,3} | BoundsCenter: ({4:+0.000;-0.000},{5:+0.000;-0.000},{6:+0.000;-0.000}) | BoundsSize: ({7:0.000},{8:0.000},{9:0.000}) | UV:{10} | Norm:{11} | InvTri:{12} | ReadWrite:{13}\n",
                    i + 1,
                    modelName + ".obj",
                    stats.UnityVertexCount,
                    stats.UnityTriangleCount,
                    stats.MeshBounds.center.x, stats.MeshBounds.center.y, stats.MeshBounds.center.z,
                    stats.MeshBounds.size.x, stats.MeshBounds.size.y, stats.MeshBounds.size.z,
                    stats.HasValidUVs ? "OK" : "ERR",
                    stats.HasValidNormals ? "OK" : "ERR",
                    stats.InvertedNormalTris,
                    stats.IsReadable ? "OPEN(ERR)" : "CLOSED(OK)");
            }

            Debug.Log(modelTableReport.ToString());

            // Sahne Hierarchy üzeri 56 görsel parça eşleştirme, mevcut mesh vs yeni mesh Bounds karşılaştırması
            // ve sahne toplam Unity vertex/üçgen hesabı (Salt-okunur: sahnede hiçbir değişiklik yapılmaz)
            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning(string.Format(
                    "[BedroomModelImportVerifier] UYARI: Aktif sahne '{0}' değil (Mevcut: '{1}'). Hierarchy eşleştirme kontrolü atlandı.",
                    TargetScenePath, activeScene.path));
                return;
            }

            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            Transform furnitureRoot = (houseRoot != null) ? houseRoot.transform.Find("Furniture_Root") : null;
            if (furnitureRoot == null)
            {
                Debug.LogError("[BedroomModelImportVerifier] HATA: Sahnede 'Environment_House_Root/Furniture_Root' bulunamadı!");
                return;
            }

            int matchedSceneParts = 0;
            int matchingBoundsParts = 0;
            int mismatchedBoundsParts = 0;
            int sceneTotalUnityVerts = 0;
            int sceneTotalUnityTris = 0;

            StringBuilder hierarchyReport = new StringBuilder();
            hierarchyReport.AppendLine("[BedroomModelImportVerifier] Sahne Hierarchy (56 Görsel Parça) Mevcut Mesh vs Yeni OBJ Bounds ve Üçgen Karşılaştırması:");

            for (int i = 0; i < PartMappings.Length; i++)
            {
                FurniturePartMapping mapping = PartMappings[i];
                Transform furnTransform = furnitureRoot.Find(mapping.FurnitureRootName);
                Transform partTransform = (furnTransform != null) ? furnTransform.Find(mapping.PartName) : null;

                if (partTransform == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelImportVerifier] HATA: Sahnede '{0}/{1}' görsel alt nesnesi bulunamadı!",
                        mapping.FurnitureRootName, mapping.PartName));
                    continue;
                }

                MeshFilter mf = partTransform.GetComponent<MeshFilter>();
                MeshRenderer mr = partTransform.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelImportVerifier] HATA: '{0}/{1}' üzerinde geçerli MeshFilter.sharedMesh veya MeshRenderer bulunamadı!",
                        mapping.FurnitureRootName, mapping.PartName));
                    continue;
                }

                Mesh currentMesh = mf.sharedMesh;
                Bounds currentLocalBounds = currentMesh.bounds;

                // Monitor_ScreenGlass gibi mevcut Unity Cube korunan parça
                if (string.IsNullOrEmpty(mapping.TargetObjName))
                {
                    int curVerts, curTris, invTris, degTris;
                    bool uvOk, normOk;
                    float sVol;
                    InspectMeshDataReadOnly(currentMesh, out curVerts, out curTris, out uvOk, out normOk, out invTris, out degTris, out sVol);

                    matchedSceneParts++;
                    matchingBoundsParts++;
                    sceneTotalUnityVerts += curVerts;
                    sceneTotalUnityTris += curTris;

                    hierarchyReport.AppendFormat(inv,
                        "  [{0}/{1}] -> KORUNAN MEVCUT MESH ({2}) | Verts:{3} | Tris:{4} | MevcutBoundsSize:({5:0.000},{6:0.000},{7:0.000})\n",
                        mapping.FurnitureRootName, mapping.PartName, currentMesh.name, curVerts, curTris,
                        currentLocalBounds.size.x, currentLocalBounds.size.y, currentLocalBounds.size.z);
                    continue;
                }

                ImportedModelStats targetStats;
                if (!loadedModels.TryGetValue(mapping.TargetObjName, out targetStats))
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelImportVerifier] HATA: '{0}/{1}' için hedef model '{2}' yüklenemedi!",
                        mapping.FurnitureRootName, mapping.PartName, mapping.TargetObjName));
                    continue;
                }

                matchedSceneParts++;
                sceneTotalUnityVerts += targetStats.UnityVertexCount;
                sceneTotalUnityTris += targetStats.UnityTriangleCount;

                // Mevcut Unity mesh bounds (Cube veya Cylinder) ile yeni import edilen OBJ mesh bounds karşılaştırması
                Bounds newLocalBounds = targetStats.MeshBounds;
                Vector3 centerDiff = newLocalBounds.center - currentLocalBounds.center;
                Vector3 sizeDiff = newLocalBounds.size - currentLocalBounds.size;
                bool boundsMatch = (centerDiff.magnitude <= 0.005f) && (sizeDiff.magnitude <= 0.005f);

                if (boundsMatch)
                {
                    matchingBoundsParts++;
                }
                else
                {
                    mismatchedBoundsParts++;
                    Debug.LogWarning(string.Format(inv,
                        "[BedroomModelImportVerifier] BOUNDS FARKI RAPORU: '{0}/{1}' | Mevcut Mesh ('{2}'): Center=({3:F3},{4:F3},{5:F3}), Size=({6:F3},{7:F3},{8:F3}) vs Yeni OBJ ('{9}.obj'): Center=({10:F3},{11:F3},{12:F3}), Size=({13:F3},{14:F3},{15:F3})",
                        mapping.FurnitureRootName, mapping.PartName,
                        currentMesh.name,
                        currentLocalBounds.center.x, currentLocalBounds.center.y, currentLocalBounds.center.z,
                        currentLocalBounds.size.x, currentLocalBounds.size.y, currentLocalBounds.size.z,
                        mapping.TargetObjName,
                        newLocalBounds.center.x, newLocalBounds.center.y, newLocalBounds.center.z,
                        newLocalBounds.size.x, newLocalBounds.size.y, newLocalBounds.size.z));
                }

                hierarchyReport.AppendFormat(inv,
                    "  [{0}/{1}] Mevcut:'{2}' Size({3:0.00},{4:0.00},{5:0.00}) -> Yeni:'{6}.obj' Size({7:0.00},{8:0.00},{9:0.00}) | BoundsMatch:{10} | UnityVerts:{11,3} | UnityTris:{12,3}\n",
                    mapping.FurnitureRootName, mapping.PartName,
                    currentMesh.name,
                    currentLocalBounds.size.x, currentLocalBounds.size.y, currentLocalBounds.size.z,
                    mapping.TargetObjName,
                    newLocalBounds.size.x, newLocalBounds.size.y, newLocalBounds.size.z,
                    boundsMatch ? "PASS" : "DIFF",
                    targetStats.UnityVertexCount,
                    targetStats.UnityTriangleCount);
            }

            Debug.Log(hierarchyReport.ToString());

            Debug.Log(string.Format(inv,
                "=== [AŞAMA B2 - BÖLÜM 2 DOĞRULAMA ÖZETİ (SALT-OKUNUR)] ===\n" +
                "  1. Import Edilen Tekil OBJ Sayısı        : {0} / {1}\n" +
                "  2. Importer Ayarları Doğrulanan Model    : {2} / {1} (isReadable=false, materialImport=None, addCollider=false)\n" +
                "  3. Geometri/UV/Normal Doğrulanan Model   : {3} / {1} (0 Ters Normal, 0 Sıfır Alanlı Üçgen)\n" +
                "  4. 25 Tekil OBJ Toplam Unity Vertex/Tris : {4} Unity Verts | {5} Unity Tris\n" +
                "  5. Hierarchy Eşleşen Sahne Parçası       : {6} / {7}\n" +
                "  6. Mevcut Mesh ile Bounds Tam Eşleşen    : {8} / {7} (Farklı Olan: {9})\n" +
                "  7. 56 Sahne Parçası Toplam Unity Boyutu  : {10} Unity Verts | {11} Unity Tris\n" +
                "  8. Sahne / Asset Değişikliği Yapıldı Mı? : HAYIR (Salt-Okunur)",
                importPassCount, ExpectedUniqueObjNames.Length,
                importerSettingsPassCount,
                geometryNormalUvPassCount,
                uniqueUnityVertsSum, uniqueUnityTrisSum,
                matchedSceneParts, PartMappings.Length,
                matchingBoundsParts, mismatchedBoundsParts,
                sceneTotalUnityVerts, sceneTotalUnityTris));
        }

        private static Mesh LoadMeshFromModelAsset(string assetPath)
        {
            Mesh directMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (directMesh != null)
            {
                return directMesh;
            }

            UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (allAssets != null)
            {
                for (int i = 0; i < allAssets.Length; i++)
                {
                    Mesh m = allAssets[i] as Mesh;
                    if (m != null)
                    {
                        return m;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Unity 2020.3.49f1 UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh) ve Unity.Collections.NativeArray
        /// kullanarak isReadable=false (Read/Write kapalı) olan modellerin GPU/Editor mesh buffer verilerini
        /// import ayarlarını değiştirmeden salt-okunur okur.
        /// Unity'nin sol-el koordinat sisteminde CW (saat yönü) üçgen sarım kuralına göre:
        /// fn = Vector3.Cross(v1 - v0, v2 - v0) dış yüzey normalini verir ve her köşe normali (n0, n1, n2)
        /// için Vector3.Dot(n, fn) > 0 olmalıdır.
        /// </summary>
        private static void InspectMeshDataReadOnly(
            Mesh mesh,
            out int vertexCount,
            out int triangleCount,
            out bool hasValidUVs,
            out bool hasValidNormals,
            out int invertedNormalTris,
            out int degenerateTris,
            out float signedVolume)
        {
            vertexCount = 0;
            triangleCount = 0;
            hasValidUVs = false;
            hasValidNormals = false;
            invertedNormalTris = 0;
            degenerateTris = 0;
            signedVolume = 0f;

            if (mesh == null)
            {
                return;
            }

            Mesh.MeshDataArray dataArray = MeshUtility.AcquireReadOnlyMeshData(mesh);
            try
            {
                if (dataArray.Length == 0)
                {
                    return;
                }

                Mesh.MeshData data = dataArray[0];
                vertexCount = data.vertexCount;
                if (vertexCount <= 0)
                {
                    return;
                }

                bool hasNormAttr = data.HasVertexAttribute(VertexAttribute.Normal);
                bool hasUVAttr = data.HasVertexAttribute(VertexAttribute.TexCoord0);

                NativeArray<Vector3> vertices = new NativeArray<Vector3>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                NativeArray<Vector3> normals = new NativeArray<Vector3>(hasNormAttr ? vertexCount : 0, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                NativeArray<Vector2> uvs = new NativeArray<Vector2>(hasUVAttr ? vertexCount : 0, Allocator.Temp, NativeArrayOptions.UninitializedMemory);

                try
                {
                    data.GetVertices(vertices);

                    if (hasNormAttr)
                    {
                        data.GetNormals(normals);
                        hasValidNormals = true;
                        for (int i = 0; i < vertexCount; i++)
                        {
                            Vector3 n = normals[i];
                            if (float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z) || n.sqrMagnitude < 1e-6f)
                            {
                                hasValidNormals = false;
                                break;
                            }
                        }
                    }

                    if (hasUVAttr)
                    {
                        data.GetUVs(0, uvs);
                        hasValidUVs = true;
                        for (int i = 0; i < vertexCount; i++)
                        {
                            Vector2 uv = uvs[i];
                            if (float.IsNaN(uv.x) || float.IsNaN(uv.y) || float.IsInfinity(uv.x) || float.IsInfinity(uv.y))
                            {
                                hasValidUVs = false;
                                break;
                            }
                        }
                    }

                    int totalIndices = 0;
                    int subMeshCount = data.subMeshCount;
                    double vol6 = 0.0;

                    for (int s = 0; s < subMeshCount; s++)
                    {
                        SubMeshDescriptor subDesc = data.GetSubMesh(s);
                        if (subDesc.topology != MeshTopology.Triangles || subDesc.indexCount <= 0)
                        {
                            continue;
                        }

                        NativeArray<int> indices = new NativeArray<int>(subDesc.indexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                        try
                        {
                            // applyBaseVertex=true ile UInt16/UInt32 indeks formatlarını ve subDesc.baseVertex ofsetini otomatik uygular
                            data.GetIndices(indices, s, true);
                            totalIndices += indices.Length;

                            for (int t = 0; t + 2 < indices.Length; t += 3)
                            {
                                int i0 = indices[t];
                                int i1 = indices[t + 1];
                                int i2 = indices[t + 2];

                                if (i0 < 0 || i0 >= vertexCount || i1 < 0 || i1 >= vertexCount || i2 < 0 || i2 >= vertexCount)
                                {
                                    degenerateTris++;
                                    continue;
                                }

                                Vector3 v0 = vertices[i0];
                                Vector3 v1 = vertices[i1];
                                Vector3 v2 = vertices[i2];

                                Vector3 e1 = v1 - v0;
                                Vector3 e2 = v2 - v0;
                                Vector3 cross = Vector3.Cross(e1, e2);
                                float area2 = cross.magnitude;

                                if (area2 < 1e-7f)
                                {
                                    degenerateTris++;
                                    continue;
                                }

                                vol6 += Vector3.Dot(v0, cross);
                                Vector3 fn = cross / area2;

                                if (hasNormAttr)
                                {
                                    float d0 = Vector3.Dot(normals[i0], fn);
                                    float d1 = Vector3.Dot(normals[i1], fn);
                                    float d2 = Vector3.Dot(normals[i2], fn);
                                    if (d0 <= 0f || d1 <= 0f || d2 <= 0f)
                                    {
                                        invertedNormalTris++;
                                    }
                                }
                            }
                        }
                        finally
                        {
                            if (indices.IsCreated)
                            {
                                indices.Dispose();
                            }
                        }
                    }

                    triangleCount = totalIndices / 3;
                    signedVolume = (float)(vol6 / 6.0);
                }
                finally
                {
                    if (uvs.IsCreated)
                    {
                        uvs.Dispose();
                    }
                    if (normals.IsCreated)
                    {
                        normals.Dispose();
                    }
                    if (vertices.IsCreated)
                    {
                        vertices.Dispose();
                    }
                }
            }
            finally
            {
                dataArray.Dispose();
            }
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
    }
}
