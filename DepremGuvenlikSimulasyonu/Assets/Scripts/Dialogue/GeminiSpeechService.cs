using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// 6C: Yerel localhost ara sunucusu üzerinden Türkçe mikrofon kaydı (STT) ve sesli cevap (TTS) servisi.
    /// - Kullanıcı onayı olmadan mikrofon açılmaz.
    /// - Kayıt maksimum 10 saniye, 16 kHz mono PCM WAV, yalnızca kaydedilen örnekler gönderilir.
    /// - STT ve TTS için bağımsız 3 RPM yerel kota koruması uygulanır.
    /// - Tekrar dinleme yeni API isteği göndermeden mevcut AudioClip'i oynatır.
    /// - Deprem başladığında, ESC ile kapanışta veya F7 sıfırlamasında tüm kayıt/ses/ağ işlemleri iptal edilir.
    /// </summary>
    public class GeminiSpeechService : MonoBehaviour
    {
        [Header("Yerel Ara Sunucu Ses Uç Noktaları")]
        [SerializeField] private string transcribeEndpointUrl = "http://127.0.0.1:5088/api/speech/transcribe";
        [SerializeField] private string synthesizeEndpointUrl = "http://127.0.0.1:5088/api/speech/synthesize";
        [SerializeField] private int speechTimeoutSeconds = 18;

        [Header("Mikrofon ve Seslendirme Ayarları")]
        [SerializeField] private int targetSampleRate = 16000;
        [SerializeField] private float maxRecordDurationSeconds = 10.0f;
        [SerializeField] private float minRecordDurationSeconds = 0.35f;
        [SerializeField] private bool voiceOutputEnabled = true;

        private AudioSource speechAudioSource;
        private AudioClip recordingClip;
        private AudioClip lastResponseClip;
        private string activeMicDevice;
        private bool isRecording;
        private float recordStartTime;
        private int speechSessionId;

        private bool hasUserMicConsent;
        private bool isTranscribing;
        private bool isSynthesizing;
        private UnityWebRequest activeSttRequest;
        private UnityWebRequest activeTtsRequest;

        private readonly Queue<float> sttTimestamps = new Queue<float>();

        public bool IsRecording => isRecording;
        public bool IsTranscribing => isTranscribing;
        public bool IsSynthesizing => isSynthesizing;
        public bool VoiceOutputEnabled => voiceOutputEnabled;
        public bool HasUserMicConsent => hasUserMicConsent;
        public bool HasReplayableAudio => lastResponseClip != null;
        public bool IsPlayingAudio => speechAudioSource != null && speechAudioSource.isPlaying;
        public float CurrentRecordElapsed => isRecording ? Mathf.Max(0f, Time.realtimeSinceStartup - recordStartTime) : 0f;
        public float MaxRecordDuration => maxRecordDurationSeconds;

        public event Action<float> OnRecordingProgress;
        public event Action<string> OnRecordingAutoStopped;

        private void Awake()
        {
            EnsureAudioSource();
        }

        private void Update()
        {
            // Yalnızca aktif mikrofon kaydı sırasında süre takibi yapılır (boşta sıfır yük)
            if (!isRecording)
            {
                return;
            }

            float elapsed = Time.realtimeSinceStartup - recordStartTime;
            if (OnRecordingProgress != null)
            {
                OnRecordingProgress(elapsed);
            }

            if (elapsed >= maxRecordDurationSeconds)
            {
                if (OnRecordingAutoStopped != null)
                {
                    OnRecordingAutoStopped("10 saniye sınırına ulaşıldı.");
                }
            }
        }

        private void OnDestroy()
        {
            CancelAllSpeechAndMic(true);
        }

        public void ConfigureEndpoints(string transcribeUrl, string synthesizeUrl)
        {
            transcribeEndpointUrl = NormalizeLocalhost(transcribeUrl, "http://127.0.0.1:5088/api/speech/transcribe");
            synthesizeEndpointUrl = NormalizeLocalhost(synthesizeUrl, "http://127.0.0.1:5088/api/speech/synthesize");
            EnsureAudioSource();
        }

        public void GrantMicrophoneConsent()
        {
            hasUserMicConsent = true;
        }

        public void SetVoiceOutputEnabled(bool enabled)
        {
            voiceOutputEnabled = enabled;
            if (!enabled)
            {
                StopPlayback();
            }
        }

        public bool TryStartMicrophoneRecording(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (!hasUserMicConsent)
            {
                errorMessage = "Mikrofon kaydı için önce gizlilik onayı gereklidir.";
                return false;
            }

            if (isRecording || isTranscribing)
            {
                errorMessage = "Zaten aktif bir kayıt veya ses çözümleme işlemi var.";
                return false;
            }

            string[] devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                errorMessage = "Mikrofon bulunamadı. Sorunu yazılı olarak sorabilirsin.";
                return false;
            }

            // Kayıt başlarken konuşan nesne sesini durdur (mikrofona yankı gitmesin)
            StopPlayback();

            activeMicDevice = devices[0];
            int recSeconds = Mathf.CeilToInt(Mathf.Clamp(maxRecordDurationSeconds, 3f, 10f));

            try
            {
                DestroyClipSafe(ref recordingClip);
                recordingClip = Microphone.Start(activeMicDevice, false, recSeconds, targetSampleRate);
            }
            catch (Exception)
            {
                recordingClip = null;
            }

            if (recordingClip == null)
            {
                errorMessage = "Mikrofon erişimi başlatılamadı. Sorunu yazılı olarak sorabilirsin.";
                return false;
            }

            isRecording = true;
            recordStartTime = Time.realtimeSinceStartup;
            return true;
        }

        public void StopRecordingAndTranscribe(Action<bool, string> onCompleted)
        {
            if (!isRecording)
            {
                if (onCompleted != null) onCompleted(false, "Aktif mikrofon kaydı yok.");
                return;
            }

            int recordedSamples = 0;
            if (!string.IsNullOrEmpty(activeMicDevice))
            {
                recordedSamples = Microphone.GetPosition(activeMicDevice);
                Microphone.End(activeMicDevice);
            }

            isRecording = false;
            float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - recordStartTime);

            AudioClip clipToProcess = recordingClip;
            recordingClip = null;

            if (clipToProcess == null || recordedSamples <= 0 || elapsed < minRecordDurationSeconds)
            {
                DestroyClipSafe(ref clipToProcess);
                if (onCompleted != null) onCompleted(false, "Kayıt çok kısa veya boş. Tekrar dene ya da yazılı sor.");
                return;
            }

            int safeSampleCount = Mathf.Min(recordedSamples, clipToProcess.samples);
            float[] rawSamples = new float[safeSampleCount * clipToProcess.channels];
            clipToProcess.GetData(rawSamples, 0);
            int actualFreq = clipToProcess.frequency;
            int actualChannels = clipToProcess.channels;
            DestroyClipSafe(ref clipToProcess);

            // Çok kanallı mikrofon geldiyse mono'ya indirge
            float[] monoSamples;
            if (actualChannels == 1)
            {
                monoSamples = rawSamples;
            }
            else
            {
                monoSamples = new float[safeSampleCount];
                for (int i = 0; i < safeSampleCount; i++)
                {
                    monoSamples[i] = rawSamples[i * actualChannels];
                }
            }

            if (!WavUtility.HasAudibleSignal(monoSamples, safeSampleCount))
            {
                if (onCompleted != null) onCompleted(false, "Ses algılanamadı. Mikrofonu kontrol et veya yazılı sor.");
                return;
            }

            byte[] wavBytes = WavUtility.EncodeMono16BitWav(monoSamples, safeSampleCount, actualFreq);
            if (wavBytes == null || wavBytes.Length < 44)
            {
                if (onCompleted != null) onCompleted(false, "Ses verisi hazırlanamadı.");
                return;
            }

            if (!TryConsumeQuota(sttTimestamps, 3))
            {
                if (onCompleted != null) onCompleted(false, "Ses tanıma ücretsiz kota sınırında (3/dk). Sorunu yazılı sorabilirsin.");
                return;
            }

            int capturedSession = speechSessionId;
            StartCoroutine(SendTranscribeRoutine(wavBytes, capturedSession, onCompleted));
        }

        public void RequestSynthesizeAndPlay(string text, string voiceName, Action<bool, string> onCompleted)
        {
            if (!voiceOutputEnabled)
            {
                if (onCompleted != null) onCompleted(false, string.Empty);
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                if (onCompleted != null) onCompleted(false, string.Empty);
                return;
            }

            if (isSynthesizing)
            {
                AbortRequest(ref activeTtsRequest);
                isSynthesizing = false;
            }

            // Yetkili TTS kota denetimi sunucu tarafındaki RateLimitGuard + TtsMemoryCache üzerinden yapılır;
            // böylece önbellekten dönen sesler gereksiz kota tüketmez.
            int capturedSession = speechSessionId;
            StartCoroutine(SendSynthesizeRoutine(text.Trim(), voiceName, capturedSession, onCompleted));
        }

        public void StopPlayback()
        {
            if (speechAudioSource != null && speechAudioSource.isPlaying)
            {
                speechAudioSource.Stop();
            }
        }

        /// <summary>
        /// Mevcut AudioClip'i yeni API isteği göndermeden tekrar oynatır.
        /// </summary>
        public bool ReplayLastAudio()
        {
            if (!voiceOutputEnabled || lastResponseClip == null)
            {
                return false;
            }

            EnsureAudioSource();
            speechAudioSource.Stop();
            speechAudioSource.clip = lastResponseClip;
            speechAudioSource.Play();
            return true;
        }

        /// <summary>
        /// Deprem başladığında, panel ESC ile kapandığında veya F7/Tekrar Oyna çalıştığında tüm ses durumlarını iptal eder.
        /// </summary>
        public void CancelAllSpeechAndMic(bool clearCachedClip)
        {
            speechSessionId++;

            if (isRecording)
            {
                if (!string.IsNullOrEmpty(activeMicDevice))
                {
                    Microphone.End(activeMicDevice);
                }
                isRecording = false;
            }

            DestroyClipSafe(ref recordingClip);
            AbortRequest(ref activeSttRequest);
            AbortRequest(ref activeTtsRequest);
            isTranscribing = false;
            isSynthesizing = false;

            StopPlayback();

            if (clearCachedClip)
            {
                if (speechAudioSource != null)
                {
                    speechAudioSource.clip = null;
                }
                DestroyClipSafe(ref lastResponseClip);
            }
        }

        private IEnumerator SendTranscribeRoutine(byte[] wavBytes, int capturedSession, Action<bool, string> onCompleted)
        {
            isTranscribing = true;
            string payloadJson = JsonUtility.ToJson(new SttRequestDto
            {
                audioBase64 = Convert.ToBase64String(wavBytes),
                mimeType = "audio/wav"
            });

            using (UnityWebRequest uwr = new UnityWebRequest(transcribeEndpointUrl, UnityWebRequest.kHttpVerbPOST))
            {
                activeSttRequest = uwr;
                uwr.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payloadJson));
                uwr.downloadHandler = new DownloadHandlerBuffer();
                uwr.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                uwr.timeout = Mathf.Clamp(speechTimeoutSeconds, 6, 25);

                yield return uwr.SendWebRequest();

                if (activeSttRequest == uwr) activeSttRequest = null;
                isTranscribing = false;

                if (capturedSession != speechSessionId)
                {
                    yield break;
                }

                string bodyText = uwr.downloadHandler != null ? uwr.downloadHandler.text : string.Empty;
                SttResponseDto resp = null;
                if (!string.IsNullOrEmpty(bodyText))
                {
                    try { resp = JsonUtility.FromJson<SttResponseDto>(bodyText); } catch (Exception) { }
                }

                if (uwr.result == UnityWebRequest.Result.Success && resp != null && resp.ok && !string.IsNullOrWhiteSpace(resp.transcript))
                {
                    if (onCompleted != null) onCompleted(true, resp.transcript.Trim());
                    yield break;
                }

                // HTTP 429 (ProtocolError) veya diğer sunucu hata gövdelerindeki Türkçe mesajı doğrudan kullanıcıya ilet
                if (resp != null && !string.IsNullOrEmpty(resp.message))
                {
                    if (onCompleted != null) onCompleted(false, resp.message);
                    yield break;
                }

                if (uwr.responseCode == 429)
                {
                    if (onCompleted != null) onCompleted(false, "Ses tanıma için ücretsiz API kota sınırına ulaşıldı. Sorunu yazılı olarak sorabilirsin.");
                    yield break;
                }

                if (onCompleted != null) onCompleted(false, "Ses tanıma servisine ulaşılamadı; yazılı sorabilirsin.");
            }
        }

        private IEnumerator SendSynthesizeRoutine(string text, string voiceName, int capturedSession, Action<bool, string> onCompleted)
        {
            isSynthesizing = true;
            string payloadJson = JsonUtility.ToJson(new TtsRequestDto
            {
                text = text,
                voiceName = string.IsNullOrEmpty(voiceName) ? "Kore" : voiceName
            });

            using (UnityWebRequest uwr = new UnityWebRequest(synthesizeEndpointUrl, UnityWebRequest.kHttpVerbPOST))
            {
                activeTtsRequest = uwr;
                uwr.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payloadJson));
                uwr.downloadHandler = new DownloadHandlerBuffer();
                uwr.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                uwr.timeout = Mathf.Clamp(speechTimeoutSeconds, 6, 25);

                yield return uwr.SendWebRequest();

                if (activeTtsRequest == uwr) activeTtsRequest = null;
                isSynthesizing = false;

                if (capturedSession != speechSessionId || !voiceOutputEnabled)
                {
                    yield break;
                }

                string bodyText = uwr.downloadHandler != null ? uwr.downloadHandler.text : string.Empty;
                TtsResponseDto resp = null;
                if (!string.IsNullOrEmpty(bodyText))
                {
                    try { resp = JsonUtility.FromJson<TtsResponseDto>(bodyText); } catch (Exception) { }
                }

                if (uwr.result == UnityWebRequest.Result.Success && resp != null && resp.ok && !string.IsNullOrEmpty(resp.audioWavBase64))
                {
                    byte[] audioBytes = null;
                    try { audioBytes = Convert.FromBase64String(resp.audioWavBase64); } catch (Exception) { }

                    AudioClip decoded = WavUtility.DecodeWavOrPcmToAudioClip(
                        audioBytes,
                        resp.sampleRate > 0 ? resp.sampleRate : 24000,
                        resp.channels > 0 ? resp.channels : 1,
                        "ObjectVoiceReply");

                    if (decoded != null)
                    {
                        EnsureAudioSource();
                        speechAudioSource.Stop();
                        DestroyClipSafe(ref lastResponseClip);
                        lastResponseClip = decoded;
                        speechAudioSource.clip = lastResponseClip;
                        speechAudioSource.Play();

                        if (onCompleted != null) onCompleted(true, string.Empty);
                        yield break;
                    }
                }

                // HTTP 429 (ProtocolError) veya diğer sunucu hata gövdelerindeki Türkçe mesajı doğrudan kullanıcıya ilet
                if (resp != null && !string.IsNullOrEmpty(resp.message))
                {
                    if (onCompleted != null) onCompleted(false, resp.message);
                    yield break;
                }

                if (uwr.responseCode == 429)
                {
                    if (onCompleted != null) onCompleted(false, "Sesli yanıt için ücretsiz API kota sınırına ulaşıldı. Yanıt yazılı olarak ekranda gösteriliyor.");
                    yield break;
                }

                if (onCompleted != null) onCompleted(false, "Seslendirme servisine ulaşılamadı; yanıt yazılı gösteriliyor.");
            }
        }

        private void EnsureAudioSource()
        {
            if (speechAudioSource == null)
            {
                speechAudioSource = GetComponent<AudioSource>();
                if (speechAudioSource == null)
                {
                    speechAudioSource = gameObject.AddComponent<AudioSource>();
                }
                speechAudioSource.playOnAwake = false;
                speechAudioSource.loop = false;
                speechAudioSource.spatialBlend = 0f;
                speechAudioSource.volume = 0.92f;
            }
        }

        private static bool TryConsumeQuota(Queue<float> queue, int maxPerMinute)
        {
            float now = Time.realtimeSinceStartup;
            while (queue.Count > 0 && (now - queue.Peek()) > 60.0f)
            {
                queue.Dequeue();
            }
            if (queue.Count >= maxPerMinute)
            {
                return false;
            }
            queue.Enqueue(now);
            return true;
        }

        private static void AbortRequest(ref UnityWebRequest req)
        {
            if (req != null)
            {
                try { req.Abort(); } catch (Exception) { }
                req = null;
            }
        }

        private static void DestroyClipSafe(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        private static string NormalizeLocalhost(string candidate, string fallback)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return fallback;
            string trimmed = candidate.Trim();
            if (trimmed.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
            return fallback;
        }

        [Serializable]
        private class SttRequestDto
        {
            public string audioBase64;
            public string mimeType;
        }

        [Serializable]
        private class SttResponseDto
        {
            public bool ok;
            public string transcript;
            public string modelUsed;
            public string errorCode;
            public string message;
        }

        [Serializable]
        private class TtsRequestDto
        {
            public string text;
            public string voiceName;
        }

        [Serializable]
        private class TtsResponseDto
        {
            public bool ok;
            public string audioWavBase64;
            public int sampleRate;
            public int channels;
            public string voiceUsed;
            public string modelUsed;
            public bool fromCache;
            public string errorCode;
            public string message;
        }
    }
}
