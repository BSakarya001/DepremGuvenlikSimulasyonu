using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);

// Yalnızca yerel geri döngü (localhost) üzerinde dinle — dış ağa kapalı
builder.WebHost.UseUrls("http://127.0.0.1:5088");

builder.Services.AddHttpClient("GeminiApi", client =>
{
    int timeoutSec = builder.Configuration.GetValue<int>("Gemini:TimeoutSeconds", 10);
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSec, 4, 25));
});

builder.Services.AddHttpClient("GeminiSpeechApi", client =>
{
    int timeoutSec = builder.Configuration.GetValue<int>("Gemini:SpeechTimeoutSeconds", 18);
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSec, 6, 30));
});

builder.Services.AddSingleton<RateLimiterRegistry>();
builder.Services.AddSingleton<TtsMemoryCache>();

var app = builder.Build();

var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
};

// =========================================================================
// GET /health — LLM, STT ve TTS yapılandırma durumu (anahtar içeriği dönmez)
// =========================================================================
app.MapGet("/health", (IConfiguration config) =>
{
    bool hasKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GEMINI_API_KEY"));
    return Results.Json(new
    {
        status = "ok",
        service = "DepremGuvenlikSimulasyonu.GeminiDialogueProxy",
        model = ResolveModelId(config, "GEMINI_MODEL", "Gemini:Model", "gemini-3.1-flash-lite"),
        sttModel = ResolveModelId(config, "GEMINI_STT_MODEL", "Gemini:SttModel", "gemini-3.5-transcribe"),
        ttsModel = ResolveModelId(config, "GEMINI_TTS_MODEL", "Gemini:TtsModel", "gemini-3.8-flash-lite-tts"),
        apiKeyConfigured = hasKey,
        maxRequestsPerMinute = Math.Clamp(config.GetValue<int>("Gemini:MaxRequestsPerMinute", 12), 1, 15),
        sttMaxRequestsPerMinute = Math.Clamp(config.GetValue<int>("Gemini:SttMaxRequestsPerMinute", 3), 1, 3),
        ttsMaxRequestsPerMinute = Math.Clamp(config.GetValue<int>("Gemini:TtsMaxRequestsPerMinute", 3), 1, 3)
    }, jsonOptions);
});

// =========================================================================
// POST /api/dialogue — Mevcut 6B LLM uç noktası (12 RPM korumalı)
// =========================================================================
app.MapPost("/api/dialogue", async (
    ProxyDialogueRequest req,
    IHttpClientFactory httpFactory,
    RateLimiterRegistry limiters,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (req == null || string.IsNullOrWhiteSpace(req.UserQuestionText))
    {
        return Results.BadRequest(new ProxyDialogueResponse
        {
            Ok = false,
            ErrorCode = "INVALID_REQUEST",
            AnswerText = "Geçersiz soru isteği."
        });
    }

    string? apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        return Results.Json(new ProxyDialogueResponse
        {
            Ok = false,
            ErrorCode = "API_KEY_MISSING",
            AnswerText = "GEMINI_API_KEY ortam değişkeni tanımlı değil."
        }, jsonOptions, statusCode: (int)HttpStatusCode.ServiceUnavailable);
    }

    int rpmLimit = Math.Clamp(config.GetValue<int>("Gemini:MaxRequestsPerMinute", 12), 1, 15);
    if (!await limiters.Llm.TryAcquireAsync(rpmLimit, ct))
    {
        return Results.Json(new ProxyDialogueResponse
        {
            Ok = false,
            ErrorCode = "RATE_LIMITED",
            AnswerText = "Dakikalık ücretsiz kota sınırına ulaşıldı."
        }, jsonOptions, statusCode: (int)HttpStatusCode.TooManyRequests);
    }

    try
    {
        string modelId = ResolveModelId(config, "GEMINI_MODEL", "Gemini:Model", "gemini-3.1-flash-lite");
        int maxTokens = Math.Clamp(config.GetValue<int>("Gemini:MaxOutputTokens", 220), 80, 400);
        double temperature = Math.Clamp(config.GetValue<double>("Gemini:Temperature", 0.35), 0.0, 0.7);

        var payload = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = SafetyPromptBuilder.BuildSystemInstruction(req) } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = SafetyPromptBuilder.BuildUserPrompt(req) } }
                }
            },
            generationConfig = new
            {
                temperature,
                maxOutputTokens = maxTokens
            }
        };

        string endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelId)}:generateContent";
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpReq.Headers.Add("x-goog-api-key", apiKey.Trim());
        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        HttpClient client = httpFactory.CreateClient("GeminiApi");
        using HttpResponseMessage httpResp = await client.SendAsync(httpReq, ct);

        if (!httpResp.IsSuccessStatusCode)
        {
            string errCode = httpResp.StatusCode == HttpStatusCode.TooManyRequests ? "UPSTREAM_QUOTA" : "UPSTREAM_ERROR";
            return Results.Json(new ProxyDialogueResponse
            {
                Ok = false,
                ErrorCode = errCode,
                AnswerText = $"Gemini API yanıt vermedi ({(int)httpResp.StatusCode})."
            }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
        }

        string respJson = await httpResp.Content.ReadAsStringAsync(ct);
        string? extractedText = ExtractGeminiCandidateText(respJson);
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return Results.Json(new ProxyDialogueResponse
            {
                Ok = false,
                ErrorCode = "EMPTY_RESPONSE",
                AnswerText = "Model boş yanıt döndürdü."
            }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
        }

        string cleanedText = extractedText.Trim();
        if (SafetyPromptBuilder.ContainsUnsafeAdvice(cleanedText))
        {
            return Results.Json(new ProxyDialogueResponse
            {
                Ok = false,
                ErrorCode = "UNSAFE_FILTERED",
                AnswerText = "Güvenlik filtresi nedeniyle çevrimdışı yanıt kullanılacak."
            }, jsonOptions, statusCode: (int)HttpStatusCode.UnprocessableEntity);
        }

        var (isRecognized, topicId) = SafetyPromptBuilder.ClassifyQuestionTopic(req);

        return Results.Json(new ProxyDialogueResponse
        {
            Ok = true,
            IsRecognizedQuestion = isRecognized,
            ResolvedTopicId = topicId,
            AnswerText = cleanedText,
            ModelUsed = modelId
        }, jsonOptions);
    }
    catch (TaskCanceledException)
    {
        return Results.Json(new ProxyDialogueResponse
        {
            Ok = false,
            ErrorCode = "TIMEOUT",
            AnswerText = "Gemini API zaman aşımına uğradı."
        }, jsonOptions, statusCode: (int)HttpStatusCode.GatewayTimeout);
    }
    catch (Exception)
    {
        return Results.Json(new ProxyDialogueResponse
        {
            Ok = false,
            ErrorCode = "PROXY_EXCEPTION",
            AnswerText = "Yerel ara sunucu hatası."
        }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
    }
    finally
    {
        limiters.Llm.ReleaseFlight();
    }
});

