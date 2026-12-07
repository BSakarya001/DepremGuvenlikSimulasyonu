using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// Aşama B2 – Bölüm 3: Doğrulanmış eşleştirme tablosuna göre yatak odasındaki 55 görsel parçanın
    /// yalnızca MeshFilter.sharedMesh referanslarını Assets/Models/Bedroom altındaki düşük poligonlu
    /// OBJ modelleriyle değiştirir (Monitor_ScreenGlass mevcut haliyle korunur).
    /// - Transform, materyal, Collider, Rigidbody, SafeZoneTrigger ve InteractableObject bileşenlerine dokunmaz.
    /// - İşlemi tek bir Unity Undo grubunda gerçekleştirir; hata durumunda otomatik rollback yapar.
    /// - Sahneyi kendiliğinden kaydetmez ve otomatik çalışmaz.
    /// </summary>
    public static class BedroomModelMeshApplicator
    {
        private const string ModelsFolder = "Assets/Models/Bedroom";
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string HouseRootName = "Environment_House_Root";
        private const string UndoGroupName = "Asama B2 - Yatak Odasi Yeni Modellerini Uygula";

        private struct FurniturePartMapping
        {
            public string FurnitureRootName;
            public string PartName;
            public string TargetObjName; // null ise mevcut mesh korunur (Monitor_ScreenGlass)

            public FurniturePartMapping(string furnitureRootName, string partName, string targetObjName)
            {
                FurnitureRootName = furnitureRootName;
                PartName = partName;
                TargetObjName = targetObjName;
            }
        }

        private struct PartResolvedTarget
        {
            public FurniturePartMapping Mapping;
            public Transform PartTransform;
            public MeshFilter PartMeshFilter;
            public MeshRenderer PartMeshRenderer;
            public Mesh OriginalMesh;
            public Mesh NewTargetMesh;
            public Vector3 SavedLocalPosition;
            public Quaternion SavedLocalRotation;
            public Vector3 SavedLocalScale;
            public Material SavedSharedMaterial;
        }

        private static readonly string[] RequiredUniqueObjNames = new string[]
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

            // 6. Monitor_Bedroom (7 görsel parça: 6 yeni OBJ + 1 korunan Cube)
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_OuterFrame", "Monitor_SlimFrame"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_BasePlate", "Monitor_Base_Sleek"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_StandNeck", "Monitor_Neck_Angled"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_SecurityStrap", "BeveledBox_Furniture"),
            new FurniturePartMapping("Monitor_Bedroom", "Desk_Keyboard_Visual", "Keyboard_Slanted"),
            new FurniturePartMapping("Monitor_Bedroom", "Desk_Mouse_Visual", "Mouse_Contoured"),
            new FurniturePartMapping("Monitor_Bedroom", "Monitor_ScreenGlass", null)
        };

        [MenuItem("Deprem Simulasyonu/Asama B2 - Yatak Odasi Yeni Modellerini Uygula (Kaydetmeden)")]
        public static void ApplyBedroomLowPolyMeshesInPlaceFromMenu()
        {
            // Koşul 7: Yalnızca Edit Mode'da ve SampleScene açıkken çalışabilir
            if (Application.isPlaying)
            {
                Debug.LogError("[BedroomModelMeshApplicator] HATA: Bu işlem Play modundayken çalıştırılamaz! İşlem durduruldu.");
                return;
            }

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError(string.Format(
                    "[BedroomModelMeshApplicator] HATA: Aktif sahne '{0}' değil (Mevcut: '{1}'). İşlem hiçbir değişiklik yapılmadan durduruldu.",
                    TargetScenePath,
                    activeScene.path));
                return;
            }

            // Koşul 4: İşlemden önce bütün hedef nesneleri, korunan bileşenleri ve 25 OBJ mesh referansını doğrula
            GameObject houseRoot = FindRootObjectInScene(activeScene, HouseRootName);
            Transform furnitureRoot = (houseRoot != null) ? houseRoot.transform.Find("Furniture_Root") : null;
            if (furnitureRoot == null)
            {
                Debug.LogError("[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI: Sahnede 'Environment_House_Root/Furniture_Root' bulunamadı! Hiçbir değişiklik yapılmadı.");
                return;
            }

            // 1. 25 OBJ modelinin tamamını yükle ve doğrula
            Dictionary<string, Mesh> loadedObjMeshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            for (int i = 0; i < RequiredUniqueObjNames.Length; i++)
            {
                string objName = RequiredUniqueObjNames[i];
                string assetPath = ModelsFolder + "/" + objName + ".obj";
                Mesh mesh = LoadMeshFromModelAsset(assetPath);
                if (mesh == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI: '{0}' mesh referansı yüklenemedi! Hiçbir değişiklik yapılmadı.",
                        assetPath));
                    return;
                }
                loadedObjMeshes[objName] = mesh;
            }

            // 2. 6 mobilya kök nesnesini ve korunan fizik/etkileşim/SafeZone bileşenlerini işlem öncesinde doğrula
            string componentVerifyError;
            if (!VerifyProtectedFurnitureComponents(furnitureRoot, out componentVerifyError))
            {
                Debug.LogError("[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI (Korunan Bileşenler): " + componentVerifyError + " Hiçbir değişiklik yapılmadı.");
                return;
            }

            // 3. 56 görsel parçanın tamamını ve eşleşmelerini işlem öncesinde çöz ve doğrula
            PartResolvedTarget[] resolvedTargets = new PartResolvedTarget[PartMappings.Length];
            List<UnityEngine.Object> undoMeshFilters = new List<UnityEngine.Object>(PartMappings.Length);

            for (int i = 0; i < PartMappings.Length; i++)
            {
                FurniturePartMapping mapping = PartMappings[i];
                Transform furnTransform = furnitureRoot.Find(mapping.FurnitureRootName);
                Transform partTransform = (furnTransform != null) ? furnTransform.Find(mapping.PartName) : null;

                if (partTransform == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI: Sahnede '{0}/{1}' görsel alt nesnesi bulunamadı! Hiçbir değişiklik yapılmadı.",
                        mapping.FurnitureRootName, mapping.PartName));
                    return;
                }

                MeshFilter mf = partTransform.GetComponent<MeshFilter>();
                MeshRenderer mr = partTransform.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterial == null)
                {
                    Debug.LogError(string.Format(
                        "[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI: '{0}/{1}' üzerinde geçerli MeshFilter.sharedMesh veya MeshRenderer.sharedMaterial bulunamadı! Hiçbir değişiklik yapılmadı.",
                        mapping.FurnitureRootName, mapping.PartName));
                    return;
                }

                Mesh targetMesh;
                if (string.IsNullOrEmpty(mapping.TargetObjName))
                {
                    // Monitor_ScreenGlass mevcut haliyle korunur
                    targetMesh = mf.sharedMesh;
                }
                else
                {
                    if (!loadedObjMeshes.TryGetValue(mapping.TargetObjName, out targetMesh) || targetMesh == null)
                    {
                        Debug.LogError(string.Format(
                            "[BedroomModelMeshApplicator] ÖN-DOĞRULAMA HATASI: '{0}/{1}' için hedef mesh '{2}' bulunamadı! Hiçbir değişiklik yapılmadı.",
                            mapping.FurnitureRootName, mapping.PartName, mapping.TargetObjName));
                        return;
                    }
                }

                PartResolvedTarget rt = new PartResolvedTarget();
                rt.Mapping = mapping;
                rt.PartTransform = partTransform;
                rt.PartMeshFilter = mf;
                rt.PartMeshRenderer = mr;
                rt.OriginalMesh = mf.sharedMesh;
                rt.NewTargetMesh = targetMesh;
                rt.SavedLocalPosition = partTransform.localPosition;
                rt.SavedLocalRotation = partTransform.localRotation;
                rt.SavedLocalScale = partTransform.localScale;
                rt.SavedSharedMaterial = mr.sharedMaterial;

                resolvedTargets[i] = rt;

                if (!string.IsNullOrEmpty(mapping.TargetObjName))
                {
                    undoMeshFilters.Add(mf);
                }
            }

            // Koşul 6: Tek bir Unity Undo grubu başlat ve hata durumunda tüm değişiklikleri geri al
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoGroupName);
            int undoGroupIndex = Undo.GetCurrentGroup();

            try
            {
                Undo.RecordObjects(undoMeshFilters.ToArray(), UndoGroupName);

                int updatedMeshCount = 0;
                int preservedMeshCount = 0;

                for (int i = 0; i < resolvedTargets.Length; i++)
                {
                    PartResolvedTarget rt = resolvedTargets[i];
                    if (string.IsNullOrEmpty(rt.Mapping.TargetObjName))
                    {
                        preservedMeshCount++;
                        continue;
                    }

                    rt.PartMeshFilter.sharedMesh = rt.NewTargetMesh;
                    EditorUtility.SetDirty(rt.PartMeshFilter);
                    updatedMeshCount++;
                }

                // İşlem sonrası bütün Transform, materyal, Collider, Rigidbody, SafeZoneTrigger ve InteractableObject bileşenlerinin
                // %100 korunduğunu doğrula; herhangi bir sapma varsa istisna fırlatarak rollback tetikle
                for (int i = 0; i < resolvedTargets.Length; i++)
                {
                    PartResolvedTarget rt = resolvedTargets[i];
                    if (rt.PartTransform.localPosition != rt.SavedLocalPosition ||
                        rt.PartTransform.localRotation != rt.SavedLocalRotation ||
                        rt.PartTransform.localScale != rt.SavedLocalScale)
                    {
                        throw new InvalidOperationException(string.Format(
                            "Transform değişmezlik hatası: '{0}/{1}' Transform değerleri değişti!",
                            rt.Mapping.FurnitureRootName, rt.Mapping.PartName));
                    }

                    if (rt.PartMeshRenderer.sharedMaterial != rt.SavedSharedMaterial)
                    {
                        throw new InvalidOperationException(string.Format(
                            "Materyal değişmezlik hatası: '{0}/{1}' sharedMaterial referansı değişti!",
                            rt.Mapping.FurnitureRootName, rt.Mapping.PartName));
                    }

                    if (rt.PartMeshFilter.sharedMesh != rt.NewTargetMesh)
                    {
                        throw new InvalidOperationException(string.Format(
                            "Mesh atama hatası: '{0}/{1}' MeshFilter.sharedMesh beklenen hedefe eşit değil!",
                            rt.Mapping.FurnitureRootName, rt.Mapping.PartName));
                    }
                }

                string postCompError;
                if (!VerifyProtectedFurnitureComponents(furnitureRoot, out postCompError))
                {
                    throw new InvalidOperationException("Korunan bileşen doğrulama hatası: " + postCompError);
                }

                Undo.CollapseUndoOperations(undoGroupIndex);
                SceneView.RepaintAll();

                // Koşul 9: Değiştirilen mesh referanslarını, korunan bileşenleri ve toplam üçgen sayısını Console'da raporla
                CultureInfo inv = CultureInfo.InvariantCulture;
                int totalAppliedVerts = 0;
                int totalAppliedTris = 0;
                StringBuilder detailLog = new StringBuilder();
                detailLog.AppendLine("[BedroomModelMeshApplicator] 56 Yatak Odası Görsel Parçası Mesh Güncelleme Detayları:");

                for (int i = 0; i < resolvedTargets.Length; i++)
                {
                    PartResolvedTarget rt = resolvedTargets[i];
                    int vCount, tCount;
                    GetMeshVertAndTriCountReadOnly(rt.PartMeshFilter.sharedMesh, out vCount, out tCount);
                    totalAppliedVerts += vCount;
                    totalAppliedTris += tCount;

                    string actionLabel = string.IsNullOrEmpty(rt.Mapping.TargetObjName) ? "KORUNDU (Cube)" : "GUNCELLENDI   ";
                    detailLog.AppendFormat(inv,
                        "  #{0,2} [{1}] {2}/{3,-25} : '{4}' -> '{5}' | Mat: '{6}' | UnityVerts: {7,3} | UnityTris: {8,3}\n",
                        i + 1,
                        actionLabel,
                        rt.Mapping.FurnitureRootName,
                        rt.Mapping.PartName,
                        rt.OriginalMesh != null ? rt.OriginalMesh.name : "null",
                        rt.PartMeshFilter.sharedMesh != null ? rt.PartMeshFilter.sharedMesh.name : "null",
                        rt.SavedSharedMaterial != null ? rt.SavedSharedMaterial.name : "null",
                        vCount,
                        tCount);
                }

                Debug.Log(detailLog.ToString());

                Debug.Log(string.Format(inv,
                    "=== [AŞAMA B2 - BÖLÜM 3: YATAK ODASI YENİ MODELLERİ UYGULANDI (KAYDEDİLMEDİ)] ===\n" +
                    "  1. Güncellenen Görsel Parça Sayısı       : {0} / 56 (Yeni OBJ Mesh Atandı)\n" +
                    "  2. Mevcut Haliyle Korunan Görsel Parça   : {1} / 56 (Monitor_ScreenGlass -> Cube)\n" +
                    "  3. Sahne Toplam Unity Vertex / Üçgen     : {2} Unity Verts | {3} Unity Tris\n" +
                    "  4. Transform ve Materyal Değişmezliği    : DOĞRULANDI (56 / 56 Parçada Sıfır Değişiklik)\n" +
                    "  5. Korunan Fizik & Etkileşim Bileşenleri : DOĞRULANDI (Desk 5 BoxCollider + SafeZoneTrigger[Layer 2], Wardrobe & Monitor BoxCollider + Rigidbody[isKinematic] + InteractableObject, Bed 2 BoxCollider, Nightstand & Chair BoxCollider)\n" +
                    "  6. Unity Undo Grubu                      : '{4}' (Tek Ctrl+Z ile geri alınabilir)\n" +
                    "  7. Sahne Kayıt Durumu                    : KAYDEDİLMEDİ (Görsel kontrolünüz bekleniyor)",
                    updatedMeshCount,
                    preservedMeshCount,
                    totalAppliedVerts,
                    totalAppliedTris,
                    UndoGroupName));
            }
            catch (Exception ex)
            {
                // Hata durumunda yapılan tüm mesh atamalarını orijinal referanslarına döndür ve Undo grubunu geri al
                for (int i = 0; i < resolvedTargets.Length; i++)
                {
                    if (resolvedTargets[i].PartMeshFilter != null && resolvedTargets[i].OriginalMesh != null)
                    {
                        resolvedTargets[i].PartMeshFilter.sharedMesh = resolvedTargets[i].OriginalMesh;
                    }
                }
                Undo.RevertAllDownToGroup(undoGroupIndex);
                SceneView.RepaintAll();

                Debug.LogError("[BedroomModelMeshApplicator] HATA OLUŞTU, TÜM DEĞİŞİKLİKLER GERİ ALINDI (ROLLBACK): " + ex.Message);
            }
        }

        private static bool VerifyProtectedFurnitureComponents(Transform furnitureRoot, out string error)
        {
            error = string.Empty;

            // 1. Desk_Bedroom: 5 katı BoxCollider + 1 SafeZoneTrigger_Bedroom (Layer 2 Ignore Raycast, isTrigger=true, SafeZoneTrigger)
            Transform desk = furnitureRoot.Find("Desk_Bedroom");
            if (desk == null)
            {
                error = "Desk_Bedroom bulunamadı.";
                return false;
            }

            Transform safeZoneTr = desk.Find("SafeZoneTrigger_Bedroom");
            if (safeZoneTr == null || safeZoneTr.gameObject.layer != 2)
            {
                error = "SafeZoneTrigger_Bedroom bulunamadı veya Layer 2 (Ignore Raycast) üzerinde değil.";
                return false;
            }

            BoxCollider safeZoneCol = safeZoneTr.GetComponent<BoxCollider>();
            SafeZoneTrigger safeZoneComp = safeZoneTr.GetComponent<SafeZoneTrigger>();
            if (safeZoneCol == null || !safeZoneCol.isTrigger || safeZoneComp == null)
            {
                error = "SafeZoneTrigger_Bedroom üzerindeki BoxCollider (isTrigger=true) veya SafeZoneTrigger bileşeni eksik.";
                return false;
            }

            BoxCollider[] deskColliders = desk.GetComponentsInChildren<BoxCollider>(true);
            int deskSolidCount = 0;
            int deskTriggerCount = 0;
            for (int i = 0; i < deskColliders.Length; i++)
            {
                if (deskColliders[i].isTrigger) deskTriggerCount++;
                else deskSolidCount++;
            }
            if (deskSolidCount != 5 || deskTriggerCount != 1)
            {
                error = string.Format("Desk_Bedroom collider sayıları hatalı (Katı={0}, Trigger={1}; Beklenen: 5 ve 1).", deskSolidCount, deskTriggerCount);
                return false;
            }

            // 2. Wardrobe_Bedroom ve Monitor_Bedroom: Layer 0, BoxCollider (!isTrigger), Rigidbody (isKinematic=true), InteractableObject
            string[] interactableNames = new string[] { "Wardrobe_Bedroom", "Monitor_Bedroom" };
            for (int i = 0; i < interactableNames.Length; i++)
            {
                Transform t = furnitureRoot.Find(interactableNames[i]);
                if (t == null)
                {
                    error = interactableNames[i] + " bulunamadı.";
                    return false;
                }
                BoxCollider bc = t.GetComponent<BoxCollider>();
                Rigidbody rb = t.GetComponent<Rigidbody>();
                InteractableObject io = t.GetComponent<InteractableObject>();
                if (bc == null || bc.isTrigger || rb == null || !rb.isKinematic || io == null)
                {
                    error = interactableNames[i] + " üzerinde BoxCollider(!isTrigger), Rigidbody(isKinematic=true) veya InteractableObject eksik.";
                    return false;
                }
            }

            // 3. Bed_Main: Kök BoxCollider + Headboard_Collider BoxCollider
            Transform bed = furnitureRoot.Find("Bed_Main");
            Transform hbColTr = (bed != null) ? bed.Find("Headboard_Collider") : null;
            if (bed == null || bed.GetComponent<BoxCollider>() == null || hbColTr == null || hbColTr.GetComponent<BoxCollider>() == null)
            {
                error = "Bed_Main veya Headboard_Collider üzerindeki BoxCollider eksik.";
                return false;
            }

            // 4. Nightstand_Bedroom ve Chair_Bedroom: Kök BoxCollider
            string[] staticColliderNames = new string[] { "Nightstand_Bedroom", "Chair_Bedroom" };
            for (int i = 0; i < staticColliderNames.Length; i++)
            {
                Transform t = furnitureRoot.Find(staticColliderNames[i]);
                BoxCollider bc = (t != null) ? t.GetComponent<BoxCollider>() : null;
                if (t == null || bc == null || bc.isTrigger)
                {
                    error = staticColliderNames[i] + " üzerinde katı BoxCollider eksik.";
                    return false;
                }
            }

            return true;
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

        private static void GetMeshVertAndTriCountReadOnly(Mesh mesh, out int vertexCount, out int triangleCount)
        {
            vertexCount = 0;
            triangleCount = 0;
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
                int totalIndices = 0;
                int subMeshCount = data.subMeshCount;
                for (int s = 0; s < subMeshCount; s++)
                {
                    SubMeshDescriptor subDesc = data.GetSubMesh(s);
                    if (subDesc.topology == MeshTopology.Triangles)
                    {
                        totalIndices += subDesc.indexCount;
                    }
                }
                triangleCount = totalIndices / 3;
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
