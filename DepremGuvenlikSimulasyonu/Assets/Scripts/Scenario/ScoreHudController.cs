using System.Text;
using UnityEngine;
using UnityEngine.UI;
using DepremSimulasyonu.Dialogue;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// 2. Deneyim sırasında HUD_Canvas sağ-üst köşede sade ve okunabilir puan, sabitlenen eşya,
    /// açılıp kapanabilir kalan eşyalar kontrol listesi ([L]), belirgin hazırlık açıklaması ve
    /// "Hazırlığımı Tamamladım (H)" onay durumunu yönetir.
    /// </summary>
    public class ScoreHudController : MonoBehaviour
    {
        private const string PanelObjectName = "Stage2ScoreHudPanel";
        private const string UnsecuredListPanelName = "Stage2UnsecuredListPanel";

        private GameObject panelObj;
        private Text scoreValueText;
        private Text securedCountText;
        private Text tasksChecklistText;
        private Text prepGuideText;
        private Button readyButton;
        private GameObject confirmedBadgeObj;
        private Text confirmedBadgeText;

        private Button toggleListButton;
        private Text toggleListButtonText;
        private GameObject unsecuredListPanel;
        private Text unsecuredListText;
        private bool isUnsecuredListExpanded;

        private Font uiFont;
        private bool uiBuilt;
        private bool isPreparationConfirmed;

        private ScoreManager scoreManager;
        private SecurableObject[] cachedSecurables;

        private void Start()
        {
            scoreManager = GetComponent<ScoreManager>();
            if (scoreManager != null)
            {
                scoreManager.OnScoreChanged += HandleScoreChanged;
            }
            cachedSecurables = FindObjectsOfType<SecurableObject>();
            EnsureUiBuilt();
            SetHudVisible(false);
        }

        private void OnDestroy()
        {
            if (scoreManager != null)
            {
                scoreManager.OnScoreChanged -= HandleScoreChanged;
            }
        }

        private void Update()
        {
            // Yalnızca 2. deneyim HUD'u görünürken ve diyalog kapalıyken [L] ile kalan eşya listesini aç/kapa
            if (panelObj == null || !panelObj.activeSelf) return;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen) return;

            if (Input.GetKeyDown(KeyCode.L))
            {
                ToggleUnsecuredList();
            }
        }

        public void SetHudVisible(bool visible)
        {
            if (!uiBuilt) EnsureUiBuilt();
            if (panelObj != null && panelObj.activeSelf != visible)
            {
                panelObj.SetActive(visible);
            }
            if (!visible && unsecuredListPanel != null && unsecuredListPanel.activeSelf)
            {
                isUnsecuredListExpanded = false;
                unsecuredListPanel.SetActive(false);
            }
            if (visible)
            {
                RefreshHud();
            }
        }

        public void SetPreparationReadyButtonVisible(bool visible)
        {
            if (!uiBuilt) EnsureUiBuilt();
            if (readyButton != null && readyButton.gameObject.activeSelf != visible)
            {
                readyButton.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// 2. deneyim hazırlık onay durumunu günceller (kesin başlangıç süresi veya geri sayım gösterilmez).
        /// </summary>
        public void SetPreparationConfirmedState(bool confirmed)
        {
            if (!uiBuilt) EnsureUiBuilt();
            isPreparationConfirmed = confirmed;

            if (prepGuideText != null)
            {
                prepGuideText.gameObject.SetActive(!confirmed);
            }

            if (readyButton != null)
            {
                readyButton.gameObject.SetActive(!confirmed);
                readyButton.interactable = !confirmed;
            }

            if (confirmedBadgeObj != null)
            {
                confirmedBadgeObj.SetActive(confirmed);
            }

            if (confirmedBadgeText != null && confirmed)
            {
                confirmedBadgeText.text = "Hazırlık tamamlandı.\nDeprem her an başlayabilir.";
            }
        }

        public void ToggleUnsecuredList()
        {
            if (!uiBuilt) EnsureUiBuilt();
            isUnsecuredListExpanded = !isUnsecuredListExpanded;
            if (unsecuredListPanel != null)
            {
                unsecuredListPanel.SetActive(isUnsecuredListExpanded);
            }
            RefreshUnsecuredListContent();
        }

        public void RefreshHud()
        {
            if (!uiBuilt || scoreManager == null)
            {
                return;
            }

            if (scoreValueText != null)
            {
                scoreValueText.text = string.Format("Güvenlik Puanı: <b>{0} / 100</b>", scoreManager.CurrentScore);
            }

            if (securedCountText != null && EarthquakeManager.Instance != null)
            {
                securedCountText.text = string.Format(
                    "Sabitlenen Eşya: {0} / {1}",
                    EarthquakeManager.Instance.SecuredObjectCount,
                    EarthquakeManager.Instance.TotalSecurableCount);
            }

            if (tasksChecklistText != null)
            {
                string w = scoreManager.IsWardrobeSecured ? "<color=#6BE08A>[+]</color>" : "<color=#9AA6B2>[ ]</color>";
                string m = scoreManager.IsMonitorSecured ? "<color=#6BE08A>[+]</color>" : "<color=#9AA6B2>[ ]</color>";
                string e = scoreManager.IsExitObstacleCleared ? "<color=#6BE08A>[+]</color>" : "<color=#9AA6B2>[ ]</color>";
                string q = scoreManager.ValidQuestionCount >= ScoreManager.MaxScoredQuestions
                    ? "<color=#6BE08A>[+]</color>"
                    : "<color=#9AA6B2>[ ]</color>";
                string c = scoreManager.IsDropCoverHoldAwarded ? "<color=#6BE08A>[+]</color>" : "<color=#9AA6B2>[ ]</color>";

                tasksChecklistText.text = string.Format(
                    "{0} Gardırobu sabitle (+25)\n" +
                    "{1} Monitörü sabitle (+20)\n" +
                    "{2} Çıkış engelini kaldır (+20)\n" +
                    "{3} 2 geçerli soru sor ({4}/2)\n" +
                    "{5} Sarsıntıda Çök-Kapan-Tutun (+25)",
                    w, m, e, q, scoreManager.ValidQuestionCount, c);
            }

            RefreshUnsecuredListContent();
        }

        private void RefreshUnsecuredListContent()
        {
            if (cachedSecurables == null)
            {
                cachedSecurables = FindObjectsOfType<SecurableObject>();
            }

            int remaining = 0;
            StringBuilder sb = new StringBuilder();
            if (cachedSecurables != null)
            {
                for (int i = 0; i < cachedSecurables.Length; i++)
                {
                    SecurableObject sec = cachedSecurables[i];
                    if (sec == null || sec.IsSecured) continue;

                    remaining++;
                    string title = string.IsNullOrEmpty(sec.ObjectTitle) ? sec.gameObject.name : sec.ObjectTitle;
                    string room = ResolveRoomLabel(sec.gameObject.name);
                    sb.AppendFormat("• {0} ({1})\n", title, room);
                }
            }

            if (toggleListButtonText != null)
            {
                string arrow = isUnsecuredListExpanded ? "▲" : "▼";
                toggleListButtonText.text = remaining > 0
                    ? string.Format("{0} Sabitlenmemiş Eşyalar ({1}) [L]", arrow, remaining)
                    : string.Format("{0} Tüm Eşyalar Sabitlendi [L]", arrow);
            }

            if (unsecuredListText != null)
            {
                unsecuredListText.text = remaining > 0
                    ? sb.ToString().TrimEnd()
                    : "<color=#6BE08A>Tüm riskli eşyalar sabitlendi (12/12).</color>";
            }

            if (unsecuredListPanel != null)
            {
                RectTransform urt = unsecuredListPanel.GetComponent<RectTransform>();
                if (urt != null)
                {
                    int lines = Mathf.Max(1, remaining);
                    float targetH = Mathf.Clamp(22f + lines * 18.5f, 44f, 250f);
                    urt.sizeDelta = new Vector2(310f, targetH);
                }
            }
        }

        private static string ResolveRoomLabel(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return "Ev";
            if (objectName.Contains("Bedroom")) return "Yatak Odası";
            if (objectName.Contains("LivingRoom")) return "Salon";
            if (objectName.Contains("Kitchen")) return "Mutfak";
            if (objectName.Contains("Hallway")) return "Koridor";
            if (objectName.Contains("Entrance")) return "Giriş";
            return "Ev";
        }

        private void HandleScoreChanged(int newScore)
        {
            RefreshHud();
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

            Transform existing = canvasObj.transform.Find(PanelObjectName);
            if (existing != null) Destroy(existing.gameObject);
            Transform existingList = canvasObj.transform.Find(UnsecuredListPanelName);
            if (existingList != null) Destroy(existingList.gameObject);

            uiFont = LoadTurkishFont();

            panelObj = new GameObject(PanelObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(canvasObj.transform, false);

            // Sağ-üst yerleşim (1280x720 referansta üst-orta banner ile 36 px temiz boşluk bırakır, çakışmaz)
            RectTransform rt = panelObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-14f, -14f);
            rt.sizeDelta = new Vector2(310f, 326f);

            Image bg = panelObj.GetComponent<Image>();
            bg.color = new Color32(18, 23, 29, 232);

            Outline outline = panelObj.AddComponent<Outline>();
            outline.effectColor = new Color32(98, 114, 130, 170);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            Text title = CreateText(panelObj.transform, "Title", uiFont, 15, FontStyle.Bold, new Color32(138, 196, 238, 255));
            SetRect(title.rectTransform, 14f, -10f, -14f, 22f);
            title.text = "2/2 – HAZIRLIKLI DENEYİM";

            scoreValueText = CreateText(panelObj.transform, "ScoreValue", uiFont, 17, FontStyle.Normal, Color.white);
            scoreValueText.supportRichText = true;
            SetRect(scoreValueText.rectTransform, 14f, -34f, -14f, 24f);

            securedCountText = CreateText(panelObj.transform, "SecuredCount", uiFont, 14, FontStyle.Normal, new Color32(204, 212, 220, 255));
            SetRect(securedCountText.rectTransform, 14f, -58f, -14f, 20f);

            tasksChecklistText = CreateText(panelObj.transform, "Checklist", uiFont, 13, FontStyle.Normal, new Color32(232, 238, 244, 255));
            tasksChecklistText.supportRichText = true;
            tasksChecklistText.lineSpacing = 1.20f;
            SetRect(tasksChecklistText.rectTransform, 14f, -82f, -14f, 100f);
            tasksChecklistText.alignment = TextAnchor.UpperLeft;

            // Açılıp kapanabilir "Sabitlenmemiş Eşyalar [L]" butonu
            GameObject listBtnObj = new GameObject("ToggleUnsecuredListBtn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            listBtnObj.transform.SetParent(panelObj.transform, false);
            SetRect(listBtnObj.GetComponent<RectTransform>(), 12f, -184f, -12f, 26f);
            listBtnObj.GetComponent<Image>().color = new Color32(42, 52, 64, 245);
            toggleListButton = listBtnObj.GetComponent<Button>();
            toggleListButton.onClick.AddListener(ToggleUnsecuredList);

            toggleListButtonText = CreateText(listBtnObj.transform, "Label", uiFont, 12, FontStyle.Bold, new Color32(214, 230, 244, 255));
            toggleListButtonText.rectTransform.anchorMin = Vector2.zero;
            toggleListButtonText.rectTransform.anchorMax = Vector2.one;
            toggleListButtonText.rectTransform.offsetMin = Vector2.zero;
            toggleListButtonText.rectTransform.offsetMax = Vector2.zero;
            toggleListButtonText.alignment = TextAnchor.MiddleCenter;

            // Belirgin hazırlık açıklaması
            prepGuideText = CreateText(panelObj.transform, "PrepGuideText", uiFont, 12, FontStyle.Normal, new Color32(246, 224, 152, 255));
            prepGuideText.lineSpacing = 1.15f;
            SetRect(prepGuideText.rectTransform, 14f, -216f, -14f, 50f);
            prepGuideText.alignment = TextAnchor.UpperLeft;
            prepGuideText.text =
                "Eşyalarla konuş [F], önlem al [E]. İkinci deprem [H] tuşuna basana kadar başlamaz (veya ESC ile imleci açıp tıkla).";

            // Belirgin Hazırlığımı Tamamladım (H) butonu
            GameObject btnObj = new GameObject("ReadyConfirmButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(panelObj.transform, false);
            RectTransform brt = btnObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 12f);
            brt.sizeDelta = new Vector2(-24f, 36f);

            btnObj.GetComponent<Image>().color = new Color32(42, 146, 98, 255);
            Outline btnOutline = btnObj.AddComponent<Outline>();
            btnOutline.effectColor = new Color32(168, 236, 198, 220);
            btnOutline.effectDistance = new Vector2(1.2f, -1.2f);

            readyButton = btnObj.GetComponent<Button>();
            readyButton.onClick.AddListener(HandleReadyClicked);

            Text btnTxt = CreateText(btnObj.transform, "Label", uiFont, 14, FontStyle.Bold, Color.white);
            btnTxt.rectTransform.anchorMin = Vector2.zero;
            btnTxt.rectTransform.anchorMax = Vector2.one;
            btnTxt.rectTransform.offsetMin = Vector2.zero;
            btnTxt.rectTransform.offsetMax = Vector2.zero;
            btnTxt.alignment = TextAnchor.MiddleCenter;
            btnTxt.text = "Hazırlığımı Tamamladım (H)";

            // Onay sonrası kalıcı sakin durum bandı (geri sayım göstermez)
            confirmedBadgeObj = new GameObject("ConfirmedStatusBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            confirmedBadgeObj.transform.SetParent(panelObj.transform, false);
            RectTransform cbrt = confirmedBadgeObj.GetComponent<RectTransform>();
            cbrt.anchorMin = new Vector2(0f, 0f);
            cbrt.anchorMax = new Vector2(1f, 0f);
            cbrt.pivot = new Vector2(0.5f, 0f);
            cbrt.anchoredPosition = new Vector2(0f, 12f);
            cbrt.sizeDelta = new Vector2(-24f, 54f);
            confirmedBadgeObj.GetComponent<Image>().color = new Color32(30, 82, 58, 235);

            confirmedBadgeText = CreateText(confirmedBadgeObj.transform, "ConfirmedText", uiFont, 13, FontStyle.Bold, new Color32(226, 248, 234, 255));
            confirmedBadgeText.rectTransform.anchorMin = Vector2.zero;
            confirmedBadgeText.rectTransform.anchorMax = Vector2.one;
            confirmedBadgeText.rectTransform.offsetMin = new Vector2(10f, 4f);
            confirmedBadgeText.rectTransform.offsetMax = new Vector2(-10f, -4f);
            confirmedBadgeText.alignment = TextAnchor.MiddleCenter;
            confirmedBadgeText.lineSpacing = 1.15f;
            confirmedBadgeText.text = "Hazırlık tamamlandı.\nDeprem her an başlayabilir.";
            confirmedBadgeObj.SetActive(false);

            // Açılır Kalan Eşyalar Kontrol Listesi Alt Paneli (Ana panelin hemen altında, sağ kenarda)
            unsecuredListPanel = new GameObject(UnsecuredListPanelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            unsecuredListPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform urt = unsecuredListPanel.GetComponent<RectTransform>();
            urt.anchorMin = new Vector2(1f, 1f);
            urt.anchorMax = new Vector2(1f, 1f);
            urt.pivot = new Vector2(1f, 1f);
            urt.anchoredPosition = new Vector2(-14f, -346f);
            urt.sizeDelta = new Vector2(310f, 200f);
            unsecuredListPanel.GetComponent<Image>().color = new Color32(20, 26, 33, 238);

            Outline listOutline = unsecuredListPanel.AddComponent<Outline>();
            listOutline.effectColor = new Color32(94, 112, 128, 160);
            listOutline.effectDistance = new Vector2(1f, -1f);

            unsecuredListText = CreateText(unsecuredListPanel.transform, "UnsecuredItemsText", uiFont, 12, FontStyle.Normal, new Color32(230, 236, 242, 255));
            unsecuredListText.supportRichText = true;
            unsecuredListText.lineSpacing = 1.18f;
            unsecuredListText.alignment = TextAnchor.UpperLeft;
            unsecuredListText.rectTransform.anchorMin = Vector2.zero;
            unsecuredListText.rectTransform.anchorMax = Vector2.one;
            unsecuredListText.rectTransform.offsetMin = new Vector2(12f, 8f);
            unsecuredListText.rectTransform.offsetMax = new Vector2(-12f, -8f);
            unsecuredListPanel.SetActive(false);

            panelObj.SetActive(false);
            uiBuilt = true;
            SetPreparationConfirmedState(isPreparationConfirmed);
        }

        private static void HandleReadyClicked()
        {
            if (ScenarioFlowManager.Instance != null)
            {
                ScenarioFlowManager.Instance.ConfirmPreparationCompleted();
            }
        }

        private static void SetRect(RectTransform rt, float left, float topY, float right, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, topY - height);
            rt.offsetMax = new Vector2(right, topY);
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
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 16);
            return font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
