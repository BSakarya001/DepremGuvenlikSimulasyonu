using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Unity 2020.3.49f1 uyumlu, ana iş parçacığını engellemeyen yerel localhost Gemini ara sunucu istemcisi.
    /// API anahtarı Unity içinde asla tutulmaz. Hata, zaman aşımı, internet kesintisi veya kota sınırında
    /// otomatik olarak OfflineDialogueService'e geri döner.
    /// </summary>
    public class GeminiProxyDialogueService : IDialogueService
    {
        private readonly MonoBehaviour coroutineHost;
        private readonly IDialogueService offlineFallback;
        private readonly string endpointUrl;
        private readonly int timeoutSeconds;
        private readonly int maxRequestsPerMinute;
        private readonly float minIntervalSeconds;

        private readonly Queue<float> requestTimestamps = new Queue<float>();
        private bool isRequestInFlight;
        private float lastRequestRealtime = -100f;

        public string ServiceName => "GeminiProxyDialogueService";
        public bool IsRequestInFlight => isRequestInFlight;

        public GeminiProxyDialogueService(
            MonoBehaviour host,
            IDialogueService fallbackService,
            string localEndpointUrl = "http://127.0.0.1:5088/api/dialogue",
            int requestTimeoutSeconds = 10,
            int maxRpm = 12,
            float minSpacingSeconds = 1.5f)
        {
            coroutineHost = host;
            offlineFallback = fallbackService ?? new OfflineDialogueService();
            endpointUrl = NormalizeLocalhostUrl(localEndpointUrl);
            timeoutSeconds = Mathf.Clamp(requestTimeoutSeconds, 4, 20);
            maxRequestsPerMinute = Mathf.Clamp(maxRpm, 1, 15);
            minIntervalSeconds = Mathf.Clamp(minSpacingSeconds, 1.0f, 10.0f);
        }

        public void RequestResponse(DialogueRequest request, Action<DialogueResponse> onCompleted)
        {
            if (onCompleted == null)
            {
                return;
            }

            if (request == null || request.Context == null || coroutineHost == null || !coroutineHost.isActiveAndEnabled)
            {
                offlineFallback.RequestResponse(request, onCompleted);
                return;
            }

            // Aynı anda birden fazla ağ isteği gönderilmesini engelle
            if (isRequestInFlight)
            {
                offlineFallback.RequestResponse(request, onCompleted);
                return;
            }

            // Ücretsiz dakikalık kotayı (15 RPM) aşmamak için istemci tarafında da koruma uygula
            if (!TryConsumeLocalQuotaSlot())
            {
                offlineFallback.RequestResponse(request, onCompleted);
                return;
            }

            coroutineHost.StartCoroutine(SendProxyRequestRoutine(request, onCompleted));
        }

        private IEnumerator SendProxyRequestRoutine(DialogueRequest request, Action<DialogueResponse> onCompleted)
        {
            isRequestInFlight = true;
            bool delivered = false;

            ProxyRequestDto dto = new ProxyRequestDto
            {
                objectId = request.Context.ObjectId ?? string.Empty,
                objectDisplayName = request.Context.ObjectDisplayName ?? string.Empty,
                objectCategory = request.Context.ObjectCategory ?? string.Empty,
                roomName = request.Context.RoomName ?? string.Empty,
                isSecured = request.Context.IsSecured,
                isKitCollected = request.Context.IsKitCollected,
                isExitPathCleared = request.Context.IsExitPathCleared,
                currentPhase = request.Context.CurrentPhase.ToString(),
                questionId = request.QuestionId ?? string.Empty,
                userQuestionText = request.UserQuestionText ?? string.Empty,
                isPresetQuestion = request.IsPresetQuestion
            };

            string jsonBody = JsonUtility.ToJson(dto);
            byte[] bodyBytes = Encoding.UTF8.GetBytes(jsonBody);

            using (UnityWebRequest uwr = new UnityWebRequest(endpointUrl, UnityWebRequest.kHttpVerbPOST))
            {
                uwr.uploadHandler = new UploadHandlerRaw(bodyBytes);
                uwr.downloadHandler = new DownloadHandlerBuffer();
                uwr.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                uwr.timeout = timeoutSeconds;

                yield return uwr.SendWebRequest();

                bool isSuccess = uwr.result == UnityWebRequest.Result.Success && uwr.responseCode >= 200 && uwr.responseCode < 300;
                if (isSuccess && uwr.downloadHandler != null && !string.IsNullOrEmpty(uwr.downloadHandler.text))
                {
                    try
                    {
                        ProxyResponseDto parsed = JsonUtility.FromJson<ProxyResponseDto>(uwr.downloadHandler.text);
                        if (parsed != null && parsed.ok && !string.IsNullOrEmpty(parsed.answerText))
                        {
                            DialogueResponse response = new DialogueResponse
                            {
                                IsSuccess = true,
                                IsRecognizedQuestion = parsed.isRecognizedQuestion,
                                ResolvedTopicId = string.IsNullOrEmpty(parsed.resolvedTopicId) ? "unrecognized" : parsed.resolvedTopicId,
                                AnswerText = parsed.answerText,
                                SuggestedFollowUpQuestions = request.Context.SuggestedQuestions ?? new string[0],
                                SourceServiceName = string.IsNullOrEmpty(parsed.modelUsed) ? ServiceName : ("Gemini:" + parsed.modelUsed)
                            };

                            isRequestInFlight = false;
                            delivered = true;
                            onCompleted(response);
                        }
                    }
                    catch (Exception)
                    {
                        // JSON ayrıştırma hatasında sessizce çevrimdışı servise düş
                    }
                }
            }

            isRequestInFlight = false;

            if (!delivered)
            {
                offlineFallback.RequestResponse(request, onCompleted);
            }
        }

        private bool TryConsumeLocalQuotaSlot()
        {
            float now = Time.realtimeSinceStartup;
            if (now - lastRequestRealtime < minIntervalSeconds)
            {
                return false;
            }

            while (requestTimestamps.Count > 0 && (now - requestTimestamps.Peek()) > 60.0f)
            {
                requestTimestamps.Dequeue();
            }

            if (requestTimestamps.Count >= maxRequestsPerMinute)
            {
                return false;
            }

            requestTimestamps.Enqueue(now);
            lastRequestRealtime = now;
            return true;
        }

        /// <summary>
        /// Güvenlik kuralı: Unity istemcisi yalnızca localhost/127.0.0.1 adresindeki yerel ara sunucuya bağlanır.
        /// </summary>
        private static string NormalizeLocalhostUrl(string candidate)
        {
            const string defaultUrl = "http://127.0.0.1:5088/api/dialogue";
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return defaultUrl;
            }

            string trimmed = candidate.Trim();
            if (trimmed.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            return defaultUrl;
        }

        [Serializable]
        private class ProxyRequestDto
        {
            public string objectId;
            public string objectDisplayName;
            public string objectCategory;
            public string roomName;
            public bool isSecured;
            public bool isKitCollected;
            public bool isExitPathCleared;
            public string currentPhase;
            public string questionId;
            public string userQuestionText;
            public bool isPresetQuestion;
        }

        [Serializable]
        private class ProxyResponseDto
        {
            public bool ok;
            public bool isRecognizedQuestion;
            public string resolvedTopicId;
            public string answerText;
            public string modelUsed;
            public string errorCode;
        }
    }
}
