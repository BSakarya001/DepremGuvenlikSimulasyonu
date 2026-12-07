namespace DepremSimulasyonuLauncher;

internal sealed class LauncherForm : Form
{
    private readonly ProcessCoordinator coordinator = new();

    private readonly TextBox txtApiKey;
    private readonly Button btnSaveKey;
    private readonly Button btnDeleteKey;
    private readonly Button btnLaunchOnline;
    private readonly Button btnLaunchOffline;
    private readonly Label lblKeyStatus;
    private readonly Label lblRuntimeStatus;

    public LauncherForm()
    {
        Text = "Deprem Güvenlik Simülasyonu – Başlatıcı";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(560, 410);
        BackColor = Color.FromArgb(24, 29, 36);
        ForeColor = Color.FromArgb(236, 240, 244);
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        var lblTitle = new Label
        {
            Text = "DEPREM GÜVENLİK SİMÜLASYONU",
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(24, 20),
            Size = new Size(512, 30)
        };

        var lblSubtitle = new Label
        {
            Text = "Yerel Gemini Ara Sunucu ve Güvenli Oyun Başlatıcısı (127.0.0.1:5088)",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.FromArgb(164, 178, 192),
            Location = new Point(24, 50),
            Size = new Size(512, 20)
        };

        // API Anahtarı Bölümü
        var keyPanel = new Panel
        {
            Location = new Point(24, 84),
            Size = new Size(512, 148),
            BackColor = Color.FromArgb(33, 40, 49)
        };

        var lblKeyHeader = new Label
        {
            Text = "Gemini API Anahtarı (Ücretsiz Katman)",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(228, 236, 244),
            Location = new Point(16, 12),
            Size = new Size(300, 22)
        };

        lblKeyStatus = new Label
        {
            Location = new Point(318, 13),
            Size = new Size(178, 20),
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };

        txtApiKey = new TextBox
        {
            Location = new Point(16, 44),
            Size = new Size(480, 28),
            BackColor = Color.FromArgb(44, 52, 62),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true,
            PlaceholderText = "Google AI Studio API anahtarını buraya yapıştır..."
        };

        btnSaveKey = CreateStyledButton("Anahtarı Kaydet / Güncelle", new Point(16, 82), new Size(232, 34), Color.FromArgb(52, 110, 160));
        btnSaveKey.Click += HandleSaveKeyClicked;

        btnDeleteKey = CreateStyledButton("Kayıtlı Anahtarı Sil", new Point(264, 82), new Size(232, 34), Color.FromArgb(98, 56, 62));
        btnDeleteKey.Click += HandleDeleteKeyClicked;

        var lblPrivacy = new Label
        {
            Text = "Anahtar yalnızca Windows DPAPI (CurrentUser) ile LocalAppData altında şifreli saklanır.",
            Font = new Font("Segoe UI", 8.2f, FontStyle.Italic),
            ForeColor = Color.FromArgb(164, 176, 188),
            Location = new Point(16, 122),
            Size = new Size(480, 18)
        };

        keyPanel.Controls.AddRange(new Control[] { lblKeyHeader, lblKeyStatus, txtApiKey, btnSaveKey, btnDeleteKey, lblPrivacy });

        // Başlatma Butonları
        btnLaunchOnline = CreateStyledButton("Oyunu Başlat (Gemini + Sesli)", new Point(24, 248), new Size(248, 46), Color.FromArgb(42, 142, 94));
        btnLaunchOnline.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        btnLaunchOnline.Click += HandleLaunchOnlineClicked;

        btnLaunchOffline = CreateStyledButton("Çevrimdışı Başlat", new Point(288, 248), new Size(248, 46), Color.FromArgb(68, 78, 90));
        btnLaunchOffline.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        btnLaunchOffline.Click += HandleLaunchOfflineClicked;

        // Durum Kutusu
        var statusPanel = new Panel
        {
            Location = new Point(24, 310),
            Size = new Size(512, 78),
            BackColor = Color.FromArgb(30, 36, 44)
        };

        lblRuntimeStatus = new Label
        {
            Location = new Point(14, 10),
            Size = new Size(484, 58),
            ForeColor = Color.FromArgb(208, 224, 238),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Text = "Hazır. Gemini destekli sesli deneyim için anahtar kaydedip 'Oyunu Başlat'a, anahtarsız eğitim için 'Çevrimdışı Başlat'a tıklayın."
        };
        statusPanel.Controls.Add(lblRuntimeStatus);

        Controls.AddRange(new Control[] { lblTitle, lblSubtitle, keyPanel, btnLaunchOnline, btnLaunchOffline, statusPanel });

        coordinator.OnStatusChanged += UpdateStatusSafe;
        coordinator.OnRunningStateChanged += UpdateBusyStateSafe;
        FormClosing += HandleFormClosing;

        RefreshKeyStatusUi();
    }