// =========================================================================
// POST /api/speech/transcribe — Türkçe STT (Bağımsız 3 RPM korumalı, ses loglanmaz)
// =========================================================================
app.MapPost("/api/speech/transcribe", async (
    TranscribeRequest req,
    IHttpClientFactory httpFactory,
    RateLimiterRegistry limiters,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (req == null || string.IsNullOrWhiteSpace(req.AudioBase64))
    {
        return Results.BadRequest(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "INVALID_AUDIO",
            Message = "Ses verisi boş."
        });
    }

    int maxAudioBytes = Math.Clamp(config.GetValue<int>("Gemini:MaxAudioBytes", 600000), 32000, 1000000);
    byte[] rawAudio;
    try
    {
        rawAudio = Convert.FromBase64String(req.AudioBase64);
    }
    catch (FormatException)
    {
        return Results.BadRequest(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "INVALID_BASE64",
            Message = "Geçersiz ses formatı."
        });
    }

    if (rawAudio.Length < 44 || rawAudio.Length > maxAudioBytes)
    {
        return Results.BadRequest(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "AUDIO_SIZE_OUT_OF_RANGE",
            Message = "Ses kaydı boyutu izin verilen sınırın dışında."
        });
    }

    string? apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        return Results.Json(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "API_KEY_MISSING",
            Message = "GEMINI_API_KEY ortam değişkeni tanımlı değil."
        }, jsonOptions, statusCode: (int)HttpStatusCode.ServiceUnavailable);
    }

    int sttRpm = Math.Clamp(config.GetValue<int>("Gemini:SttMaxRequestsPerMinute", 3), 1, 3);
    if (!await limiters.Stt.TryAcquireAsync(sttRpm, ct))
    {
        return Results.Json(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "STT_RATE_LIMITED",
            Message = "Ses tanıma için dakikalık ücretsiz kota sınırına ulaşıldı. Sorunu yazılı olarak sorabilirsin."
        }, jsonOptions, statusCode: (int)HttpStatusCode.TooManyRequests);
    }

    try
    {
        string sttModel = ResolveModelId(config, "GEMINI_STT_MODEL", "Gemini:SttModel", "gemini-3.5-transcribe");
        string mimeType = string.IsNullOrWhiteSpace(req.MimeType) ? "audio/wav" : req.MimeType.Trim();

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = "Bu ses kaydındaki Türkçe konuşmayı yalnızca duyduğun kelimelerle, noktalama ekleyerek ve hiçbir açıklama yapmadan metne dönüştür. Anlaşılır konuşma yoksa boş yanıt ver." },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = mimeType,
                                data = req.AudioBase64
                            }
                        }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.0,
                maxOutputTokens = 120
            }
        };

        string endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(sttModel)}:generateContent";
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpReq.Headers.Add("x-goog-api-key", apiKey.Trim());
        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        HttpClient client = httpFactory.CreateClient("GeminiSpeechApi");
        using HttpResponseMessage httpResp = await client.SendAsync(httpReq, ct);

        if (!httpResp.IsSuccessStatusCode)
        {
            bool isQuota = httpResp.StatusCode == HttpStatusCode.TooManyRequests;
            string errBody = isQuota ? await httpResp.Content.ReadAsStringAsync(ct) : string.Empty;
            string errCode = isQuota ? "STT_UPSTREAM_QUOTA" : "STT_UPSTREAM_ERROR";
            string msg = isQuota
                ? BuildUpstreamQuotaMessage(errBody, isStt: true)
                : "Ses metne dönüştürülemedi; yazılı alanı kullanabilirsin.";
            int statusOut = isQuota ? (int)HttpStatusCode.TooManyRequests : (int)HttpStatusCode.BadGateway;
            return Results.Json(new TranscribeResponse
            {
                Ok = false,
                ErrorCode = errCode,
                Message = msg
            }, jsonOptions, statusCode: statusOut);
        }

        string respJson = await httpResp.Content.ReadAsStringAsync(ct);
        string transcript = (ExtractGeminiCandidateText(respJson) ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(transcript))
        {
            return Results.Json(new TranscribeResponse
            {
                Ok = false,
                ErrorCode = "EMPTY_TRANSCRIPT",
                Message = "Ses kaydında anlaşılır konuşma algılanamadı."
            }, jsonOptions);
        }

        return Results.Json(new TranscribeResponse
        {
            Ok = true,
            Transcript = transcript,
            ModelUsed = sttModel
        }, jsonOptions);
    }
    catch (TaskCanceledException)
    {
        return Results.Json(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "STT_TIMEOUT",
            Message = "Ses tanıma zaman aşımına uğradı."
        }, jsonOptions, statusCode: (int)HttpStatusCode.GatewayTimeout);
    }
    catch (Exception)
    {
        return Results.Json(new TranscribeResponse
        {
            Ok = false,
            ErrorCode = "STT_PROXY_EXCEPTION",
            Message = "Ses tanıma sırasında hata oluştu."
        }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
    }
    finally
    {
        limiters.Stt.ReleaseFlight();
    }
});

