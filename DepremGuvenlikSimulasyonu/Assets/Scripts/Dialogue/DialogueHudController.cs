using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// 5. Gün & 6C Modern Diyalog Paneli:
    /// - Antrasit / koyu gri tema, kaydırılabilir uzun yanıt alanı (ScrollRect + RectMask2D),
    /// - Koyu gri ve açık renk yazılı soru giriş alanı,
    /// - Mikrofon butonu, gizlilik onay katmanı, durum şeridi, Sesi Durdur, Tekrar Dinle ve Ses Açık/Kapalı kontrolleri.
    /// Olay tabanlı çalışır; gereksiz Update döngüsü içermez.
    /// </summary>
    public class DialogueHudController : MonoBehaviour
    {
        private const string TalkPromptName = "DialogueTalkPromptPanel";
        private const string MainPanelName = "DialogueMainPanel";
        private const int MaxPresetButtons = 3;

        private GameObject talkPromptPanel;
        private Text talkPromptText;
        private string lastTalkPrompt = string.Empty;

        private GameObject mainPanel;
        private Text headerTitleText;
        private Text headerMetaText;
        private Text conversationText;
        private ScrollRect conversationScroll;
        private Text voiceStatusText;

        private Button[] presetButtons = new Button[MaxPresetButtons];
        private Text[] presetButtonTexts = new Text[MaxPresetButtons];

        private InputField questionInputField;
        private Text inputPlaceholderText;
        private Button micButton;
        private Text micButtonText;
        private Image micButtonBg;
        private Button sendButton;
        private Button closeButton;

        private Button voiceToggleButton;
        private Text voiceToggleText;
        private Button replayButton;
        private Button stopVoiceButton;

        private GameObject consentOverlay;

        private Font uiFont;
        private bool uiBuilt;
        private bool isOfflineVoiceMode;

        private void Start()
        {
            EnsureUiBuilt();
        }

        public void SetTalkPrompt(string prompt)
        {
            if (!uiBuilt) EnsureUiBuilt();

            string normalized = prompt ?? string.Empty;
            if (string.Equals(lastTalkPrompt, normalized, System.StringComparison.Ordinal)) return;
            lastTalkPrompt = normalized;

            if (talkPromptPanel != null)
            {
                bool active = normalized.Length > 0;
                if (talkPromptPanel.activeSelf != active) talkPromptPanel.SetActive(active);
            }

            if (talkPromptText != null) talkPromptText.text = normalized;
        }

        public void ShowDialogue(DialogueInteractable target, DialogueContext ctx)
        {
            if (!uiBuilt) EnsureUiBuilt();
            if (mainPanel == null || ctx == null) return;

            if (headerTitleText != null) headerTitleText.text = ctx.ObjectDisplayName;

            if (headerMetaText != null)
            {
                string secStatus = (ctx.ObjectCategory == "EarthquakeKit" || ctx.ObjectCategory == "MainExitDoor")
                    ? ctx.RoomName
                    : string.Format("{0}  •  {1}", ctx.RoomName, ctx.IsSecured ? "Sabitlendi" : "Sabitlenmemiş");
                headerMetaText.text = secStatus;
            }

            SetConversationText(string.Format("<b>{0}:</b>\n{1}", ctx.ObjectDisplayName, ctx.GreetingMessage));

            string[] questions = ctx.SuggestedQuestions ?? new string[0];
            for (int i = 0; i < MaxPresetButtons; i++)
            {
                if (presetButtons[i] == null) continue;
                bool show = i < questions.Length && !string.IsNullOrEmpty(questions[i]);
                presetButtons[i].gameObject.SetActive(show);
                if (show && presetButtonTexts[i] != null) presetButtonTexts[i].text = questions[i];
            }

            ClearTransientInput();
            ShowMicConsentPrompt(false);
            SetMicrophoneButtonState(false);
            SetVoiceStatus(string.Empty);
            mainPanel.SetActive(true);
        }

        public void SetRequestPending(bool pending, string pendingQuestion)
        {
            if (sendButton != null) sendButton.interactable = !pending;
            if (micButton != null) micButton.interactable = !pending && !isOfflineVoiceMode;
            if (questionInputField != null) questionInputField.interactable = !pending;

            for (int i = 0; i < MaxPresetButtons; i++)
            {
                if (presetButtons[i] != null) presetButtons[i].interactable = !pending;
            }

            if (pending && !string.IsNullOrEmpty(pendingQuestion))
            {
                SetConversationText(string.Format(
                    "<color=#B8C4D0><b>Sen:</b> {0}</color>\n\n<i>Yanıt hazırlanıyor...</i>",
                    pendingQuestion));
            }
        }

        public void DisplayConversationTurn(string userQuestion, DialogueResponse response)
        {
            if (response == null) return;

            string speaker = (DialogueManager.Instance != null && DialogueManager.Instance.CurrentTarget != null)
                ? DialogueManager.Instance.CurrentTarget.ObjectDisplayName
                : "Nesne";

            SetConversationText(string.Format(
                "<color=#B8C4D0><b>Sen:</b> {0}</color>\n\n<b>{1}:</b>\n{2}",
                userQuestion,
                speaker,
                response.AnswerText));

            ClearTransientInput();
        }

        public void SetVoiceStatus(string statusMessage)
        {
            if (voiceStatusText != null)
            {
                voiceStatusText.text = statusMessage ?? string.Empty;
            }
        }

        public void SetMicrophoneButtonState(bool isRecording)
        {
            if (micButtonText != null)
            {
                micButtonText.text = isRecording ? "Durdur" : "Mikrofon";
            }
            if (micButtonBg != null)
            {
                micButtonBg.color = isRecording
                    ? new Color32(168, 56, 66, 255)
                    : new Color32(54, 72, 88, 255);
            }
        }

        public void RefreshVoiceToolbar(bool voiceEnabled, bool hasReplayableAudio, bool offlineMode = false)
        {
            isOfflineVoiceMode = offlineMode;

            if (offlineMode)
            {
                if (voiceToggleText != null) voiceToggleText.text = "Ses: Kapalı";
                if (voiceToggleButton != null) voiceToggleButton.interactable = false;
                if (replayButton != null) replayButton.interactable = false;
                if (stopVoiceButton != null) stopVoiceButton.interactable = false;
                if (micButton != null) micButton.interactable = false;
                if (inputPlaceholderText != null) inputPlaceholderText.text = "Sorunu buraya yazılı olarak yaz...";
                return;
            }

            if (voiceToggleButton != null) voiceToggleButton.interactable = true;
            if (micButton != null) micButton.interactable = true;
            if (inputPlaceholderText != null) inputPlaceholderText.text = "Sorunu yaz veya Mikrofon ile söyle...";
            if (voiceToggleText != null)
            {
                voiceToggleText.text = voiceEnabled ? "Ses: Açık" : "Ses: Kapalı";
            }
            if (replayButton != null)
            {
                replayButton.interactable = voiceEnabled && hasReplayableAudio;
            }
            if (stopVoiceButton != null)
            {
                stopVoiceButton.interactable = voiceEnabled;
            }
        }

        public void SetQuestionInputText(string text)
        {
            if (questionInputField != null)
            {
                questionInputField.text = text ?? string.Empty;
                questionInputField.ActivateInputField();
                questionInputField.MoveTextEnd(false);
            }
        }

        public void ShowMicConsentPrompt(bool visible)
        {
            if (consentOverlay != null && consentOverlay.activeSelf != visible)
            {
                consentOverlay.SetActive(visible);
            }
        }

        public void HideDialogue()
        {
            if (mainPanel != null && mainPanel.activeSelf) mainPanel.SetActive(false);
            ShowMicConsentPrompt(false);
            ClearTransientInput();
        }

        public void ClearTransientInput()
        {
            if (questionInputField != null) questionInputField.text = string.Empty;
        }

        private void SetConversationText(string text)
        {
            if (conversationText != null)
            {
                conversationText.text = text ?? string.Empty;
            }
            if (conversationScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                conversationScroll.verticalNormalizedPosition = 1f;
            }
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
            BuildTalkPrompt(canvasObj.transform);
            BuildMainDialoguePanel(canvasObj.transform);
            uiBuilt = true;
        }

        private void BuildTalkPrompt(Transform canvasTransform)
        {
            Transform existing = canvasTransform.Find(TalkPromptName);
            talkPromptPanel = existing != null
                ? existing.gameObject
                : new GameObject(TalkPromptName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));

            if (existing == null) talkPromptPanel.transform.SetParent(canvasTransform, false);

            RectTransform rt = talkPromptPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 188f);
            rt.sizeDelta = new Vector2(440f, 40f);

            Image bg = talkPromptPanel.GetComponent<Image>();
            bg.color = new Color32(26, 32, 39, 228);
            bg.raycastTarget = false;

            talkPromptText = GetOrCreateText(talkPromptPanel.transform, "TalkPromptText", uiFont, 19, FontStyle.Bold, Color.white);
            StretchPadding(talkPromptText.rectTransform, 14f, 4f);
            talkPromptText.alignment = TextAnchor.MiddleCenter;
            talkPromptText.raycastTarget = false;

            talkPromptPanel.SetActive(false);
        }

        private void BuildMainDialoguePanel(Transform canvasTransform)
        {
            Transform existing = canvasTransform.Find(MainPanelName);
            if (existing != null) Destroy(existing.gameObject);

            mainPanel = new GameObject(MainPanelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            mainPanel.transform.SetParent(canvasTransform, false);

            RectTransform prt = mainPanel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = new Vector2(0f, -6f);
            prt.sizeDelta = new Vector2(820f, 548f);

            mainPanel.GetComponent<Image>().color = new Color32(22, 27, 33, 245);
            Outline outline = mainPanel.AddComponent<Outline>();
            outline.effectColor = new Color32(102, 114, 126, 180);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // 1. Başlık ve Ses Araç Çubuğu (Taşma olmadan hizalı)
            GameObject headerBar = CreateImagePanel(mainPanel.transform, "HeaderBar", new Color32(34, 41, 49, 255));
            RectTransform hrt = headerBar.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = Vector2.zero;
            hrt.sizeDelta = new Vector2(0f, 64f);

            headerTitleText = GetOrCreateText(headerBar.transform, "HeaderTitle", uiFont, 21, FontStyle.Bold, Color.white);
            RectTransform htrt = headerTitleText.rectTransform;
            htrt.anchorMin = new Vector2(0f, 0.42f);
            htrt.anchorMax = new Vector2(0.46f, 1f);
            htrt.offsetMin = new Vector2(20f, 0f);
            htrt.offsetMax = new Vector2(-6f, -6f);
            headerTitleText.alignment = TextAnchor.MiddleLeft;

            headerMetaText = GetOrCreateText(headerBar.transform, "HeaderMeta", uiFont, 13, FontStyle.Normal, new Color32(188, 198, 208, 255));
            RectTransform hmrt = headerMetaText.rectTransform;
            hmrt.anchorMin = new Vector2(0f, 0f);
            hmrt.anchorMax = new Vector2(0.46f, 0.44f);
            hmrt.offsetMin = new Vector2(20f, 6f);
            hmrt.offsetMax = new Vector2(-6f, 0f);
            headerMetaText.alignment = TextAnchor.MiddleLeft;

            // Sağ üst buton grubu: Ses Açık/Kapalı, Tekrar Dinle, Sesi Durdur, Kapat [ESC]
            closeButton = CreateButton(headerBar.transform, "CloseButton", "Kapat [ESC]", new Color32(72, 80, 90, 255), Color.white, 13);
            PlaceHeaderRightButton(closeButton, -14f, 102f);
            closeButton.onClick.AddListener(HandleCloseClicked);

            stopVoiceButton = CreateButton(headerBar.transform, "StopVoiceButton", "Sesi Durdur", new Color32(60, 68, 78, 255), Color.white, 13);
            PlaceHeaderRightButton(stopVoiceButton, -124f, 94f);
            stopVoiceButton.onClick.AddListener(HandleStopVoiceClicked);

            replayButton = CreateButton(headerBar.transform, "ReplayVoiceButton", "Tekrar Dinle", new Color32(52, 82, 104, 255), Color.white, 13);
            PlaceHeaderRightButton(replayButton, -226f, 98f);
            replayButton.onClick.AddListener(HandleReplayVoiceClicked);

            voiceToggleButton = CreateButton(headerBar.transform, "VoiceToggleButton", "Ses: Açık", new Color32(46, 110, 82, 255), Color.white, 13);
            PlaceHeaderRightButton(voiceToggleButton, -332f, 90f);
            voiceToggleText = voiceToggleButton.GetComponentInChildren<Text>();
            voiceToggleButton.onClick.AddListener(HandleVoiceToggleClicked);

            // 2. Kaydırılabilir Konuşma / Yanıt Alanı (ScrollRect + RectMask2D)
            GameObject scrollObj = CreateImagePanel(mainPanel.transform, "ConversationScroll", new Color32(30, 36, 44, 242));
            RectTransform scrt = scrollObj.GetComponent<RectTransform>();
            scrt.anchorMin = new Vector2(0f, 1f);
            scrt.anchorMax = new Vector2(1f, 1f);
            scrt.pivot = new Vector2(0.5f, 1f);
            scrt.anchoredPosition = new Vector2(0f, -76f);
            scrt.sizeDelta = new Vector2(-40f, 204f);

            scrollObj.AddComponent<RectMask2D>();
            conversationScroll = scrollObj.AddComponent<ScrollRect>();
            conversationScroll.horizontal = false;
            conversationScroll.vertical = true;
            conversationScroll.scrollSensitivity = 24f;
            conversationScroll.movementType = ScrollRect.MovementType.Clamped;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(scrollObj.transform, false);
            RectTransform crt = contentObj.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 180f);

            ContentSizeFitter csf = contentObj.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            conversationText = GetOrCreateText(contentObj.transform, "ConversationText", uiFont, 17, FontStyle.Normal, new Color32(242, 245, 248, 255));
            RectTransform ctrt = conversationText.rectTransform;
            ctrt.anchorMin = new Vector2(0f, 1f);
            ctrt.anchorMax = new Vector2(1f, 1f);
            ctrt.pivot = new Vector2(0.5f, 1f);
            ctrt.offsetMin = new Vector2(16f, -180f);
            ctrt.offsetMax = new Vector2(-16f, -12f);
            conversationText.alignment = TextAnchor.UpperLeft;
            conversationText.supportRichText = true;
            conversationText.horizontalOverflow = HorizontalWrapMode.Wrap;
            conversationText.verticalOverflow = VerticalWrapMode.Overflow;
            conversationText.lineSpacing = 1.22f;

            ContentSizeFitter txtFitter = conversationText.gameObject.AddComponent<ContentSizeFitter>();
            txtFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            conversationScroll.viewport = scrt;
            conversationScroll.content = crt;

            // 3. Ses ve İşlem Durum Şeridi
            voiceStatusText = GetOrCreateText(mainPanel.transform, "VoiceStatusText", uiFont, 14, FontStyle.Italic, new Color32(154, 206, 242, 255));
            RectTransform vsrt = voiceStatusText.rectTransform;
            vsrt.anchorMin = new Vector2(0f, 1f);
            vsrt.anchorMax = new Vector2(1f, 1f);
            vsrt.pivot = new Vector2(0.5f, 1f);
            vsrt.anchoredPosition = new Vector2(0f, -286f);
            vsrt.sizeDelta = new Vector2(-40f, 22f);
            voiceStatusText.alignment = TextAnchor.MiddleLeft;

            // 4. Hazır Soru Butonları
            Text presetLabel = GetOrCreateText(mainPanel.transform, "PresetHeader", uiFont, 13, FontStyle.Bold, new Color32(182, 192, 202, 255));
            RectTransform plrt = presetLabel.rectTransform;
            plrt.anchorMin = new Vector2(0f, 1f);
            plrt.anchorMax = new Vector2(1f, 1f);
            plrt.pivot = new Vector2(0.5f, 1f);
            plrt.anchoredPosition = new Vector2(0f, -312f);
            plrt.sizeDelta = new Vector2(-40f, 20f);
            presetLabel.alignment = TextAnchor.MiddleLeft;
            presetLabel.text = "Hazır Sorular:";

            for (int i = 0; i < MaxPresetButtons; i++)
            {
                int capturedIndex = i;
                Button btn = CreateButton(mainPanel.transform, "PresetBtn_" + i, "Soru", new Color32(46, 54, 64, 255), new Color32(240, 244, 248, 255), 15);
                RectTransform brt = btn.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0f, 1f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.anchoredPosition = new Vector2(0f, -336f - i * 40f);
                brt.sizeDelta = new Vector2(-40f, 34f);

                Text btnTxt = btn.GetComponentInChildren<Text>();
                if (btnTxt != null)
                {
                    btnTxt.alignment = TextAnchor.MiddleLeft;
                    btnTxt.rectTransform.offsetMin = new Vector2(14f, 2f);
                    btnTxt.rectTransform.offsetMax = new Vector2(-14f, -2f);
                }

                btn.onClick.AddListener(() => HandlePresetClicked(capturedIndex));
                presetButtons[i] = btn;
                presetButtonTexts[i] = btnTxt;
            }

            // 5. Koyu Gri Soru Giriş Alanı + Mikrofon + Gönder Butonları (Taşmasız)
            GameObject inputObj = CreateImagePanel(mainPanel.transform, "QuestionInputField", new Color32(38, 46, 56, 255));
            Outline inputOutline = inputObj.AddComponent<Outline>();
            inputOutline.effectColor = new Color32(88, 100, 114, 190);
            inputOutline.effectDistance = new Vector2(1f, -1f);

            RectTransform irt = inputObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0f);
            irt.anchorMax = new Vector2(1f, 0f);
            irt.pivot = new Vector2(0f, 0f);
            irt.offsetMin = new Vector2(20f, 18f);
            irt.offsetMax = new Vector2(-248f, 58f);

            questionInputField = inputObj.AddComponent<InputField>();
            questionInputField.caretColor = new Color32(236, 242, 248, 255);
            questionInputField.selectionColor = new Color32(74, 128, 178, 140);

            Text inputText = GetOrCreateText(inputObj.transform, "Text", uiFont, 15, FontStyle.Normal, new Color32(240, 244, 248, 255));
            StretchPadding(inputText.rectTransform, 12f, 4f);
            inputText.alignment = TextAnchor.MiddleLeft;
            inputText.supportRichText = false;

            Text placeholder = GetOrCreateText(inputObj.transform, "Placeholder", uiFont, 15, FontStyle.Italic, new Color32(154, 166, 178, 255));
            StretchPadding(placeholder.rectTransform, 12f, 4f);
            placeholder.alignment = TextAnchor.MiddleLeft;
            placeholder.text = isOfflineVoiceMode
                ? "Sorunu buraya yazılı olarak yaz..."
                : "Sorunu yaz veya Mikrofon ile söyle...";
            inputPlaceholderText = placeholder;

            questionInputField.textComponent = inputText;
            questionInputField.placeholder = placeholder;
            questionInputField.characterLimit = 180;
            questionInputField.onEndEdit.AddListener(HandleInputEndEdit);

            micButton = CreateButton(mainPanel.transform, "MicrophoneButton", "Mikrofon", new Color32(54, 72, 88, 255), Color.white, 15);
            RectTransform mbrt = micButton.GetComponent<RectTransform>();
            mbrt.anchorMin = new Vector2(1f, 0f);
            mbrt.anchorMax = new Vector2(1f, 0f);
            mbrt.pivot = new Vector2(1f, 0f);
            mbrt.anchoredPosition = new Vector2(-134f, 18f);
            mbrt.sizeDelta = new Vector2(106f, 40f);
            micButtonBg = micButton.GetComponent<Image>();
            micButtonText = micButton.GetComponentInChildren<Text>();
            micButton.onClick.AddListener(HandleMicClicked);

            sendButton = CreateButton(mainPanel.transform, "SendButton", "Gönder", new Color32(58, 118, 168, 255), Color.white, 15);
            RectTransform sbrt = sendButton.GetComponent<RectTransform>();
            sbrt.anchorMin = new Vector2(1f, 0f);
            sbrt.anchorMax = new Vector2(1f, 0f);
            sbrt.pivot = new Vector2(1f, 0f);
            sbrt.anchoredPosition = new Vector2(-20f, 18f);
            sbrt.sizeDelta = new Vector2(106f, 40f);
            sendButton.onClick.AddListener(HandleSendClicked);

            // 6. Mikrofon ve Ücretsiz API Gizlilik Onay Katmanı
            BuildConsentOverlay(mainPanel.transform);

            mainPanel.SetActive(false);
        }

        private void BuildConsentOverlay(Transform parent)
        {
            consentOverlay = CreateImagePanel(parent, "MicConsentOverlay", new Color32(14, 18, 24, 240));
            RectTransform rt = consentOverlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            GameObject card = CreateImagePanel(consentOverlay.transform, "ConsentCard", new Color32(30, 37, 45, 255));
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(580f, 240f);

            Text title = GetOrCreateText(card.transform, "Title", uiFont, 19, FontStyle.Bold, Color.white);
            RectTransform trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -18f);
            trt.sizeDelta = new Vector2(-36f, 28f);
            title.alignment = TextAnchor.MiddleLeft;
            title.text = "Mikrofon ve Ses İşleme Bildirimi";

            Text body = GetOrCreateText(card.transform, "Body", uiFont, 15, FontStyle.Normal, new Color32(226, 232, 238, 255));
            RectTransform brt = body.rectTransform;
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -54f);
            brt.sizeDelta = new Vector2(-36f, 110f);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.25f;
            body.text =
                "Mikrofonla kaydedilen ses verisi yalnızca sen kaydet dediğinde yerel ara sunucu üzerinden Google Gemini API ücretsiz katmanına gönderilir ve sağlayıcı tarafından işlenebilir. " +
                "Kayıt kalıcı dosyaya saklanmaz. Lütfen kişisel bilgi veya hassas ses kaydı paylaşma. Mikrofon kaydını onaylıyor musun?";

            Button acceptBtn = CreateButton(card.transform, "AcceptMicBtn", "Onayla ve Kayda Başla", new Color32(46, 138, 96, 255), Color.white, 15);
            RectTransform art = acceptBtn.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0.5f, 0f);
            art.anchorMax = new Vector2(0.5f, 0f);
            art.pivot = new Vector2(0.5f, 0f);
            art.anchoredPosition = new Vector2(-120f, 20f);
            art.sizeDelta = new Vector2(210f, 38f);
            acceptBtn.onClick.AddListener(() =>
            {
                if (DialogueManager.Instance != null) DialogueManager.Instance.ConfirmMicConsentAndStart();
            });

            Button cancelBtn = CreateButton(card.transform, "CancelMicBtn", "Vazgeç (Yazılı Devam)", new Color32(72, 80, 90, 255), Color.white, 15);
            RectTransform xlrt = cancelBtn.GetComponent<RectTransform>();
            xlrt.anchorMin = new Vector2(0.5f, 0f);
            xlrt.anchorMax = new Vector2(0.5f, 0f);
            xlrt.pivot = new Vector2(0.5f, 0f);
            xlrt.anchoredPosition = new Vector2(120f, 20f);
            xlrt.sizeDelta = new Vector2(210f, 38f);
            cancelBtn.onClick.AddListener(() =>
            {
                if (DialogueManager.Instance != null) DialogueManager.Instance.DeclineMicConsent();
            });

            consentOverlay.SetActive(false);
        }

        private static void PlaceHeaderRightButton(Button btn, float rightOffset, float width)
        {
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(rightOffset, 0f);
            rt.sizeDelta = new Vector2(width, 34f);
        }

        private void HandlePresetClicked(int index)
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.SubmitPresetQuestion(index);
        }

        private void HandleSendClicked()
        {
            if (DialogueManager.Instance != null && questionInputField != null)
            {
                DialogueManager.Instance.SubmitFreeTextQuestion(questionInputField.text);
            }
        }

        private void HandleInputEndEdit(string text)
        {
            if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) &&
                !string.IsNullOrWhiteSpace(text) &&
                DialogueManager.Instance != null)
            {
                DialogueManager.Instance.SubmitFreeTextQuestion(text);
            }
        }

        private void HandleMicClicked()
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.ToggleMicrophoneRecording();
        }

        private void HandleVoiceToggleClicked()
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.ToggleVoiceOutput();
        }

        private void HandleReplayVoiceClicked()
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.ReplayLastVoice();
        }

        private void HandleStopVoiceClicked()
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.StopVoicePlayback();
        }

        private void HandleCloseClicked()
        {
            if (DialogueManager.Instance != null) DialogueManager.Instance.CloseDialogue();
        }

        private static GameObject CreateImagePanel(Transform parent, string name, Color32 color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        private Button CreateButton(Transform parent, string name, string label, Color32 bgColor, Color textColor, int fontSize)
        {
            GameObject go = CreateImagePanel(parent, name, bgColor);
            Button btn = go.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(230, 236, 242, 255);
            colors.pressedColor = new Color32(195, 205, 215, 255);
            colors.disabledColor = new Color32(140, 146, 154, 160);
            btn.colors = colors;

            Text txt = GetOrCreateText(go.transform, "Label", uiFont, fontSize, FontStyle.Bold, textColor);
            StretchPadding(txt.rectTransform, 6f, 2f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            return btn;
        }

        private static void StretchPadding(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static Text GetOrCreateText(Transform parent, string name, Font font, int size, FontStyle style, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            if (existing == null) go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            if (txt == null) txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            return txt;
        }

        private static Font LoadTurkishFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 18);
            return font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
