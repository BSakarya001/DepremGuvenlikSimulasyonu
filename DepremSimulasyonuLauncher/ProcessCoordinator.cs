using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;

namespace DepremSimulasyonuLauncher;

internal enum ProxyPortState
{
    Free,
    OurProxyRunning,
    ForeignProcessOnPort
}

/// <summary>
/// Yerel 127.0.0.1:5088 GeminiDialogueProxy ve Unity oyun sürecini güvenli biçimde yönetir.
/// - Yalnızca kendi başlattığı proxy alt sürecini kapatır; başka hiçbir sürece dokunmaz.
/// - Portta başka bir uygulama varsa anahtar göndermez ve müdahale etmez.
/// - Çevrimdışı modda Unity'ye --offline-dialogue parametresi iletilir.
/// </summary>
internal sealed class ProcessCoordinator : IDisposable
{
    private const string ExpectedServiceId = "DepremGuvenlikSimulasyonu.GeminiDialogueProxy";
    private const string HealthUrl = "http://127.0.0.1:5088/health";
    private const int ProxyPort = 5088;

    private readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromMilliseconds(1500) };
    private readonly object syncLock = new();

    private Process? ownedProxyProcess;
    private Process? activeGameProcess;
    private bool isBusy;

    public event Action<string>? OnStatusChanged;
    public event Action<bool>? OnRunningStateChanged;

    public bool IsRunningOrLaunching => isBusy || (activeGameProcess != null && !activeGameProcess.HasExited);

    public string? FindGameExecutable()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDir, "Game", "DepremGuvenlikSimulasyonu.exe"),
            Path.Combine(baseDir, "DepremGuvenlikSimulasyonu.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "DepremGuvenlikSimulasyonu", "Builds", "DepremGuvenlikSimulasyonu.exe"))
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public string? FindProxyExecutable()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDir, "Proxy", "GeminiDialogueProxy.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "GeminiDialogueProxy", "bin", "Release", "net9.0", "GeminiDialogueProxy.exe"))
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public async Task<(bool Ok, string Message)> LaunchWithGeminiAsync()
    {
        if (!TryEnterBusy())
        {
            return (false, "Oyun veya başlatma işlemi zaten çalışıyor.");
        }

        try
        {
            string? gameExe = FindGameExecutable();
            if (gameExe == null)
            {
                ExitBusy();
                return (false, "Unity oyun çıktısı (Game\\DepremGuvenlikSimulasyonu.exe) bulunamadı. Önce Unity'den Windows x64 Build alınmalıdır.");
            }

            if (!DpapiKeyStore.TryLoadKey(out string apiKey))
            {
                ExitBusy();
                return (false, "Kayıtlı Gemini API anahtarı bulunamadı. Anahtar kaydedin veya 'Çevrimdışı Başlat' seçeneğini kullanın.");
            }

            NotifyStatus("Yerel ara sunucu (127.0.0.1:5088) kontrol ediliyor...");
            ProxyPortState portState = await ProbePortAsync();

            if (portState == ProxyPortState.ForeignProcessOnPort)
            {
                ExitBusy();
                return (false, "127.0.0.1:5088 portu başka bir uygulama tarafından kullanılıyor. Güvenlik nedeniyle müdahale edilmedi ve anahtar gönderilmedi. 'Çevrimdışı Başlat' seçeneğini kullanabilirsiniz.");
            }

            if (portState == ProxyPortState.Free)
            {
                string? proxyExe = FindProxyExecutable();
                if (proxyExe == null)
                {
                    ExitBusy();
                    return (false, "Yerel ara sunucu (Proxy\\GeminiDialogueProxy.exe) bulunamadı. 'Çevrimdışı Başlat' seçeneğini kullanabilirsiniz.");
                }

                NotifyStatus("Yerel Gemini ara sunucusu başlatılıyor...");
                if (!StartOwnedProxy(proxyExe, apiKey))
                {
                    StopOwnedProxySafe();
                    ExitBusy();
                    return (false, "Yerel ara sunucu başlatılamadı.");
                }

                NotifyStatus("Ara sunucu sağlık kontrolü bekleniyor...");
                bool healthy = await WaitForHealthyProxyAsync(TimeSpan.FromSeconds(8));
                if (!healthy)
                {
                    StopOwnedProxySafe();
                    ExitBusy();
                    return (false, "Yerel ara sunucu sağlık kontrolünü geçemedi ve güvenli şekilde kapatıldı.");
                }
            }
            else
            {
                NotifyStatus("Çalışan yerel Gemini ara sunucusu doğrulandı.");
            }

            NotifyStatus("Deprem Güvenlik Simülasyonu başlatılıyor...");
            if (!StartUnityGame(gameExe, offlineMode: false))
            {
                StopOwnedProxySafe();
                ExitBusy();
                return (false, "Unity oyunu başlatılamadı; başlatılan yerel sunucu kapatıldı.");
            }

            NotifyStatus("Oyun çalışıyor. Oyun kapandığında yerel sunucu otomatik durdurulacaktır.");
            return (true, "Oyun başlatıldı.");
        }
        catch (Exception ex)
        {
            StopOwnedProxySafe();
            ExitBusy();
            return (false, $"Başlatma sırasında hata oluştu: {ex.Message}");
        }
    }

    public Task<(bool Ok, string Message)> LaunchOfflineAsync()
    {
        if (!TryEnterBusy())
        {
            return Task.FromResult((false, "Oyun veya başlatma işlemi zaten çalışıyor."));
        }

        try
        {
            string? gameExe = FindGameExecutable();
            if (gameExe == null)
            {
                ExitBusy();
                return Task.FromResult((false, "Unity oyun çıktısı (Game\\DepremGuvenlikSimulasyonu.exe) bulunamadı. Önce Unity'den Windows x64 Build alınmalıdır."));
            }

            // Çevrimdışı mod: proxy başlatılmaz, anahtar okunmaz, Unity'ye --offline-dialogue parametresi verilir
            NotifyStatus("Oyun çevrimdışı eğitim modunda başlatılıyor...");
            if (!StartUnityGame(gameExe, offlineMode: true))
            {
                ExitBusy();
                return Task.FromResult((false, "Unity oyunu çevrimdışı modda başlatılamadı."));
            }

            NotifyStatus("Oyun çevrimdışı modda çalışıyor (Gemini API çağrısı yapılmaz).");
            return Task.FromResult((true, "Oyun çevrimdışı başlatıldı."));
        }
        catch (Exception ex)
        {
            ExitBusy();
            return Task.FromResult((false, $"Çevrimdışı başlatma hatası: {ex.Message}"));
        }
    }

    public async Task<ProxyPortState> ProbePortAsync()
    {
        try
        {
            using HttpResponseMessage resp = await httpClient.GetAsync(HealthUrl);
            if (resp.IsSuccessStatusCode)
            {
                string json = await resp.Content.ReadAsStringAsync();
                if (IsVerifiedOurProxyHealth(json))
                {
                    return ProxyPortState.OurProxyRunning;
                }
            }
            return ProxyPortState.ForeignProcessOnPort;
        }
        catch
        {
            // HTTP yanıtı yoksa portun başka bir TCP servisi tarafından tutulup tutulmadığını kontrol et
            return IsTcpPortOpen() ? ProxyPortState.ForeignProcessOnPort : ProxyPortState.Free;
        }
    }

    private bool StartOwnedProxy(string proxyExePath, string apiKey)
    {
        string? workDir = Path.GetDirectoryName(proxyExePath);
        var psi = new ProcessStartInfo
        {
            FileName = proxyExePath,
            WorkingDirectory = string.IsNullOrEmpty(workDir) ? AppContext.BaseDirectory : workDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        // API anahtarı yalnızca proxy alt sürecinin ortam değişkenine aktarılır (argüman veya dosyaya yazılmaz)
        psi.Environment["GEMINI_API_KEY"] = apiKey;

        Process? proc = Process.Start(psi);
        if (proc == null)
        {
            return false;
        }

        ownedProxyProcess = proc;
        return true;
    }

    private bool StartUnityGame(string gameExePath, bool offlineMode)
    {
        string? workDir = Path.GetDirectoryName(gameExePath);
        var psi = new ProcessStartInfo
        {
            FileName = gameExePath,
            WorkingDirectory = string.IsNullOrEmpty(workDir) ? AppContext.BaseDirectory : workDir,
            UseShellExecute = false,
            Arguments = offlineMode ? "--offline-dialogue" : string.Empty
        };

        // Unity sürecine GEMINI_API_KEY kesinlikle aktarılmaz
        psi.Environment.Remove("GEMINI_API_KEY");

        Process? proc = Process.Start(psi);
        if (proc == null)
        {
            return false;
        }

        activeGameProcess = proc;
        activeGameProcess.EnableRaisingEvents = true;
        activeGameProcess.Exited += HandleGameProcessExited;
        return true;
    }

    private void HandleGameProcessExited(object? sender, EventArgs e)
    {
        StopOwnedProxySafe();
        CleanupGameHandle();
        ExitBusy();
        NotifyStatus("Oyun kapandı. Başlatıcıya ait yerel sunucu güvenli şekilde durduruldu.");
    }

    private async Task<bool> WaitForHealthyProxyAsync(TimeSpan maxWait)
    {
        DateTime deadline = DateTime.UtcNow + maxWait;
        while (DateTime.UtcNow < deadline)
        {
            if (ownedProxyProcess == null || ownedProxyProcess.HasExited)
            {
                return false;
            }

            try
            {
                using HttpResponseMessage resp = await httpClient.GetAsync(HealthUrl);
                if (resp.IsSuccessStatusCode)
                {
                    string json = await resp.Content.ReadAsStringAsync();
                    if (IsVerifiedOurProxyHealth(json))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Başlangıç ısınması sırasında tekrar dene
            }

            await Task.Delay(300);
        }

        return false;
    }

    private static bool IsVerifiedOurProxyHealth(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            bool statusOk = doc.RootElement.TryGetProperty("status", out JsonElement st) &&
                            string.Equals(st.GetString(), "ok", StringComparison.OrdinalIgnoreCase);
            bool serviceOk = doc.RootElement.TryGetProperty("service", out JsonElement srv) &&
                             string.Equals(srv.GetString(), ExpectedServiceId, StringComparison.Ordinal);
            return statusOk && serviceOk;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsTcpPortOpen()
    {
        try
        {
            using var tcp = new TcpClient();
            IAsyncResult ar = tcp.BeginConnect("127.0.0.1", ProxyPort, null, null);
            bool connected = ar.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(250));
            if (connected)
            {
                tcp.EndConnect(ar);
                return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    public void StopOwnedProxySafe()
    {
        lock (syncLock)
        {
            if (ownedProxyProcess == null) return;
            try
            {
                if (!ownedProxyProcess.HasExited)
                {
                    ownedProxyProcess.Kill(entireProcessTree: true);
                    ownedProxyProcess.WaitForExit(3000);
                }
            }
            catch
            {
                // Süreç zaten sonlanmış olabilir
            }
            finally
            {
                ownedProxyProcess.Dispose();
                ownedProxyProcess = null;
            }
        }
    }

    private void CleanupGameHandle()
    {
        lock (syncLock)
        {
            if (activeGameProcess != null)
            {
                activeGameProcess.Exited -= HandleGameProcessExited;
                activeGameProcess.Dispose();
                activeGameProcess = null;
            }
        }
    }

    private bool TryEnterBusy()
    {
        lock (syncLock)
        {
            if (isBusy || (activeGameProcess != null && !activeGameProcess.HasExited))
            {
                return false;
            }
            isBusy = true;
        }
        OnRunningStateChanged?.Invoke(true);
        return true;
    }

    private void ExitBusy()
    {
        lock (syncLock)
        {
            isBusy = false;
        }
        OnRunningStateChanged?.Invoke(false);
    }

    private void NotifyStatus(string message)
    {
        OnStatusChanged?.Invoke(message);
    }

    public void Dispose()
    {
        StopOwnedProxySafe();
        CleanupGameHandle();
        httpClient.Dispose();
    }
}