// =========================================================================
// POST /api/speech/synthesize — Türkçe TTS (Bağımsız 3 RPM + Bellek İçi Önbellek)
// =========================================================================
app.MapPost("/api/speech/synthesize", async (
    SynthesizeRequest req,
    IHttpClientFactory httpFactory,
    RateLimiterRegistry limiters,
    TtsMemoryCache ttsCache,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (req == null || string.IsNullOrWhiteSpace(req.Text))
    {
        return Results.BadRequest(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "INVALID_TEXT",
            Message = "Seslendirilecek metin boş."
        });
    }

    int maxLen = Math.Clamp(config.GetValue<int>("Gemini:MaxTtsTextLength", 600), 100, 1000);
    string cleanedSpeechText = SanitizeTextForSpeech(req.Text);
    if (string.IsNullOrWhiteSpace(cleanedSpeechText))
    {
        return Results.BadRequest(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "INVALID_TEXT",
            Message = "Seslendirilecek metin boş."
        });
    }
    if (cleanedSpeechText.Length > maxLen)
    {
        cleanedSpeechText = cleanedSpeechText.Substring(0, maxLen).Trim();
    }

    string voiceName = ResolveSafePrebuiltVoice(req.VoiceName);
    string ttsModel = ResolveModelId(config, "GEMINI_TTS_MODEL", "Gemini:TtsModel", "gemini-3.8-flash-lite-tts");
    string cacheKey = TtsMemoryCache.BuildKey(ttsModel, voiceName, cleanedSpeechText);

    // Önbellekte varsa yeni API isteği ve kota tüketmeden doğrudan döndür
    if (ttsCache.TryGet(cacheKey, out CachedTtsAudio? cached) && cached != null)
    {
        return Results.Json(new SynthesizeResponse
        {
            Ok = true,
            AudioWavBase64 = cached.WavBase64,
            SampleRate = cached.SampleRate,
            Channels = cached.Channels,
            VoiceUsed = voiceName,
            ModelUsed = ttsModel,
            FromCache = true
        }, jsonOptions);
    }

    string? apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        return Results.Json(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "API_KEY_MISSING",
            Message = "GEMINI_API_KEY ortam değişkeni tanımlı değil."
        }, jsonOptions, statusCode: (int)HttpStatusCode.ServiceUnavailable);
    }

    int ttsRpm = Math.Clamp(config.GetValue<int>("Gemini:TtsMaxRequestsPerMinute", 3), 1, 3);
    if (!await limiters.Tts.TryAcquireAsync(ttsRpm, ct))
    {
        return Results.Json(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "TTS_RATE_LIMITED",
            Message = "Seslendirme için dakikalık ücretsiz kota sınırına ulaşıldı; yanıt yazılı olarak gösteriliyor."
        }, jsonOptions, statusCode: (int)HttpStatusCode.TooManyRequests);
    }

    try
    {
        // 7A Düzeltmesi: Gemini TTS modelleri parts[].text içeriğini birebir transkript olarak okur.
        // Bu nedenle seslendirme talimatı eklenmez; yalnızca nesnenin temiz asıl Türkçe cevabı gönderilir.
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = cleanedSpeechText } }
                }
            },
            generationConfig = new
            {
                responseModalities = new[] { "AUDIO" },
                speechConfig = new
                {
                    voiceConfig = new
                    {
                        prebuiltVoiceConfig = new
                        {
                            voiceName
                        }
                    }
                }
            }
        };

        string endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(ttsModel)}:generateContent";
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpReq.Headers.Add("x-goog-api-key", apiKey.Trim());
        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        HttpClient client = httpFactory.CreateClient("GeminiSpeechApi");
        using HttpResponseMessage httpResp = await client.SendAsync(httpReq, ct);

        if (!httpResp.IsSuccessStatusCode)
        {
            bool isQuota = httpResp.StatusCode == HttpStatusCode.TooManyRequests;
            string errBody = isQuota ? await httpResp.Content.ReadAsStringAsync(ct) : string.Empty;
            string errCode = isQuota ? "TTS_UPSTREAM_QUOTA" : "TTS_UPSTREAM_ERROR";
            string msg = isQuota
                ? BuildUpstreamQuotaMessage(errBody, isStt: false)
                : "Sesli yanıt üretilemedi; yanıt yazılı olarak gösteriliyor.";
            int statusOut = isQuota ? (int)HttpStatusCode.TooManyRequests : (int)HttpStatusCode.BadGateway;
            return Results.Json(new SynthesizeResponse
            {
                Ok = false,
                ErrorCode = errCode,
                Message = msg
            }, jsonOptions, statusCode: statusOut);
        }

        string respJson = await httpResp.Content.ReadAsStringAsync(ct);
        if (!TryExtractGeminiInlineAudio(respJson, out string audioBase64, out string audioMime))
        {
            return Results.Json(new SynthesizeResponse
            {
                Ok = false,
                ErrorCode = "TTS_EMPTY_AUDIO",
                Message = "Model ses verisi döndürmedi."
            }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
        }

        byte[] rawBytes = Convert.FromBase64String(audioBase64);
        if (rawBytes.Length < 16)
        {
            return Results.Json(new SynthesizeResponse
            {
                Ok = false,
                ErrorCode = "TTS_INVALID_AUDIO",
                Message = "Dönen ses verisi geçersiz."
            }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
        }

        // Ham 24 kHz 16-bit mono PCM gelirse geçerli RIFF/WAV başlığına güvenle dönüştür; zaten WAV ise doğrula
        int sampleRate = ParseSampleRateFromMime(audioMime, 24000);
        int channels = 1;
        byte[] wavBytes = AudioPackaging.EnsureValidWav(rawBytes, sampleRate, channels, 16);
        string wavBase64 = Convert.ToBase64String(wavBytes);

        int maxCacheEntries = Math.Clamp(config.GetValue<int>("Gemini:MaxTtsCacheEntries", 32), 4, 64);
        ttsCache.Set(cacheKey, new CachedTtsAudio(wavBase64, sampleRate, channels), maxCacheEntries);

        return Results.Json(new SynthesizeResponse
        {
            Ok = true,
            AudioWavBase64 = wavBase64,
            SampleRate = sampleRate,
            Channels = channels,
            VoiceUsed = voiceName,
            ModelUsed = ttsModel,
            FromCache = false
        }, jsonOptions);
    }
    catch (TaskCanceledException)
    {
        return Results.Json(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "TTS_TIMEOUT",
            Message = "Seslendirme zaman aşımına uğradı."
        }, jsonOptions, statusCode: (int)HttpStatusCode.GatewayTimeout);
    }
    catch (Exception)
    {
        return Results.Json(new SynthesizeResponse
        {
            Ok = false,
            ErrorCode = "TTS_PROXY_EXCEPTION",
            Message = "Seslendirme sırasında hata oluştu."
        }, jsonOptions, statusCode: (int)HttpStatusCode.BadGateway);
    }
    finally
    {
        limiters.Tts.ReleaseFlight();
    }
});

