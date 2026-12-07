using UnityEngine;
using UnityEngine.UI;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Merkezi etkileşim yöneticisi. Oyuncunun baktığı IInteractable nesneyi takip eder
    /// ve UGUI (UnityEngine.UI) üzerinden nişangâh ile Türkçe etkileşim/bilgi mesajlarını gösterir.
    /// </summary>
    public class InteractionManager : MonoBehaviour
    {
        public static InteractionManager Instance { get; private set; }

        [Header("UGUI Referansları")]
        [SerializeField] private Text promptText;
        [SerializeField] private GameObject promptPanel;
        [SerializeField] private Text feedbackText;
        [SerializeField] private GameObject feedbackPanel;
        [SerializeField] private Image crosshairImage;

        private IInteractable currentTarget;
        private float feedbackTimer;
        private string lastDisplayedPrompt = null;
        private bool lastPromptPanelState = false;
        private int lastCrosshairState = -1; // 0: varsayılan beyaz, 1: etkileşim yeşili
        private Font cachedModernFont;
        private bool hudStyled;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            ApplyModernHudStyle();
            UpdatePromptUI(string.Empty, true);
            ApplyCrosshairState(false, true);
            HideFeedbackImmediate();
        }

        private void Update()
        {
            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.deltaTime;
                if (feedbackTimer <= 0f)
                {
                    HideFeedbackImmediate();
                }
            }

            if (currentTarget != null)
            {
                bool canInteract = currentTarget.CanInteract();
                UpdatePromptUI(canInteract ? currentTarget.GetInteractionPrompt() : string.Empty, false);
                ApplyCrosshairState(canInteract, false);
            }
            else if (lastPromptPanelState || !string.IsNullOrEmpty(lastDisplayedPrompt))
            {
                UpdatePromptUI(string.Empty, false);
                ApplyCrosshairState(false, false);
            }
        }

        public void SetReferences(Text promptTxt, GameObject promptPnl, Text feedbackTxt, GameObject feedbackPnl, Image crosshairImg)
        {
            promptText = promptTxt;
            promptPanel = promptPnl;
            feedbackText = feedbackTxt;
            feedbackPanel = feedbackPnl;
            crosshairImage = crosshairImg;
            hudStyled = false;
            ApplyModernHudStyle();
            UpdatePromptUI(string.Empty, true);
            ApplyCrosshairState(false, true);
            HideFeedbackImmediate();
        }

        private void ApplyModernHudStyle()
        {
            if (hudStyled) return;
            hudStyled = true;

            // 1) CanvasScaler: 1280x720 referans çözünürlük ile tüm ekranlarda net 20-26pt okunabilirlik
            Canvas rootCanvas = (promptPanel != null) ? promptPanel.GetComponentInParent<Canvas>() :
                                ((feedbackPanel != null) ? feedbackPanel.GetComponentInParent<Canvas>() : null);
            if (rootCanvas != null)
            {
                CanvasScaler scaler = rootCanvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1280f, 720f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0.5f;
                }
            }

            // Türkçe karakter destekli (ğ, ü, ş, ı, İ, ö, ç) net modern sistem yazı tipi
            if (cachedModernFont == null)
            {
                try
                {
                    cachedModernFont = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial" }, 24);
                }
                catch
                {
                    cachedModernFont = null;
                }
            }

            Color panelBg = new Color(0.11f, 0.13f, 0.15f, 0.88f);      // Yarı saydam koyu antrasit (#1C2126)
            Color panelBorder = new Color(0.36f, 0.40f, 0.45f, 0.55f);  // İnce çerçeve çizgisi
            Color textWhite = new Color(0.97f, 0.98f, 0.99f, 1.0f);     // Net kırık-beyaz metin

            // 2) Etkileşim Göstergesi (PromptPanel / PromptText — 22pt Bold, alt-orta, görüşü kapatmaz)
            if (promptPanel != null)
            {
                RectTransform prt = promptPanel.GetComponent<RectTransform>();
                if (prt != null)
                {
                    prt.anchorMin = new Vector2(0.5f, 0f);
                    prt.anchorMax = new Vector2(0.5f, 0f);
                    prt.pivot = new Vector2(0.5f, 0f);
                    prt.anchoredPosition = new Vector2(0f, 134f);
                    prt.sizeDelta = new Vector2(560f, 48f);
                }
                StylePanelImage(promptPanel, panelBg, panelBorder);
            }
            if (promptText != null)
            {
                if (cachedModernFont != null) promptText.font = cachedModernFont;
                promptText.fontSize = 22;
                promptText.fontStyle = FontStyle.Bold;
                promptText.color = textWhite;
                promptText.supportRichText = true;
                promptText.alignment = TextAnchor.MiddleCenter;
                promptText.horizontalOverflow = HorizontalWrapMode.Wrap;
                promptText.verticalOverflow = VerticalWrapMode.Overflow;
                SetFullStretchPadding(promptText.rectTransform, 18f, 6f);
                EnsureTextShadow(promptText.gameObject);
            }

            // 3) Bilgilendirme Paneli (FeedbackPanel / FeedbackText — 23pt, çok satırlı, alt-orta)
            if (feedbackPanel != null)
            {
                RectTransform frt = feedbackPanel.GetComponent<RectTransform>();
                if (frt != null)
                {
                    frt.anchorMin = new Vector2(0.5f, 0f);
                    frt.anchorMax = new Vector2(0.5f, 0f);
                    frt.pivot = new Vector2(0.5f, 0f);
                    frt.anchoredPosition = new Vector2(0f, 20f);
                    frt.sizeDelta = new Vector2(880f, 96f);
                }
                StylePanelImage(feedbackPanel, panelBg, panelBorder);
            }
            if (feedbackText != null)
            {
                if (cachedModernFont != null) feedbackText.font = cachedModernFont;
                feedbackText.fontSize = 23;
                feedbackText.fontStyle = FontStyle.Normal;
                feedbackText.color = textWhite;
                feedbackText.supportRichText = true;
                feedbackText.lineSpacing = 1.18f;
                feedbackText.alignment = TextAnchor.MiddleCenter;
                feedbackText.horizontalOverflow = HorizontalWrapMode.Wrap;
                feedbackText.verticalOverflow = VerticalWrapMode.Overflow;
                SetFullStretchPadding(feedbackText.rectTransform, 24f, 12f);
                EnsureTextShadow(feedbackText.gameObject);
            }
        }

        private static void StylePanelImage(GameObject panel, Color bg, Color border)
        {
            Image img = panel.GetComponent<Image>();
            if (img != null) img.color = bg;
            Outline ol = panel.GetComponent<Outline>();
            if (ol == null) ol = panel.AddComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(1f, -1f);
        }

        private static void SetFullStretchPadding(RectTransform rt, float padX, float padY)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void EnsureTextShadow(GameObject go)
        {
            Shadow sh = go.GetComponent<Shadow>();
            if (sh == null) sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.70f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
        }

        public void SetCurrentTarget(IInteractable target)
        {
            if (ReferenceEquals(currentTarget, target))
            {
                if (currentTarget != null)
                {
                    bool stillCanInteract = currentTarget.CanInteract();
                    UpdatePromptUI(stillCanInteract ? currentTarget.GetInteractionPrompt() : string.Empty, false);
                    ApplyCrosshairState(stillCanInteract, false);
                }
                return;
            }

            currentTarget = target;
            bool canInteract = (currentTarget != null && currentTarget.CanInteract());
            UpdatePromptUI(canInteract ? currentTarget.GetInteractionPrompt() : string.Empty, false);
            ApplyCrosshairState(canInteract, false);
        }

        public void ClearTarget(IInteractable target)
        {
            if (currentTarget == target)
            {
                SetCurrentTarget(null);
            }
        }

        public void ShowFeedbackMessage(string message, float durationSeconds = 4.0f)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            feedbackTimer = Mathf.Max(1.0f, durationSeconds);
            if (feedbackText != null && !string.Equals(feedbackText.text, message, System.StringComparison.Ordinal))
            {
                feedbackText.text = message;
            }
            if (feedbackPanel != null)
            {
                RectTransform frt = feedbackPanel.GetComponent<RectTransform>();
                if (frt != null)
                {
                    float targetH = (message.Length > 150) ? 114f : ((message.Length > 75) ? 94f : 72f);
                    frt.sizeDelta = new Vector2(880f, targetH);
                }
                if (!feedbackPanel.activeSelf)
                {
                    feedbackPanel.SetActive(true);
                }
            }
        }

        private void UpdatePromptUI(string text, bool forceUpdate = false)
        {
            string normalized = text ?? string.Empty;
            bool hasText = normalized.Length > 0;

            if (!forceUpdate &&
                lastDisplayedPrompt != null &&
                string.Equals(lastDisplayedPrompt, normalized, System.StringComparison.Ordinal) &&
                lastPromptPanelState == hasText)
            {
                return;
            }

            lastDisplayedPrompt = normalized;
            lastPromptPanelState = hasText;

            if (promptText != null)
            {
                // [E] etkileşim tuşunu belirgin sıcak kehribar tonuyla vurgula
                string formatted = hasText && normalized.StartsWith("[E]", System.StringComparison.Ordinal)
                    ? "<color=#FFD166>[E]</color>" + normalized.Substring(3)
                    : normalized;
                if (!string.Equals(promptText.text, formatted, System.StringComparison.Ordinal))
                {
                    promptText.text = formatted;
                }
            }
            if (promptPanel != null && promptPanel.activeSelf != hasText)
            {
                promptPanel.SetActive(hasText);
            }
        }

        private void ApplyCrosshairState(bool activeTarget, bool forceUpdate)
        {
            int targetState = activeTarget ? 1 : 0;
            if (!forceUpdate && lastCrosshairState == targetState)
            {
                return;
            }
            lastCrosshairState = targetState;
            if (crosshairImage != null)
            {
                crosshairImage.color = activeTarget
                    ? new Color(0.2f, 1.0f, 0.4f, 0.95f)
                    : new Color(1.0f, 1.0f, 1.0f, 0.85f);
            }
        }

        private void HideFeedbackImmediate()
        {
            feedbackTimer = 0f;
            if (feedbackText != null)
            {
                feedbackText.text = string.Empty;
            }
            if (feedbackPanel != null && feedbackPanel.activeSelf)
            {
                feedbackPanel.SetActive(false);
            }
        }
    }
}
