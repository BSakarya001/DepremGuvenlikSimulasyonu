using System;
using System.Collections.Generic;
using UnityEngine;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Konuşan nesneler diyalog akışını, 6B yerel Gemini LLM bağlantısını, 6C Türkçe mikrofon/seslendirme
    /// kontrolünü, oyuncu kontrol kilidini ve 6A puanlama olaylarını yönetir.
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        [Header("Merkezi Konuşma Sistemi Kontrolü")]
        [SerializeField] private bool isDialogueSystemEnabled = true;

        [Header("6B Yerel Gemini Ara Sunucu Ayarları (API Anahtarı Sunucu Ortam Değişkenindedir)")]
        [SerializeField] private bool useLocalGeminiProxy = true;
        [SerializeField] private string localProxyEndpointUrl = "http://127.0.0.1:5088/api/dialogue";
        [SerializeField] private int requestTimeoutSeconds = 10;
        [SerializeField] private int maxRequestsPerMinute = 12;

        // 6A puanlama sistemi için benzersiz kimlikli eğitim olayları
        public event Action<string> OnObjectTalked;
        public event Action<string, string> OnValidQuestionAnswered;
        public event Action<string> OnEducationalInteractionCompleted;
        public event Action<bool> OnDialogueOpenStateChanged;

        private IDialogueService activeService;
        private OfflineDialogueService offlineService;
        private GeminiSpeechService speechService;
        private DialogueHudController hudController;
        private PlayerController playerController;

        private DialogueInteractable currentTarget;
        private bool isDialogueOpen;
        private bool isRequestPending;
        private int activeDialogueSessionId;
        private bool forcedOfflineByLaunchArg;

        private readonly HashSet<string> talkedObjectIds = new HashSet<string>();
        private readonly HashSet<string> completedEducationKeys = new HashSet<string>();

        public bool IsDialogueSystemEnabled => isDialogueSystemEnabled;
        public bool IsDialogueOpen => isDialogueOpen;
        public bool IsRequestPending => isRequestPending;
        public DialogueInteractable CurrentTarget => currentTarget;
        public GeminiSpeechService SpeechService => speechService;
        public int UniqueTalkedObjectCount => talkedObjectIds.Count;
        public int UniqueCompletedEducationCount => completedEducationKeys.Count;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            forcedOfflineByLaunchArg = HasOfflineDialogueLaunchArg();
            if (forcedOfflineByLaunchArg)
            {
                useLocalGeminiProxy = false;
            }
            offlineService = new OfflineDialogueService();
            InitializeDialogueService();
        }

        private static bool HasOfflineDialogueLaunchArg()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--offline-dialogue", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private void Start()
        {
            hudController = GetComponent<DialogueHudController>();
            if (hudController == null) hudController = FindObjectOfType<DialogueHudController>();

            speechService = GetComponent<GeminiSpeechService>();
            if (speechService == null) speechService = FindObjectOfType<GeminiSpeechService>();

            if (speechService != null)
            {
                if (forcedOfflineByLaunchArg)
                {
                    speechService.SetVoiceOutputEnabled(false);
                }
                speechService.OnRecordingProgress += HandleRecordingProgress;
                speechService.OnRecordingAutoStopped += HandleRecordingAutoStopped;
            }

            playerController = FindObjectOfType<PlayerController>();

            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted += HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnScenarioReset += HandleScenarioReset;
                EarthquakeManager.Instance.OnWorldResetForStageTransition += HandleStageWorldReset;
            }
        }

        private void OnDestroy()
        {
            if (speechService != null)
            {
                speechService.OnRecordingProgress -= HandleRecordingProgress;
                speechService.OnRecordingAutoStopped -= HandleRecordingAutoStopped;
            }

            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted -= HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnScenarioReset -= HandleScenarioReset;
                EarthquakeManager.Instance.OnWorldResetForStageTransition -= HandleStageWorldReset;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (isDialogueOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseDialogue();
            }
        }

        private void InitializeDialogueService()
        {
            if (useLocalGeminiProxy)
            {
                activeService = new GeminiProxyDialogueService(
                    this,
                    offlineService,
                    localProxyEndpointUrl,
                    requestTimeoutSeconds,
                    maxRequestsPerMinute);
            }
            else
            {
                activeService = offlineService;
            }
        }

        public void ConfigureLocalGeminiProxy(bool enabled, string endpointUrl, int timeoutSec, int maxRpm)
        {
            useLocalGeminiProxy = enabled;
            if (!string.IsNullOrWhiteSpace(endpointUrl))
            {
                localProxyEndpointUrl = endpointUrl.Trim();
            }
            requestTimeoutSeconds = Mathf.Clamp(timeoutSec, 4, 20);
            maxRequestsPerMinute = Mathf.Clamp(maxRpm, 1, 15);
            if (offlineService == null) offlineService = new OfflineDialogueService();
            InitializeDialogueService();
        }

        public void SetDialogueSystemEnabled(bool enabled)
        {
            isDialogueSystemEnabled = enabled;
            if (!enabled)
            {
                if (speechService != null) speechService.CancelAllSpeechAndMic(true);
                if (isDialogueOpen) CloseDialogue();
                if (hudController != null) hudController.SetTalkPrompt(string.Empty);
            }
        }

        public void SetDialogueService(IDialogueService service)
        {
            if (service != null)
            {
                activeService = service;
            }
        }

        public void SetHoveredDialogueTarget(DialogueInteractable target)
        {
            if (hudController == null) return;

            if (isDialogueOpen || target == null || !target.CanStartDialogue())
            {
                hudController.SetTalkPrompt(string.Empty);
                return;
            }

            hudController.SetTalkPrompt(target.GetTalkPromptText());
        }

        public bool OpenDialogue(DialogueInteractable target)
        {
            if (!isDialogueSystemEnabled || target == null || !target.CanStartDialogue())
            {
                return false;
            }

            if (hudController == null) hudController = GetComponent<DialogueHudController>();
            if (speechService == null) speechService = GetComponent<GeminiSpeechService>();
            if (playerController == null) playerController = FindObjectOfType<PlayerController>();

            if (speechService != null)
            {
                speechService.CancelAllSpeechAndMic(true);
            }

            currentTarget = target;
            isDialogueOpen = true;
            isRequestPending = false;
            activeDialogueSessionId++;

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
            }

            DialogueContext ctx = target.BuildContext();
            if (hudController != null)
            {
                hudController.SetTalkPrompt(string.Empty);
                hudController.ShowDialogue(target, ctx);
                hudController.SetRequestPending(false, null);
                RefreshVoiceUiControls();
                if (forcedOfflineByLaunchArg)
                {
                    hudController.SetVoiceStatus("Çevrimdışı mod: Yalnızca yazılı eğitim cevapları kullanılabilir.");
                }
            }

            if (!string.IsNullOrEmpty(ctx.ObjectId) && talkedObjectIds.Add(ctx.ObjectId))
            {
                if (OnObjectTalked != null) OnObjectTalked(ctx.ObjectId);
            }

            if (OnDialogueOpenStateChanged != null) OnDialogueOpenStateChanged(true);
            return true;
        }

        public void SubmitPresetQuestion(int presetIndex)
        {
            if (!isDialogueOpen || isRequestPending || currentTarget == null || activeService == null) return;
            if (speechService != null && (speechService.IsRecording || speechService.IsTranscribing)) return;

            string[] ids = currentTarget.PresetQuestionIds;
            string[] texts = currentTarget.PresetQuestionTexts;
            if (ids == null || texts == null || presetIndex < 0 || presetIndex >= ids.Length || presetIndex >= texts.Length)
            {
                return;
            }

            DispatchRequest(new DialogueRequest
            {
                Context = currentTarget.BuildContext(),
                QuestionId = ids[presetIndex],
                UserQuestionText = texts[presetIndex],
                IsPresetQuestion = true
            });
        }

        public void SubmitFreeTextQuestion(string userQuestion)
        {
            if (!isDialogueOpen || isRequestPending || currentTarget == null || activeService == null) return;
            if (speechService != null && (speechService.IsRecording || speechService.IsTranscribing)) return;

            string trimmed = userQuestion != null ? userQuestion.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed)) return;

            DispatchRequest(new DialogueRequest
            {
                Context = currentTarget.BuildContext(),
                QuestionId = "free_text",
                UserQuestionText = trimmed,
                IsPresetQuestion = false
            });
        }

        // =========================================================================
        // 6C: MİKROFON (STT) VE SESLİ CEVAP (TTS) KONTROL METOTLARI
        // =========================================================================
        public void ToggleMicrophoneRecording()
        {
            if (!isDialogueOpen || isRequestPending) return;

            if (forcedOfflineByLaunchArg)
            {
                if (hudController != null) hudController.SetVoiceStatus("Çevrimdışı modda mikrofon kapalıdır; sorunu yazılı olarak sorabilirsin.");
                return;
            }

            if (speechService == null)
            {
                if (hudController != null) hudController.SetVoiceStatus("Ses servisi etkin değil; yazılı alanı kullanabilirsin.");
                return;
            }

            if (speechService.IsTranscribing)
            {
                return;
            }

            if (speechService.IsRecording)
            {
                StopMicAndRunTranscribe();
                return;
            }

            if (!speechService.HasUserMicConsent)
            {
                if (hudController != null) hudController.ShowMicConsentPrompt(true);
                return;
            }

            StartMicRecordingInternal();
        }

        public void ConfirmMicConsentAndStart()
        {
            if (hudController != null) hudController.ShowMicConsentPrompt(false);
            if (speechService == null || !isDialogueOpen) return;

            speechService.GrantMicrophoneConsent();
            StartMicRecordingInternal();
        }

        public void DeclineMicConsent()
        {
            if (hudController != null)
            {
                hudController.ShowMicConsentPrompt(false);
                hudController.SetVoiceStatus("Mikrofon açılmadı. Sorunu yazılı olarak sorabilirsin.");
            }
        }

        public void StopVoicePlayback()
        {
            if (speechService != null)
            {
                speechService.StopPlayback();
            }
            if (hudController != null)
            {
                hudController.SetVoiceStatus("Seslendirme durduruldu.");
            }
        }

        public void ReplayLastVoice()
        {
            if (!isDialogueOpen || speechService == null) return;

            if (speechService.ReplayLastAudio())
            {
                if (hudController != null) hudController.SetVoiceStatus("Yanıt tekrar oynatılıyor (yeni API isteği yok).");
            }
            else if (hudController != null)
            {
                hudController.SetVoiceStatus(speechService.VoiceOutputEnabled
                    ? "Tekrar dinlenecek sesli yanıt henüz yok."
                    : "Ses kapalı. Dinlemek için sesi aç.");
            }
        }

        public void ToggleVoiceOutput()
        {
            if (speechService == null) return;
            if (forcedOfflineByLaunchArg)
            {
                speechService.SetVoiceOutputEnabled(false);
                RefreshVoiceUiControls();
                if (hudController != null) hudController.SetVoiceStatus("Çevrimdışı modda sesli yanıt kapalıdır.");
                return;
            }
            speechService.SetVoiceOutputEnabled(!speechService.VoiceOutputEnabled);
            RefreshVoiceUiControls();
        }

        private void StartMicRecordingInternal()
        {
            string err;
            if (!speechService.TryStartMicrophoneRecording(out err))
            {
                if (hudController != null) hudController.SetVoiceStatus(err);
                return;
            }

            if (hudController != null)
            {
                hudController.SetMicrophoneButtonState(true);
                hudController.SetVoiceStatus("Dinleniyor... 0.0 / 10 sn");
            }
        }

        private void StopMicAndRunTranscribe()
        {
            int capturedSession = activeDialogueSessionId;

            if (hudController != null)
            {
                hudController.SetMicrophoneButtonState(false);
                hudController.SetVoiceStatus("Ses metne dönüştürülüyor...");
            }

            speechService.StopRecordingAndTranscribe((ok, textOrError) =>
            {
                if (!isDialogueOpen || capturedSession != activeDialogueSessionId)
                {
                    return;
                }

                if (hudController == null) return;

                if (ok)
                {
                    hudController.SetQuestionInputText(textOrError);
                    hudController.SetVoiceStatus("Metin hazır. Düzenleyip Gönder butonuna basabilirsin.");
                }
                else
                {
                    hudController.SetVoiceStatus(textOrError);
                }
            });
        }

        private void HandleRecordingProgress(float elapsedSec)
        {
            if (isDialogueOpen && hudController != null && speechService != null)
            {
                hudController.SetVoiceStatus(string.Format("Dinleniyor... {0:0.0} / {1:0} sn", elapsedSec, speechService.MaxRecordDuration));
            }
        }

        private void HandleRecordingAutoStopped(string reason)
        {
            if (isDialogueOpen && speechService != null && speechService.IsRecording)
            {
                StopMicAndRunTranscribe();
            }
        }

        private void DispatchRequest(DialogueRequest request)
        {
            isRequestPending = true;
            DialogueInteractable requestTarget = currentTarget;
            int capturedSessionId = activeDialogueSessionId;

            if (speechService != null)
            {
                speechService.StopPlayback();
            }

            if (hudController != null)
            {
                hudController.SetRequestPending(true, request.UserQuestionText);
                hudController.SetVoiceStatus("Yanıt hazırlanıyor...");
            }

            activeService.RequestResponse(request, response =>
            {
                isRequestPending = false;
                if (hudController != null)
                {
                    hudController.SetRequestPending(false, null);
                }

                // Deprem başladıysa, diyalog kapandıysa veya başka nesneye geçildiyse geciken yanıtı yok say
                if (!isDialogueOpen || capturedSessionId != activeDialogueSessionId || currentTarget != requestTarget || response == null)
                {
                    return;
                }

                if (hudController != null)
                {
                    hudController.DisplayConversationTurn(request.UserQuestionText, response);
                }

                // 6A Puanlama olayları (yazılı veya sesli aynı soru çift puan vermez)
                if (response.IsSuccess && response.IsRecognizedQuestion && request.Context != null)
                {
                    string objId = request.Context.ObjectId ?? string.Empty;
                    string topicId = response.ResolvedTopicId ?? string.Empty;

                    if (OnValidQuestionAnswered != null) OnValidQuestionAnswered(objId, topicId);

                    string uniqueKey = objId + ":" + topicId;
                    if (completedEducationKeys.Add(uniqueKey) && OnEducationalInteractionCompleted != null)
                    {
                        OnEducationalInteractionCompleted(uniqueKey);
                    }
                }

                bool usedOfflineFallback = string.Equals(response.SourceServiceName, "OfflineDialogueService", StringComparison.Ordinal);

                // 6C: Güvenlik kontrolünden geçen yanıtı TTS ile seslendir
                if (speechService != null && speechService.VoiceOutputEnabled &&
                    response.IsSuccess && !string.IsNullOrEmpty(response.AnswerText))
                {
                    string voiceProfile = ObjectVoiceProfiles.GetVoiceForCategory(
                        request.Context != null ? request.Context.ObjectCategory : string.Empty);

                    if (hudController != null)
                    {
                        hudController.SetVoiceStatus(usedOfflineFallback
                            ? "Çevrimdışı eğitim yanıtı kullanıldı. Sesli cevap hazırlanıyor..."
                            : "Sesli cevap hazırlanıyor...");
                    }

                    speechService.RequestSynthesizeAndPlay(response.AnswerText, voiceProfile, (ttsOk, ttsMsg) =>
                    {
                        if (!isDialogueOpen || capturedSessionId != activeDialogueSessionId) return;

                        RefreshVoiceUiControls();
                        if (hudController != null)
                        {
                            if (ttsOk)
                            {
                                hudController.SetVoiceStatus(usedOfflineFallback ? "Çevrimdışı eğitim yanıtı kullanıldı." : string.Empty);
                            }
                            else
                            {
                                hudController.SetVoiceStatus(ttsMsg);
                            }
                        }
                    });
                }
                else if (hudController != null)
                {
                    hudController.SetVoiceStatus(forcedOfflineByLaunchArg
                        ? "Çevrimdışı mod: Yalnızca yazılı eğitim cevapları kullanılabilir."
                        : (usedOfflineFallback ? "Çevrimdışı eğitim yanıtı kullanıldı." : string.Empty));
                }
            });
        }

        private void RefreshVoiceUiControls()
        {
            if (hudController == null) return;
            bool voiceOn = !forcedOfflineByLaunchArg && speechService != null && speechService.VoiceOutputEnabled;
            bool hasReplay = !forcedOfflineByLaunchArg && speechService != null && speechService.HasReplayableAudio;
            hudController.RefreshVoiceToolbar(voiceOn, hasReplay, forcedOfflineByLaunchArg);
        }

        public void CloseDialogue()
        {
            if (!isDialogueOpen) return;

            activeDialogueSessionId++;
            isRequestPending = false;
            isDialogueOpen = false;
            currentTarget = null;

            if (speechService != null)
            {
                speechService.CancelAllSpeechAndMic(true);
            }

            if (hudController != null)
            {
                hudController.SetRequestPending(false, null);
                hudController.ShowMicConsentPrompt(false);
                hudController.SetMicrophoneButtonState(false);
                hudController.SetVoiceStatus(string.Empty);
                hudController.HideDialogue();
            }

            if (playerController != null)
            {
                playerController.SetControlEnabled(true);
            }

            if (OnDialogueOpenStateChanged != null) OnDialogueOpenStateChanged(false);
        }

        private void HandleEarthquakeStarted()
        {
            if (speechService != null) speechService.CancelAllSpeechAndMic(true);
            if (isDialogueOpen) CloseDialogue();
            if (hudController != null) hudController.SetTalkPrompt(string.Empty);
        }

        private void HandleStageWorldReset()
        {
            if (speechService != null) speechService.CancelAllSpeechAndMic(true);
            if (isDialogueOpen) CloseDialogue();
        }

        private void HandleScenarioReset()
        {
            if (speechService != null) speechService.CancelAllSpeechAndMic(true);
            if (isDialogueOpen) CloseDialogue();

            talkedObjectIds.Clear();
            completedEducationKeys.Clear();

            if (hudController != null)
            {
                hudController.SetTalkPrompt(string.Empty);
                hudController.ClearTransientInput();
                hudController.SetVoiceStatus(string.Empty);
            }
        }
    }
}
