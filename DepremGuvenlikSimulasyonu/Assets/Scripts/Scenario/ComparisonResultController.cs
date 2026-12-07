using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// 1. Deneyim Sonuç Ekranı ("İkinci Deneyime Geç") ve 2. Deneyim sonrası
    /// Nihai Yan Yana Karşılaştırma Ekranı ("Tekrar Oyna") arayüzlerini yönetir.
    /// </summary>
    public class ComparisonResultController : MonoBehaviour
    {
        private const string Stage1PanelName = "Stage1ResultOverlay";
        private const string FinalPanelName = "FinalComparisonOverlay";

        private GameObject stage1Overlay;
        private Text stage1BodyText;

        private GameObject finalOverlay;
        private Text finalLeftColText;
        private Text finalRightColText;
        private Text finalFeedbackText;
        private Text finalScoreHeaderText;

        private Font uiFont;
        private bool uiBuilt;

        private void Start()
        {
            EnsureUiBuilt();
            HideAllResultPanels();
        }

        public void HideAllResultPanels()
        {
            if (stage1Overlay != null && stage1Overlay.activeSelf) stage1Overlay.SetActive(false);
            if (finalOverlay != null && finalOverlay.activeSelf) finalOverlay.SetActive(false);
        }

        public void ShowFirstExperienceSummary(EarthquakeExperienceResult res)
        {
            if (!uiBuilt) EnsureUiBuilt();
            if (stage1Overlay == null || res == null) return;

            HideAllResultPanels();

            string protectionDesc = DescribeProtection(res);
            string riskSummary = res.ToppledOrFallenCount > 0
                ? string.Format("{0} sabitlenmemiş eşya devrildi veya düştü", res.ToppledOrFallenCount)
                : "Bazı eşyalar sarsıntıda yer değiştirdi";

            if (res.ExposedToDangerZone)
            {
                riskSummary += "; sarsıntı sırasında tehlikeli alana maruz kalındı.";
            }
            else
            {
                riskSummary += ".";
            }

            if (stage1BodyText != null)
            {
                stage1BodyText.text = string.Format(
                    "<b>Devrilen veya Düşen Eşya Sayısı:</b>  {0}\n" +
                    "<b>Yer Değiştiren Eşya Sayısı:</b>  {1}\n" +
                    "<b>Korunma Davranışı:</b>  {2}\n" +
                    "<b>Tespit Edilen Güvenlik Riskleri:</b>  {3}\n" +
                    "<b>Tahliye Durumu:</b>  {4}\n\n" +
                    "<color=#A8D4F5><b>Eğitim Mesajı:</b>\n" +
                    "Depremi engelleyemeyiz; ancak doğru hazırlık yaparak sabitlenmemiş mobilyaların ve düşen eşyaların oluşturduğu riskleri azaltabiliriz.</color>",
                    res.ToppledOrFallenCount,
                    res.DisplacedObjectCount,
                    protectionDesc,
                    riskSummary,
                    res.EvacuationCompleted ? "Sarsıntı sonrası tahliye tamamlandı" : "Tamamlanmadı");
            }

            stage1Overlay.SetActive(true);
        }

        public void ShowFinalComparison(EarthquakeExperienceResult first, EarthquakeExperienceResult second)
        {
            if (!uiBuilt) EnsureUiBuilt();
            if (finalOverlay == null || second == null) return;

            HideAllResultPanels();

            if (finalScoreHeaderText != null)
            {
                finalScoreHeaderText.text = string.Format("TOPLAM GÜVENLİK PUANI:  <b>{0} / 100</b>", second.TotalScore);
            }

            if (finalLeftColText != null)
            {
                finalLeftColText.text = first != null
                    ? BuildColumnSummary("1. DENEYİM (HAZIRLIKSIZ)", first, false)
                    : "<b>1. DENEYİM (HAZIRLIKSIZ)</b>\nKayıt bulunamadı.";
            }

            if (finalRightColText != null)
            {
                finalRightColText.text = BuildColumnSummary("2. DENEYİM (HAZIRLIKLI)", second, true);
            }

            if (finalFeedbackText != null)
            {
                StringBuilder sb = new StringBuilder();
                if (first != null && second.ToppledOrFallenCount < first.ToppledOrFallenCount)
                {
                    int reduced = first.ToppledOrFallenCount - second.ToppledOrFallenCount;
                    sb.AppendFormat(
                        "<color=#7DE29B><b>Gözlemlenen Risk Azalması:</b></color> Devrilen/düşen eşya sayısı {0} adet azaldı ({1} -> {2}).\n",
                        reduced, first.ToppledOrFallenCount, second.ToppledOrFallenCount);
                }

                int remainingUnsecured = Mathf.Max(0, second.TotalSecurableCount - second.SecuredFurnitureCount);
                if (remainingUnsecured > 0)
                {
                    sb.AppendFormat(
                        "<color=#F2A365><b>Kalan Riskler:</b></color> {0}/{1} eşya sabitlendi; sabitlenmeyen {2} eşya depremde devrilme ve yaralanma riski oluşturmaya devam eder.\n",
                        second.SecuredFurnitureCount, second.TotalSecurableCount, remainingUnsecured);
                }

                sb.Append("<color=#A8D4F5><b>Doğru Davranışlar:</b></color> ");
                sb.Append(second.CorrectBehaviors.Count > 0
                    ? string.Join(" ", second.CorrectBehaviors.ToArray())
                    : "Tahliye tamamlandı.");

                sb.Append("\n<color=#F2C97D><b>Geliştirilmesi Gerekenler:</b></color> ");
                if (second.ImprovementAreas.Count > 0)
                {
                    sb.Append(string.Join(" ", second.ImprovementAreas.ToArray()));
                }
                else if (remainingUnsecured > 0)
                {
                    sb.AppendFormat("Evdeki diğer {0} sabitlenmemiş eşyanın da sabitlenmesi riski daha da azaltır.", remainingUnsecured);
                }
                else
                {
                    sb.Append("Temel güvenlik adımlarının tamamı başarıyla uygulandı.");
                }

                sb.Append("\n<color=#B8C4D0><i>Not: 100 puan temel önlemlerin uygulandığını gösterir; gerçek hayatta yapısal hasara karşı mutlak güvenlik garantisi vermez.</i></color>");

                finalFeedbackText.text = sb.ToString();
            }

            finalOverlay.SetActive(true);
        }

        private static string BuildColumnSummary(string header, EarthquakeExperienceResult r, bool showScore)
        {
            string scoreLine = showScore
                ? string.Format("\n<b>Güvenlik Puanı:</b> {0} / 100", r.TotalScore)
                : "\n<b>Güvenlik Puanı:</b> (1. deneyimde puanlama kapalı)";

            string exitPathStatus = r.ExitPathClearedBeforeEarthquake
                ? "Depremden önce açıldı"
                : (r.ExitPathCleared ? "Sarsıntı sonrası açıldı (depremde engel vardı)" : "Engel kaldırılmadı");

            return string.Format(
                "<b>{0}</b>\n\n" +
                "<b>Sabitlenen Eşya:</b> {1} / {2}\n" +
                "<b>Düşen / Devrilen Eşya:</b> {3}\n" +
                "<b>Yer Değiştiren Eşya:</b> {4}\n" +
                "<b>Korunma:</b> {5}\n" +
                "<b>Çıkış Yolu:</b> {6}\n" +
                "<b>Tahliye Başarısı:</b> {7}{8}",
                header,
                r.SecuredFurnitureCount,
                r.TotalSecurableCount,
                r.ToppledOrFallenCount,
                r.DisplacedObjectCount,
                DescribeProtection(r),
                exitPathStatus,
                r.EvacuationCompleted ? "Tamamlandı" : "Tamamlanmadı",
                scoreLine);
        }

        private static string DescribeProtection(EarthquakeExperienceResult r)
        {
            if (r.UsedSafeZoneDropCoverHold)
            {
                return string.Format("Güvenli masa altı ({0:0} sn)", r.ProtectedSeconds);
            }
            if (r.UsedInPlaceHeadNeckCover)
            {
                return string.Format("Yerinde baş-boyun koruma ({0:0} sn)", r.ProtectedSeconds);
            }
            return string.Format("Yetersiz korunma ({0:0} sn)", r.ProtectedSeconds);
        }

        private void EnsureUiBuilt()
        {
            if (uiBuilt) return;

            GameObject canvasObj = GameObject.Find("HUD_Canvas");
            if (canvasObj == null)
            {
                Canvas anyCanvas = FindObjectOfType<Canvas>();
                if (anyCanvas != null) canvasObj = anyCanvas.gameObject;
            }
            if (canvasObj == null) return;

            if (FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            uiFont = LoadTurkishFont();

            BuildStage1Overlay(canvasObj.transform);
            BuildFinalComparisonOverlay(canvasObj.transform);

            uiBuilt = true;
        }

        private void BuildStage1Overlay(Transform canvasTransform)
        {
            Transform existing = canvasTransform.Find(Stage1PanelName);
            if (existing != null) Destroy(existing.gameObject);

            stage1Overlay = CreateBackdrop(canvasTransform, Stage1PanelName);
            GameObject card = CreateCard(stage1Overlay.transform, "Stage1Card", 760f, 440f);

            Text title = CreateText(card.transform, "Title", uiFont, 23, FontStyle.Bold, Color.white);
            SetAnchored(title.rectTransform, 28f, -22f, -28f, 34f);
            title.text = "1/2 – HAZIRLIKSIZ DEPREM DENEYİMİ SONUCU";

            stage1BodyText = CreateText(card.transform, "Body", uiFont, 18, FontStyle.Normal, new Color32(236, 240, 244, 255));
            stage1BodyText.supportRichText = true;
            stage1BodyText.lineSpacing = 1.28f;
            stage1BodyText.alignment = TextAnchor.UpperLeft;
            SetAnchored(stage1BodyText.rectTransform, 28f, -74f, -28f, 276f);

            Button nextBtn = CreateActionButton(card.transform, "ProceedStage2Button", "İkinci Deneyime Geç", new Color32(46, 138, 96, 255), 260f, 46f, 24f);
            nextBtn.onClick.AddListener(HandleProceedStage2);

            stage1Overlay.SetActive(false);
        }

        private void BuildFinalComparisonOverlay(Transform canvasTransform)
        {
            Transform existing = canvasTransform.Find(FinalPanelName);
            if (existing != null) Destroy(existing.gameObject);

            finalOverlay = CreateBackdrop(canvasTransform, FinalPanelName);
            GameObject card = CreateCard(finalOverlay.transform, "FinalCard", 960f, 616f);

            Text title = CreateText(card.transform, "Title", uiFont, 21, FontStyle.Bold, Color.white);
            SetAnchored(title.rectTransform, 28f, -16f, -28f, 28f);
            title.text = "İKİ AŞAMALI DEPREM DENEYİMİ KARŞILAŞTIRMASI";

            finalScoreHeaderText = CreateText(card.transform, "ScoreHeader", uiFont, 19, FontStyle.Normal, new Color32(125, 226, 155, 255));
            finalScoreHeaderText.supportRichText = true;
            SetAnchored(finalScoreHeaderText.rectTransform, 28f, -48f, -28f, 26f);

            // Sol sütun: 1. Deneyim
            GameObject leftBox = CreateSubPanel(card.transform, "LeftColumn", new Vector2(28f, -84f), new Vector2(442f, 252f));
            finalLeftColText = CreateText(leftBox.transform, "LeftText", uiFont, 15, FontStyle.Normal, new Color32(234, 238, 242, 255));
            finalLeftColText.supportRichText = true;
            finalLeftColText.lineSpacing = 1.22f;
            finalLeftColText.alignment = TextAnchor.UpperLeft;
            StretchWithPadding(finalLeftColText.rectTransform, 14f, 12f);

            // Sağ sütun: 2. Deneyim
            GameObject rightBox = CreateSubPanel(card.transform, "RightColumn", new Vector2(490f, -84f), new Vector2(442f, 252f));
            finalRightColText = CreateText(rightBox.transform, "RightText", uiFont, 15, FontStyle.Normal, new Color32(234, 238, 242, 255));
            finalRightColText.supportRichText = true;
            finalRightColText.lineSpacing = 1.22f;
            finalRightColText.alignment = TextAnchor.UpperLeft;
            StretchWithPadding(finalRightColText.rectTransform, 14f, 12f);

            // Alt değerlendirme kutusu (kalan riskler ve mutlak garanti uyarısı için taşmasız alan)
            GameObject bottomBox = CreateSubPanel(card.transform, "FeedbackBox", new Vector2(28f, -346f), new Vector2(904f, 196f));
            finalFeedbackText = CreateText(bottomBox.transform, "FeedbackText", uiFont, 13, FontStyle.Normal, new Color32(236, 240, 244, 255));
            finalFeedbackText.supportRichText = true;
            finalFeedbackText.lineSpacing = 1.15f;
            finalFeedbackText.alignment = TextAnchor.UpperLeft;
            StretchWithPadding(finalFeedbackText.rectTransform, 14f, 10f);

            Button replayBtn = CreateActionButton(card.transform, "ReplayButton", "Tekrar Oyna", new Color32(58, 118, 168, 255), 220f, 42f, 18f);
            replayBtn.onClick.AddListener(HandleReplayClicked);

            finalOverlay.SetActive(false);
        }

        private static void HandleProceedStage2()
        {
            if (ScenarioFlowManager.Instance != null)
            {
                ScenarioFlowManager.Instance.ProceedToSecondExperience();
            }
        }

        private static void HandleReplayClicked()
        {
            if (ScenarioFlowManager.Instance != null)
            {
                ScenarioFlowManager.Instance.RestartFullSimulation();
            }
        }

        private static GameObject CreateBackdrop(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color32(10, 14, 18, 200);
            return go;
        }

        private static GameObject CreateCard(Transform parent, string name, float width, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            go.GetComponent<Image>().color = new Color32(22, 27, 34, 248);

            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color32(96, 110, 124, 180);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            return go;
        }

        private static GameObject CreateSubPanel(Transform parent, string name, Vector2 topLeftPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color32(31, 38, 46, 240);
            return go;
        }

        private Button CreateActionButton(Transform parent, string name, string label, Color32 bgColor, float w, float h, float bottomY)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottomY);
            rt.sizeDelta = new Vector2(w, h);
            go.GetComponent<Image>().color = bgColor;

            Text txt = CreateText(go.transform, "Label", uiFont, 17, FontStyle.Bold, Color.white);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;

            return go.GetComponent<Button>();
        }

        private static void SetAnchored(RectTransform rt, float left, float topY, float right, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, topY - height);
            rt.offsetMax = new Vector2(right, topY);
        }

        private static void StretchWithPadding(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, FontStyle style, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static Font LoadTurkishFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 18);
            return font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