    private static Button CreateStyledButton(string text, Point location, Size size, Color bg)
    {
        var btn = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(110, 124, 138);
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    private void RefreshKeyStatusUi()
    {
        bool hasKey = DpapiKeyStore.HasSavedKey();
        lblKeyStatus.Text = hasKey ? "Durum: Kayıtlı (Şifreli)" : "Durum: Kayıtlı Değil";
        lblKeyStatus.ForeColor = hasKey ? Color.FromArgb(116, 224, 150) : Color.FromArgb(242, 200, 118);
        btnDeleteKey.Enabled = hasKey && !coordinator.IsRunningOrLaunching;
    }

    private void HandleSaveKeyClicked(object? sender, EventArgs e)
    {
        string raw = txtApiKey.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw) || raw.Length < 10)
        {
            UpdateStatusSafe("Geçerli bir API anahtarı girin. Anahtar ekrana veya loglara yazdırılmaz.");
            return;
        }

        try
        {
            DpapiKeyStore.SaveKey(raw);
            txtApiKey.Text = string.Empty; // Bellekte/alanda açık kalmasın
            RefreshKeyStatusUi();
            UpdateStatusSafe("API anahtarı Windows DPAPI (CurrentUser) ile şifrelenerek güvenle kaydedildi.");
        }
        catch (Exception ex)
        {
            UpdateStatusSafe($"Anahtar kaydedilemedi: {ex.Message}");
        }
    }

    private void HandleDeleteKeyClicked(object? sender, EventArgs e)
    {
        try
        {
            DpapiKeyStore.DeleteKey();
            txtApiKey.Text = string.Empty;
            RefreshKeyStatusUi();
            UpdateStatusSafe("Kayıtlı API anahtarı silindi. İstediğiniz zaman yeni anahtar kaydedebilir veya Çevrimdışı Başlat'ı kullanabilirsiniz.");
        }
        catch (Exception ex)
        {
            UpdateStatusSafe($"Anahtar silinemedi: {ex.Message}");
        }
    }

    private async void HandleLaunchOnlineClicked(object? sender, EventArgs e)
    {
        var (ok, msg) = await coordinator.LaunchWithGeminiAsync();
        if (!ok)
        {
            UpdateStatusSafe(msg);
        }
    }

    private async void HandleLaunchOfflineClicked(object? sender, EventArgs e)
    {
        var (ok, msg) = await coordinator.LaunchOfflineAsync();
        if (!ok)
        {
            UpdateStatusSafe(msg);
        }
    }

    private void UpdateStatusSafe(string message)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => lblRuntimeStatus.Text = message);
        }
        else
        {
            lblRuntimeStatus.Text = message;
        }
    }

    private void UpdateBusyStateSafe(bool busy)
    {
        if (IsDisposed) return;
        Action apply = () =>
        {
            btnLaunchOnline.Enabled = !busy;
            btnLaunchOffline.Enabled = !busy;
            btnSaveKey.Enabled = !busy;
            btnDeleteKey.Enabled = !busy && DpapiKeyStore.HasSavedKey();
        };

        if (InvokeRequired) BeginInvoke(apply);
        else apply();
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        coordinator.Dispose();
    }
}
