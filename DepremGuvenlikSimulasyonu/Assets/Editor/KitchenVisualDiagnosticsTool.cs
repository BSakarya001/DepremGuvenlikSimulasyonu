using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DepremSimulasyonu.EditorTools
{
    /// <summary>
    /// Tek tiklamali gecici mutfak gorsel A/B teshis araci (Unity 2020.3.49f1 Built-in RP).
    /// - Sahneyi, modelleri, materyalleri ve proje ayarlarini kalici olarak degistirmez / kaydetmez.
    /// - Normal, Golgesiz (NoShadows), Unlit ve MSAA 1x karsilastirma goruntulerini (maks. 1280x720)
    ///   Assets disindaki ayri bir teshis klasorune kaydeder ve tum gecici degisiklikleri finally blogunda geri yukler.
    /// </summary>
    public static class KitchenVisualDiagnosticsTool
    {
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;

        [MenuItem("Deprem Simulasyonu/Mutfak Gorsel Teshis")]
        public static void RunKitchenVisualDiagnostics()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Mutfak Gorsel Teshis", "Lutfen teshisi Edit Mode'da (Play Mode kapaliyken) calistirin.", "Tamam");
                return;
            }

            Camera cam = FindDiagnosticCamera();
            if (cam == null)
            {
                Debug.LogError("[KitchenVisualDiagnostics] Sahnede aktif bir kamera bulunamadi.");
                return;
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string outDir = Path.Combine(projectRoot, "Diagnostics_Kitchen_AB_" + stamp);
            Directory.CreateDirectory(outDir);

            // Geri yuklenecek orijinal durumlar
            Vector3 origCamPos = cam.transform.position;
            Quaternion origCamRot = cam.transform.rotation;
            float origCamFov = cam.fieldOfView;
            RenderTexture origCamTarget = cam.targetTexture;
            RenderTexture origActiveRt = RenderTexture.active;

            List<Light> allLights = new List<Light>(UnityEngine.Object.FindObjectsOfType<Light>());
            Dictionary<Light, LightShadows> origLightShadows = new Dictionary<Light, LightShadows>(allLights.Count);
            for (int i = 0; i < allLights.Count; i++)
            {
                if (allLights[i] != null) origLightShadows[allLights[i]] = allLights[i].shadows;
            }

            Dictionary<MeshRenderer, Material[]> origRendererMats = new Dictionary<MeshRenderer, Material[]>();
            List<Material> tempUnlitMats = new List<Material>();
            RenderTexture rtMsaa = null;
            RenderTexture rtNoMsaa = null;

            StringBuilder report = new StringBuilder(4096);
            CultureInfo inv = CultureInfo.InvariantCulture;

            try
            {
                report.AppendLine("=== MUTFAK GORSEL A/B TESHIS RAPORU ===");
                report.AppendLine("Tarih: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv));
                report.AppendLine("Cikti Klasoru: " + outDir);
                report.AppendLine();

                // 1. KAMERA, COZUNURLUK, MSAA, RENDER PATH VE DERINLIK HASSASIYETI
                WriteCameraAndQualityReport(report, cam, inv);

                // 2. GEOMETRIK CAKISMA VE SINIR DENETIMI (Salt okunur)
                WriteKitchenGeometryAudit(report, inv);

                // 3. SIRALI A/B GORUNTU YAKALAMA (Ayni sabit mutfak kamera acisi, 1280x720)
                // Mutfak dolaplari, firin, buzdolabi, kulplar ve bati penceresini tek karede goren aci:
                Vector3 diagPos = new Vector3(-1.85f, 1.48f, -1.15f);
                Vector3 diagTarget = new Vector3(-4.10f, 1.15f, -2.05f);
                cam.transform.position = diagPos;
                cam.transform.rotation = Quaternion.LookRotation((diagTarget - diagPos).normalized, Vector3.up);
                cam.fieldOfView = 55f;

                int msaaLevel = Mathf.Max(1, QualitySettings.antiAliasing);
                rtMsaa = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
                rtMsaa.antiAliasing = msaaLevel;
                rtMsaa.Create();

                // A) NORMAL GORUNTU (Mevcut isik, golge, Standard materyal, aktif MSAA)
                CaptureCameraToPng(cam, rtMsaa, Path.Combine(outDir, "01_Normal_1280x720.png"));
                report.AppendLine("[CAPTURE] 01_Normal_1280x720.png kaydedildi (MSAA=" + msaaLevel + "x, mevcut golgeler + Standard).");

                // B) GOLGESIZ GORUNTU (Tum isiklar gecici NoShadows)
                for (int i = 0; i < allLights.Count; i++)
                {
                    if (allLights[i] != null) allLights[i].shadows = LightShadows.None;
                }
                CaptureCameraToPng(cam, rtMsaa, Path.Combine(outDir, "02_NoShadows_1280x720.png"));
                report.AppendLine("[CAPTURE] 02_NoShadows_1280x720.png kaydedildi (Tum isiklar LightShadows.None).");

                // Isiklari eski haline dondur (Unlit testinde gereksiz degisiklik kalmasin)
                foreach (KeyValuePair<Light, LightShadows> kv in origLightShadows)
                {
                    if (kv.Key != null) kv.Key.shadows = kv.Value;
                }

                // C) GECICI UNLIT MATERYALLI GORUNTU (Shader/normal/isik etkisini sifirlar)
                Shader unlitShader = Shader.Find("Unlit/Color");
                if (unlitShader != null)
                {
                    ApplyTemporaryUnlitToKitchen(unlitShader, origRendererMats, tempUnlitMats);
                    CaptureCameraToPng(cam, rtMsaa, Path.Combine(outDir, "03_Unlit_1280x720.png"));
                    report.AppendLine("[CAPTURE] 03_Unlit_1280x720.png kaydedildi (Gecici Unlit/Color materyal, " + origRendererMats.Count + " renderer).");
                }
                else
                {
                    report.AppendLine("[UYARI] Unlit/Color shader bulunamadi, 03_Unlit atlandi.");
                }

                // Gecici Unlit materyalleri hemen geri yukle
                RestoreRendererMaterials(origRendererMats);

                // D) MSAA 1x (KAPALI) KARSILASTIRMA GORUNTUSU (Normal isik + MSAA kapali)
                rtNoMsaa = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
                rtNoMsaa.antiAliasing = 1;
                rtNoMsaa.Create();
                CaptureCameraToPng(cam, rtNoMsaa, Path.Combine(outDir, "04_Normal_MSAA1x_1280x720.png"));
                report.AppendLine("[CAPTURE] 04_Normal_MSAA1x_1280x720.png kaydedildi (MSAA=1x karsilastirma).");

                string reportPath = Path.Combine(outDir, "Diagnostics_Report.txt");
                File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));

                Debug.Log("[KitchenVisualDiagnostics] Teshis tamamlandi!\nKlasor: " + outDir + "\n" + report.ToString());
                EditorUtility.RevealInFinder(reportPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[KitchenVisualDiagnostics] Teshis sirasinda hata olustu (tum ayarlar geri yukleniyor): " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                // TUM GECICI AYARLARI GARANTILI GERI YUKLE
                RestoreRendererMaterials(origRendererMats);

                for (int i = 0; i < tempUnlitMats.Count; i++)
                {
                    if (tempUnlitMats[i] != null) UnityEngine.Object.DestroyImmediate(tempUnlitMats[i]);
                }
                tempUnlitMats.Clear();

                foreach (KeyValuePair<Light, LightShadows> kv in origLightShadows)
                {
                    if (kv.Key != null) kv.Key.shadows = kv.Value;
                }

                if (cam != null)
                {
                    cam.targetTexture = origCamTarget;
                    cam.transform.position = origCamPos;
                    cam.transform.rotation = origCamRot;
                    cam.fieldOfView = origCamFov;
                }

                RenderTexture.active = origActiveRt;

                if (rtMsaa != null)
                {
                    rtMsaa.Release();
                    UnityEngine.Object.DestroyImmediate(rtMsaa);
                }
                if (rtNoMsaa != null)
                {
                    rtNoMsaa.Release();
                    UnityEngine.Object.DestroyImmediate(rtNoMsaa);
                }
            }
        }

        private static Camera FindDiagnosticCamera()
        {
            if (Camera.main != null) return Camera.main;
            Camera[] cams = UnityEngine.Object.FindObjectsOfType<Camera>();
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].enabled) return cams[i];
            }
            return (cams.Length > 0) ? cams[0] : null;
        }

        private static void CaptureCameraToPng(Camera cam, RenderTexture rt, string filePath)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void ApplyTemporaryUnlitToKitchen(
            Shader unlitShader,
            Dictionary<MeshRenderer, Material[]> origMap,
            List<Material> createdMats)
        {
            GameObject house = GameObject.Find("Environment_House_Root");
            Transform furn = (house != null) ? house.transform.Find("Furniture_Root") : null;
            if (furn == null) return;

            string[] kitchenRoots = new string[]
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
                "StageC_Kitchen_Details_Root"
            };

            Dictionary<Color32, Material> matCache = new Dictionary<Color32, Material>();

            for (int r = 0; r < kitchenRoots.Length; r++)
            {
                Transform rootTr = furn.Find(kitchenRoots[r]);
                if (rootTr == null) continue;
                MeshRenderer[] mrs = rootTr.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    MeshRenderer mr = mrs[i];
                    if (mr == null || origMap.ContainsKey(mr)) continue;
                    // Cam ve temas golgelerini atla (seffaf yuzeyler)
                    if (mr.gameObject.layer == 2 || mr.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    Material[] origShared = mr.sharedMaterials;
                    origMap[mr] = origShared;

                    Material[] unlitArr = new Material[origShared.Length];
                    for (int m = 0; m < origShared.Length; m++)
                    {
                        Color c = (origShared[m] != null && origShared[m].HasProperty("_Color"))
                            ? origShared[m].color
                            : Color.gray;
                        Color32 key = c;
                        Material uMat;
                        if (!matCache.TryGetValue(key, out uMat))
                        {
                            uMat = new Material(unlitShader);
                            uMat.color = c;
                            matCache[key] = uMat;
                            createdMats.Add(uMat);
                        }
                        unlitArr[m] = uMat;
                    }
                    mr.sharedMaterials = unlitArr;
                }
            }
        }

        private static void RestoreRendererMaterials(Dictionary<MeshRenderer, Material[]> origMap)
        {
            foreach (KeyValuePair<MeshRenderer, Material[]> kv in origMap)
            {
                if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            }
            origMap.Clear();
        }

        private static void WriteCameraAndQualityReport(StringBuilder sb, Camera cam, CultureInfo inv)
        {
            int qIdx = QualitySettings.GetQualityLevel();
            string qName = (qIdx >= 0 && qIdx < QualitySettings.names.Length) ? QualitySettings.names[qIdx] : qIdx.ToString(inv);

            sb.AppendLine("--- 1. KAMERA, COZUNURLUK, MSAA VE DERINLIK HASSASIYETI ---");
            sb.AppendFormat(inv, "GPU                        : {0}\n", SystemInfo.graphicsDeviceName);
            sb.AppendFormat(inv, "Aktif Kalite Profili       : {0} (index={1})\n", qName, qIdx);
            sb.AppendFormat(inv, "QualitySettings.antiAlias  : {0}x\n", QualitySettings.antiAliasing);
            sb.AppendFormat(inv, "QualitySettings.shadows    : {0} | Res={1} | Cascades={2} | Dist={3:F1}m\n",
                QualitySettings.shadows, QualitySettings.shadowResolution, QualitySettings.shadowCascades, QualitySettings.shadowDistance);
            sb.AppendFormat(inv, "Editor DPI Scale           : {0:F2}x\n", EditorGUIUtility.pixelsPerPoint);
            sb.AppendFormat(inv, "Kamera                     : {0} | Pos={1} | FOV={2:F1}\n", cam.name, cam.transform.position, cam.fieldOfView);
            sb.AppendFormat(inv, "Kamera Render Cozunurlugu  : {0}x{1} (Teshis yakalama: {2}x{3})\n", cam.pixelWidth, cam.pixelHeight, CaptureWidth, CaptureHeight);
            sb.AppendFormat(inv, "Kamera RenderingPath       : requested={0} | actual={1}\n", cam.renderingPath, cam.actualRenderingPath);
            sb.AppendFormat(inv, "Kamera AllowMSAA / HDR     : AllowMSAA={0} | AllowHDR={1} | DepthMode={2}\n", cam.allowMSAA, cam.allowHDR, cam.depthTextureMode);
            sb.AppendFormat(inv, "Clip Planes (Near / Far)   : Near={0:F3}m | Far={1:F1}m (Oran={2:F0}:1)\n",
                cam.nearClipPlane, cam.farClipPlane, cam.farClipPlane / Mathf.Max(0.0001f, cam.nearClipPlane));

            // 24-bit derinlik tamponu hassasiyeti ve 6mm derzin 1280x720'deki piksel genisligi
            float tanHalfFov = Mathf.Tan(55f * 0.5f * Mathf.Deg2Rad);
            float[] dists = new float[] { 1.5f, 3.0f, 5.0f };
            for (int i = 0; i < dists.Length; i++)
            {
                float d = dists[i];
                float worldH = 2f * d * tanHalfFov;
                float mmPerPx = (worldH / CaptureHeight) * 1000f;
                float seam6mmPx = 6.0f / mmPerPx;
                float depthStepMm = ((d * d) / (cam.nearClipPlane * 16777215f)) * 1000f;
                sb.AppendFormat(inv, "  Mesafe {0:F1}m -> 1px={1:F2}mm | 6mm derz={2:F2}px | 24-bit depth adimi~{3:F4}mm\n",
                    d, mmPerPx, seam6mmPx, depthStepMm);
            }

            GameObject sunGo = GameObject.Find("Directional Light");
            Light sun = (sunGo != null) ? sunGo.GetComponent<Light>() : null;
            if (sun != null)
            {
                sb.AppendFormat(inv, "Directional Light          : shadows={0} | bias={1:F4} | normalBias={2:F3} | strength={3:F2} | rot={4}\n",
                    sun.shadows, sun.shadowBias, sun.shadowNormalBias, sun.shadowStrength, sun.transform.eulerAngles);
            }
            sb.AppendLine();
        }

        private static void WriteKitchenGeometryAudit(StringBuilder sb, CultureInfo inv)
        {
            sb.AppendLine("--- 2. MUTFAK GEOMETRIK CAKISMA VE SINIR DENETIMI ---");
            GameObject house = GameObject.Find("Environment_House_Root");
            Transform furn = (house != null) ? house.transform.Find("Furniture_Root") : null;
            Transform walls = (house != null) ? house.transform.Find("Walls_Root") : null;
            if (furn == null)
            {
                sb.AppendLine("[HATA] Furniture_Root bulunamadi!");
                return;
            }

            Transform lowerW = furn.Find("Kitchen_LowerCabinets_West");
            Transform lowerS = furn.Find("Kitchen_LowerCabinets_South");
            Transform upperW = furn.Find("Kitchen_UpperCabinet_West");
            Transform upperSL = furn.Find("Kitchen_UpperCabinet_SouthLeft");
            Transform fridge = furn.Find("Refrigerator_Kitchen");
            Transform details = furn.Find("StageC_Kitchen_Details_Root");
            Transform winRoot = (details != null) ? details.Find("Window_Assembly_Kitchen") : null;

            // Kritik ciftlerin gercek sahne Bounds karsilastirmasi
            CheckPair(sb, inv, "Tezgah L-Kose (WestCounter_South vs SouthCounter_Top)",
                FindRenderer(lowerW, "WestCounter_South"), FindRenderer(lowerS, "SouthCounter_Top"));
            CheckPair(sb, inv, "Evye vs Alt Govde (Kitchen_Sink_Basin vs WestBase_Carcass_UnderSink)",
                FindRenderer(lowerW, "Kitchen_Sink_Basin"), FindRenderer(lowerW, "WestBase_Carcass_UnderSink"));
            CheckPair(sb, inv, "Firin Panel vs Kapak (Oven_ControlPanel vs Oven_DoorFrame)",
                FindRenderer(lowerS, "Oven_ControlPanel"), FindRenderer(lowerS, "Oven_DoorFrame"));
            CheckPair(sb, inv, "Firin Kapak vs Cam (Oven_DoorFrame vs Oven_DoorGlass)",
                FindRenderer(lowerS, "Oven_DoorFrame"), FindRenderer(lowerS, "Oven_DoorGlass"));
            CheckPair(sb, inv, "Firin Arka Nis vs Govde (Oven_BackCavity vs SouthBase_Carcass)",
                FindRenderer(lowerS, "Oven_BackCavity"), FindRenderer(lowerS, "SouthBase_Carcass"));
            CheckPair(sb, inv, "Buzdolabi Ust Kapak vs Govde (Fridge_Door_Upper_V3 vs Fridge_MainBody)",
                FindRenderer(fridge, "Fridge_Door_Upper_V3"), FindRenderer(fridge, "Fridge_MainBody"));
            CheckPair(sb, inv, "Buzdolabi Ust vs Alt Kapak (Fridge_Door_Upper_V3 vs Fridge_Door_Lower_V3)",
                FindRenderer(fridge, "Fridge_Door_Upper_V3"), FindRenderer(fridge, "Fridge_Door_Lower_V3"));
            CheckPair(sb, inv, "Ust Dolap Kose (UpperWest Door_S vs UpperSouthLeft Carcass)",
                FindRenderer(upperW, "Kitchen_UpperCabinet_West_Door_S"), FindRenderer(upperSL, "Kitchen_UpperCabinet_SouthLeft_Carcass"));
            CheckPair(sb, inv, "Pencere Denizlik vs Seramik (Window_Sill_Ledge vs WestBacksplash_UnderWindow)",
                FindRenderer(winRoot, "Window_Sill_Ledge"), FindRenderer(lowerW, "WestBacksplash_UnderWindow"));
            CheckPair(sb, inv, "Pencere Sol Kasa vs Bati Duvar (Window_OuterCasing_Left vs Wall_Outer_West_KitchenSouth)",
                FindRenderer(winRoot, "Window_OuterCasing_Left"), FindRenderer(walls, "Wall_Outer_West_KitchenSouth"));
            CheckPair(sb, inv, "Pencere Sol Kanat vs Orta Kayit (Window_Casement_Sash_Left vs Window_Center_Mullion)",
                FindRenderer(winRoot, "Window_Casement_Sash_Left"), FindRenderer(winRoot, "Window_Center_Mullion"));

            // Mukerrer pozisyon taramasi (ayni konumda <2mm mesafeli renderer var mi?)
            int dupCount = 0;
            List<MeshRenderer> kitchenMrs = new List<MeshRenderer>();
            string[] roots = new string[]
            {
                "Kitchen_LowerCabinets_West", "Kitchen_LowerCabinets_South", "Kitchen_UpperCabinet_West",
                "Kitchen_UpperCabinet_SouthLeft", "Kitchen_UpperCabinet_SouthRight", "Refrigerator_Kitchen",
                "RangeHood_Kitchen", "StageC_Kitchen_Details_Root"
            };
            for (int r = 0; r < roots.Length; r++)
            {
                Transform tr = furn.Find(roots[r]);
                if (tr != null) kitchenMrs.AddRange(tr.GetComponentsInChildren<MeshRenderer>(true));
            }
            for (int i = 0; i < kitchenMrs.Count; i++)
            {
                for (int j = i + 1; j < kitchenMrs.Count; j++)
                {
                    Bounds bi = kitchenMrs[i].bounds;
                    Bounds bj = kitchenMrs[j].bounds;
                    if (Vector3.Distance(bi.center, bj.center) < 0.002f && Vector3.Distance(bi.size, bj.size) < 0.002f)
                    {
                        dupCount++;
                        sb.AppendFormat(inv, "  [MUKERRER] {0} == {1} (center={2}, size={3})\n",
                            kitchenMrs[i].name, kitchenMrs[j].name, bi.center, bi.size);
                    }
                }
            }
            sb.AppendFormat(inv, "  Mukerrer ayni konum/boyut renderer sayisi: {0}\n", dupCount);
            sb.AppendFormat(inv, "  Kitchen_WallFinish_Root mevcut mu?        : {0}\n",
                (details != null && details.Find("Kitchen_WallFinish_Root") != null) ? "EVET (ESKI)" : "HAYIR (TEMIZ)");
            sb.AppendLine();
        }

        private static MeshRenderer FindRenderer(Transform parent, string childName)
        {
            if (parent == null) return null;
            Transform t = parent.Find(childName);
            return (t != null) ? t.GetComponent<MeshRenderer>() : null;
        }

        private static void CheckPair(StringBuilder sb, CultureInfo inv, string label, MeshRenderer a, MeshRenderer b)
        {
            if (a == null || b == null)
            {
                sb.AppendFormat(inv, "  [EKSIK] {0} (a={1}, b={2})\n", label, a != null ? a.name : "null", b != null ? b.name : "null");
                return;
            }
            Bounds ba = a.bounds;
            Bounds bb = b.bounds;
            float ox = Mathf.Min(ba.max.x, bb.max.x) - Mathf.Max(ba.min.x, bb.min.x);
            float oy = Mathf.Min(ba.max.y, bb.max.y) - Mathf.Max(ba.min.y, bb.min.y);
            float oz = Mathf.Min(ba.max.z, bb.max.z) - Mathf.Max(ba.min.z, bb.min.z);
            bool overlaps = (ox > 0.0005f && oy > 0.0005f && oz > 0.0005f);
            float minSepMm = Mathf.Max(Mathf.Max(-ox, -oy), -oz) * 1000f;
            if (overlaps)
            {
                sb.AppendFormat(inv, "  [CAKISMA!] {0} -> ortusme=({1:F1}mm, {2:F1}mm, {3:F1}mm)\n",
                    label, ox * 1000f, oy * 1000f, oz * 1000f);
            }
            else
            {
                sb.AppendFormat(inv, "  [TEMIZ]    {0} -> en yakin ayrim={1:F1}mm\n", label, Mathf.Max(0f, minSepMm));
            }
        }
    }
}