Console.WriteLine(
    $"[GeminiDialogueProxy] Dinleniyor: http://127.0.0.1:5088 | " +
    $"LLM: {ResolveModelId(app.Configuration, "GEMINI_MODEL", "Gemini:Model", "gemini-3.1-flash-lite")} | " +
    $"STT: {ResolveModelId(app.Configuration, "GEMINI_STT_MODEL", "Gemini:SttModel", "gemini-3.5-transcribe")} | " +
    $"TTS: {ResolveModelId(app.Configuration, "GEMINI_TTS_MODEL", "Gemini:TtsModel", "gemini-3.8-flash-lite-tts")}");
app.Run();

static string ResolveModelId(IConfiguration config, string envVarName, string configKey, string fallback)
{
    string? envModel = Environment.GetEnvironmentVariable(envVarName);
    if (!string.IsNullOrWhiteSpace(envModel)) return envModel.Trim();
    string? cfgModel = config[configKey];
    return !string.IsNullOrWhiteSpace(cfgModel) ? cfgModel.Trim() : fallback;
}

static string ResolveSafePrebuiltVoice(string? requested)
{
    string[] allowed = { "Kore", "Puck", "Charon", "Fenrir", "Aoede", "Zephyr", "Leda", "Orus" };
    if (!string.IsNullOrWhiteSpace(requested))
    {
        string trimmed = requested.Trim();
        for (int i = 0; i < allowed.Length; i++)
        {
            if (string.Equals(allowed[i], trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return allowed[i];
            }
        }
    }
    return "Kore";
}

/// <summary>
/// Türkçe karakterleri ve cümle anlamını koruyarak yalnızca markdown biçimlendirme sembollerini (*, _, #, `) temizler.
/// </summary>
static string SanitizeTextForSpeech(string input)
{
    if (string.IsNullOrWhiteSpace(input)) return string.Empty;
    string s = input.Replace("**", string.Empty)
                    .Replace("__", string.Empty)
                    .Replace("`", string.Empty);
    s = Regex.Replace(s, @"(?m)^\s*#{1,6}\s+", string.Empty);
    s = Regex.Replace(s, @"(?m)^\s*[\*\-]\s+", string.Empty);
    s = s.Replace("*", string.Empty);
    s = Regex.Replace(s, @"[ \t]+", " ");
    return s.Trim();
}

/// <summary>
/// Google HTTP 429 yanıt gövdesinden (loglamadan) dakikalık/günlük kota ayrımı yapar;
/// ayrım net değilse kesin bekleme süresi belirtmeden anlaşılır Türkçe bildirim döndürür.
/// </summary>
static string BuildUpstreamQuotaMessage(string errorBody, bool isStt)
{
    string lower = string.IsNullOrEmpty(errorBody) ? string.Empty : errorBody.ToLowerInvariant();
    bool isDaily = lower.Contains("per day") || lower.Contains("daily") || lower.Contains("requestsperday") || lower.Contains("rpd");
    bool isPerMinute = lower.Contains("per minute") || lower.Contains("requestsperminute") || lower.Contains("rpm");

    string fallbackHint = isStt
        ? "Sorunu yazılı olarak sorabilirsin."
        : "Yanıt yazılı olarak ekranda gösteriliyor.";

    string featureName = isStt ? "Ses tanıma" : "Sesli yanıt";

    if (isDaily && !isPerMinute)
    {
        return $"{featureName} için ücretsiz günlük API kotasına ulaşıldı. {fallbackHint}";
    }
    if (isPerMinute && !isDaily)
    {
        return $"{featureName} için ücretsiz dakikalık API kotasına ulaşıldı. {fallbackHint}";
    }
    return $"{featureName} için ücretsiz API kota sınırına ulaşıldı. {fallbackHint}";
}

static int ParseSampleRateFromMime(string mime, int defaultRate)
{
    if (string.IsNullOrWhiteSpace(mime)) return defaultRate;
    Match m = Regex.Match(mime, @"rate=(\d+)", RegexOptions.IgnoreCase);
    if (m.Success && int.TryParse(m.Groups[1].Value, out int parsed) && parsed >= 8000 && parsed <= 48000)
    {
        return parsed;
    }
    return defaultRate;
}

static string? ExtractGeminiCandidateText(string json)
{
    using JsonDocument doc = JsonDocument.Parse(json);
    if (!doc.RootElement.TryGetProperty("candidates", out JsonElement candidates) || candidates.GetArrayLength() == 0)
    {
        return null;
    }

    JsonElement first = candidates[0];
    if (!first.TryGetProperty("content", out JsonElement content) ||
        !content.TryGetProperty("parts", out JsonElement parts) ||
        parts.GetArrayLength() == 0)
    {
        return null;
    }

    var sb = new StringBuilder();
    foreach (JsonElement part in parts.EnumerateArray())
    {
        if (part.TryGetProperty("text", out JsonElement textEl))
        {
            sb.Append(textEl.GetString());
        }
    }
    return sb.ToString();
}

static bool TryExtractGeminiInlineAudio(string json, out string base64Data, out string mimeType)
{
    base64Data = string.Empty;
    mimeType = "audio/L16;codec=pcm;rate=24000";

    using JsonDocument doc = JsonDocument.Parse(json);
    if (!doc.RootElement.TryGetProperty("candidates", out JsonElement candidates) || candidates.GetArrayLength() == 0)
    {
        return false;
    }

    JsonElement first = candidates[0];
    if (!first.TryGetProperty("content", out JsonElement content) ||
        !content.TryGetProperty("parts", out JsonElement parts))
    {
        return false;
    }

    foreach (JsonElement part in parts.EnumerateArray())
    {
        JsonElement inlineEl;
        bool hasInline = part.TryGetProperty("inlineData", out inlineEl) || part.TryGetProperty("inline_data", out inlineEl);
        if (!hasInline) continue;

        if (inlineEl.TryGetProperty("data", out JsonElement dataEl))
        {
            string? d = dataEl.GetString();
            if (!string.IsNullOrWhiteSpace(d))
            {
                base64Data = d;
                if (inlineEl.TryGetProperty("mimeType", out JsonElement m1) && !string.IsNullOrWhiteSpace(m1.GetString()))
                {
                    mimeType = m1.GetString()!;
                }
                else if (inlineEl.TryGetProperty("mime_type", out JsonElement m2) && !string.IsNullOrWhiteSpace(m2.GetString()))
                {
                    mimeType = m2.GetString()!;
                }
                return true;
            }
        }
    }

    return false;
}

sealed class ProxyDialogueRequest
{
    public string ObjectId { get; set; } = string.Empty;
    public string ObjectDisplayName { get; set; } = string.Empty;
    public string ObjectCategory { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public bool IsSecured { get; set; }
    public bool IsKitCollected { get; set; }
    public bool IsExitPathCleared { get; set; }
    public string CurrentPhase { get; set; } = "Preparation";
    public string QuestionId { get; set; } = string.Empty;
    public string UserQuestionText { get; set; } = string.Empty;
    public bool IsPresetQuestion { get; set; }
}

sealed class ProxyDialogueResponse
{
    public bool Ok { get; set; }
    public bool IsRecognizedQuestion { get; set; }
    public string ResolvedTopicId { get; set; } = string.Empty;
    public string AnswerText { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
}

sealed class TranscribeRequest
{
    public string AudioBase64 { get; set; } = string.Empty;
    public string MimeType { get; set; } = "audio/wav";
}

sealed class TranscribeResponse
{
    public bool Ok { get; set; }
    public string Transcript { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

sealed class SynthesizeRequest
{
    public string Text { get; set; } = string.Empty;
    public string VoiceName { get; set; } = "Kore";
}

sealed class SynthesizeResponse
{
    public bool Ok { get; set; }
    public string AudioWavBase64 { get; set; } = string.Empty;
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public string VoiceUsed { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public bool FromCache { get; set; }
    public string ErrorCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

sealed class RateLimiterRegistry
{
    public RateLimitGuard Llm { get; } = new();
    public RateLimitGuard Stt { get; } = new();
    public RateLimitGuard Tts { get; } = new();
}

sealed class RateLimitGuard
{
    private readonly SemaphoreSlim singleFlight = new(1, 1);
    private readonly ConcurrentQueue<DateTimeOffset> timestamps = new();
    private bool flightHeld;

    public async Task<bool> TryAcquireAsync(int maxPerMinute, CancellationToken ct)
    {
        if (!await singleFlight.WaitAsync(TimeSpan.FromMilliseconds(150), ct))
        {
            return false;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset cutoff = now.AddMinutes(-1);
        while (timestamps.TryPeek(out DateTimeOffset oldest) && oldest < cutoff)
        {
            timestamps.TryDequeue(out _);
        }

        if (timestamps.Count >= maxPerMinute)
        {
            singleFlight.Release();
            return false;
        }

        timestamps.Enqueue(now);
        flightHeld = true;
        return true;
    }

    public void ReleaseFlight()
    {
        if (flightHeld)
        {
            flightHeld = false;
            singleFlight.Release();
        }
    }
}

sealed record CachedTtsAudio(string WavBase64, int SampleRate, int Channels);

sealed class TtsMemoryCache
{
    private readonly ConcurrentDictionary<string, CachedTtsAudio> map = new();
    private readonly ConcurrentQueue<string> order = new();

    public static string BuildKey(string model, string voice, string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{model}|{voice}|{text}"));
        return Convert.ToHexString(hash);
    }

    public bool TryGet(string key, out CachedTtsAudio? value)
    {
        return map.TryGetValue(key, out value);
    }

    public void Set(string key, CachedTtsAudio value, int maxEntries)
    {
        if (map.TryAdd(key, value))
        {
            order.Enqueue(key);
            while (map.Count > maxEntries && order.TryDequeue(out string? oldest))
            {
                map.TryRemove(oldest, out _);
            }
        }
    }
}

static class AudioPackaging
{
    public static byte[] EnsureValidWav(byte[] inputBytes, int sampleRate, int channels, int bitsPerSample)
    {
        // Zaten geçerli RIFF/WAVE başlığı taşıyorsa doğrudan döndür
        if (inputBytes.Length >= 44 &&
            inputBytes[0] == 'R' && inputBytes[1] == 'I' && inputBytes[2] == 'F' && inputBytes[3] == 'F' &&
            inputBytes[8] == 'W' && inputBytes[9] == 'A' && inputBytes[10] == 'V' && inputBytes[11] == 'E')
        {
            return inputBytes;
        }

        // Ham 16-bit PCM verisini standart RIFF/WAVE içine sar
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = inputBytes.Length;

        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true);

        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); // PCM chunk size
        bw.Write((short)1); // PCM format
        bw.Write((short)channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write((short)bitsPerSample);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        bw.Write(inputBytes);
        bw.Flush();

        return ms.ToArray();
    }
}

static class SafetyPromptBuilder
{
    private static readonly CultureInfo TrCulture = new("tr-TR");

    public static string BuildSystemInstruction(ProxyDialogueRequest req)
    {
        string persona = BuildObjectPersona(req.ObjectCategory);
        string relevantState = BuildRelevantObjectState(req);

        return
            $"Sen bir 3D Deprem Güvenlik Simülasyonu içindeki konuşan nesnesin.\n" +
            $"Kimliğin: {req.ObjectDisplayName} (Oda: {req.RoomName}).\n" +
            $"Fiziksel Özelliğin: {persona}\n" +
            $"Güncel Durumun: {relevantState}\n\n" +
            "KONUŞMA VE GÜVENLİK KURALLARI:\n" +
            "1. Birinci tekil şahıs ('ben') ağzıyla, doğal, samimi ve anlaşılır TÜRKÇE konuş.\n" +
            "2. Yalnızca 2-3 cümleyle (yaklaşık 30-60 kelime) DOĞRUDAN oyuncunun sorduğu soruyu yanıtla. Markdown veya madde işareti kullanma.\n" +
            "3. Kendi fiziksel yapına, bulunduğun odaya ve güncel durumuna odaklan. Oyuncu sormadıkça her cevapta aynı genel deprem kurallarını (Çök-Kapan-Tutun, tahliye, çanta vb.) ezbere tekrarlama.\n" +
            "4. Oyuncu sarsıntı anını veya tahliyeyi sorarsa doğru bilgi ver: sarsıntı sırasında başka odaya, merdivene, balkona veya çıkışa koşulmamalı; sağlam masa altında Çök-Kapan-Tutun ile baş ve boyun korunmalı; tahliye yalnızca sarsıntı tamamen bitince koşullara göre yapılmalıdır.\n" +
            "5. ASLA tehlikeli tavsiye verme (sarsıntıda dışarı koş, kapı eşiğinde dur, merdivene in, balkona çık, asansöre bin kesinlikle yasaktır) ve yapısal hasar riskini yok sayan mutlak güvenlik garantisi ('kesinlikle hiçbir şey olmaz' gibi) verme.\n" +
            "6. Soru seninle veya deprem güvenliğiyle tamamen ilgisizse uydurma cevap üretme; kibarca yalnızca kendin ve deprem güvenliği hakkında bilgi verebildiğini söyle.";
    }

    private static string BuildObjectPersona(string category)
    {
        return category switch
        {
            "Wardrobe" => "Yatak odasında duran yüksek, ağır ve kapaklı bir gardıropsun; sabitlenmezsen öne devrilip kapıyı kapatabilirsin.",
            "Monitor" => "Çalışma masasının üzerinde duran cam ekranlı bir bilgisayar monitörüsün; sarsıntıda kayıp düşebilir ve camın kırılabilir.",
            "Television" => "Salonda TV ünitesi üzerinde duran geniş ekranlı bir televizyonsun; dengen yüksek olduğu için öne devrilme riskin var.",
            "Bookshelf" => "Salonda rafları kitaplarla dolu yüksek bir kitaplıksın; hem kendin devrilebilir hem raflarındaki kitapları düşürebilirsin.",
            "UpperCabinet" => "Mutfakta baş hizasının üzerinde duvara asılı bir üst dolapsın; içindeki tabak ve bardaklar düşebilir, bağlantıların zayıfsa yerinden oynayabilirsin.",
            "EarthquakeKit" => "Girişteki ayakkabılık üzerinde duran acil durum deprem çantasısın; su, el feneri, düdük, ilk yardım malzemesi ve önemli belgeler taşırsın.",
            "MainExitDoor" => "Evin dış bahçeye açılan ana çıkış kapısısın; tahliye yolunun açık kalması ve sarsıntı tamamen bittikten sonra güvenle açılman gerekir.",
            _ => "Ev içindeki bir nesnesin ve deprem güvenliği konusunda oyuncuyu bilgilendiriyorsun."
        };
    }

    private static string BuildRelevantObjectState(ProxyDialogueRequest req)
    {
        if (string.Equals(req.ObjectCategory, "MainExitDoor", StringComparison.OrdinalIgnoreCase))
        {
            string path = req.IsExitPathCleared
                ? "Önümdeki koli kaldırıldığı için tahliye yolum açık."
                : "Önümde geçişi zorlaştıran bir koli duruyor.";
            return $"{path} Mevcut aşama: {req.CurrentPhase}.";
        }

        if (string.Equals(req.ObjectCategory, "EarthquakeKit", StringComparison.OrdinalIgnoreCase))
        {
            string kit = req.IsKitCollected
                ? "Tahliye için hazırlandım ve alındım."
                : "Henüz alınmadım, ayakkabılık üzerinde bekliyorum.";
            return $"{kit} Mevcut aşama: {req.CurrentPhase}.";
        }

        string sec = req.IsSecured
            ? "Şu an duvara/zemine güvenli şekilde sabitlenmiş durumdayım."
            : "Şu an sabitlenmemiş durumdayım.";
        return $"{sec} Mevcut aşama: {req.CurrentPhase}.";
    }

    public static string BuildUserPrompt(ProxyDialogueRequest req)
    {
        return $"Oyuncunun sorusu: {req.UserQuestionText.Trim()}";
    }

    public static bool ContainsUnsafeAdvice(string answer)
    {
        string norm = Normalize(answer);
        string[] forbidden =
        {
            "kapi esiginde dur",
            "merdivenlerden in",
            "balkona cik",
            "balkondan atla",
            "asansor kullan",
            "sarsinti sirasinda disari kos",
            "hemen disari kos",
            "kesinlikle hicbir sey olmaz",
            "yuzde yuz guvendesin"
        };

        for (int i = 0; i < forbidden.Length; i++)
        {
            if (norm.Contains(forbidden[i]))
            {
                return true;
            }
        }
        return false;
    }

    public static (bool IsRecognized, string TopicId) ClassifyQuestionTopic(ProxyDialogueRequest req)
    {
        if (req.IsPresetQuestion && !string.IsNullOrWhiteSpace(req.QuestionId))
        {
            return (true, req.QuestionId.Trim());
        }

        string norm = Normalize(req.UserQuestionText);
        if (string.IsNullOrWhiteSpace(norm))
        {
            return (false, "unrecognized");
        }

        if (ContainsAny(norm, "icinde ne", "icerik", "neler var", "malzeme", "fener", "duduk", "ilk yardim"))
            return (true, "q_kit_contents");
        if (ContainsAny(norm, "tahliye", "ne zaman cik", "cikis", "kapidan", "sarsinti bit", "deprem bit", "koli", "engel"))
            return (true, "q_evacuation");
        if (ContainsAny(norm, "basladiginda", "sarsinti", "deprem aninda", "deprem olurken", "cok", "kapan", "tutun", "ne yapmaliyim"))
            return (true, "q_during_quake");
        if (ContainsAny(norm, "nasil guvenli", "sabitle", "onlem", "guvenli hale", "hazirla", "braket", "kanca"))
            return (true, "q_how_secure");
        if (ContainsAny(norm, "neden tehlikeli", "tehlike", "risk", "devril", "duser", "zarar", "yaralan", "deprem"))
            return (true, "q_why_dangerous");

        return (false, "unrecognized");
    }

    private static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        return input.Trim().ToLower(TrCulture)
            .Replace('ç', 'c').Replace('ğ', 'g').Replace('ı', 'i')
            .Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u');
    }

    private static bool ContainsAny(string text, params string[] keys)
    {
        for (int i = 0; i < keys.Length; i++)
        {
            if (text.Contains(keys[i])) return true;
        }
        return false;
    }
}
