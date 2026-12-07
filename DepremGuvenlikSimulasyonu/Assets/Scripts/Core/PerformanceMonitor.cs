using UnityEngine;
using UnityEngine.UI;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Core
{
    /// <summary>
    /// Hedef donanım (Intel Core i3-7020U, Intel HD Graphics 620) üzerinde gerçek zamanlı FPS,
    /// kare süresi (ms), oyuncu duruşu (Ayakta/Çömelmiş) ve aktif oda adını UGUI üzerinde gösterir.
    /// F3 tuşu ile açılıp kapatılabilir.
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        [Header("UGUI ve Oyuncu Referansları")]
        [SerializeField] private Text statsText;
        [SerializeField] private GameObject statsPanel;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private KeyCode toggleKey = KeyCode.F3;
        [SerializeField] private float refreshInterval = 0.25f;
        [Header("Donanım Isınma Koruması (60 FPS Sınırı & VSync Uyumu)")]
        [SerializeField] private int targetMaxFps = 60;
        [SerializeField] private int runtimeVSyncCount = 1;

        private float accumulatedTime;
        private int frameCount;
        private float currentFps;
        private float currentMs;
        private bool isVisible = true;

        private void Awake()
        {
            ApplyThermalSafeFrameRateLimit();
        }

        private void Start()
        {
            ApplyThermalSafeFrameRateLimit();
            if (playerController == null)
            {
                playerController = FindObjectOfType<PlayerController>();
            }
            ApplyCompactStatsHudStyle();
        }

        private void ApplyCompactStatsHudStyle()
        {
            // FPS ve teknik durum göstergesini sol üstte sade, küçük ve bilgilendirme mesajlarından tamamen ayrı tut
            if (statsPanel != null)
            {
                RectTransform srt = statsPanel.GetComponent<RectTransform>();
                if (srt != null)
                {
                    srt.anchorMin = new Vector2(0f, 1f);
                    srt.anchorMax = new Vector2(0f, 1f);
                    srt.pivot = new Vector2(0f, 1f);
                    srt.anchoredPosition = new Vector2(14f, -14f);
                    srt.sizeDelta = new Vector2(305f, 68f);
                }
                Image img = statsPanel.GetComponent<Image>();
                if (img != null) img.color = new Color(0.10f, 0.12f, 0.14f, 0.78f);
            }
            if (statsText != null)
            {
                try
                {
                    Font f = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial" }, 14);
                    if (f != null) statsText.font = f;
                }
                catch { }
                statsText.fontSize = 14;
                statsText.color = new Color(0.90f, 0.92f, 0.94f, 1.0f);
                statsText.lineSpacing = 1.12f;
                statsText.alignment = TextAnchor.MiddleLeft;
                RectTransform trt = statsText.rectTransform;
                if (trt != null)
                {
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = new Vector2(12f, 6f);
                    trt.offsetMax = new Vector2(-10f, -6f);
                }
            }
        }

        /// <summary>
        /// Intel Core i3-7020U ve Intel HD Graphics 620 donanımının gereksiz ısınmasını önlemek için
        /// mevcut QualitySettings.vSyncCount (1 = 60Hz VSync) ile uyumlu olarak Application.targetFrameRate = 60 sınırını uygular.
        /// Editör Game View'da VSync devre dışı kalsa bile targetFrameRate = 60 sayesinde FPS 60'ı aşmaz.
        /// </summary>
        public void ApplyThermalSafeFrameRateLimit()
        {
            int clampedTargetFps = Mathf.Clamp(targetMaxFps, 30, 60);
            if (QualitySettings.vSyncCount != runtimeVSyncCount)
            {
                QualitySettings.vSyncCount = Mathf.Clamp(runtimeVSyncCount, 0, 2);
            }
            if (Application.targetFrameRate != clampedTargetFps)
            {
                Application.targetFrameRate = clampedTargetFps;
            }
        }

        public void SetReferences(Text txt, GameObject panel, PlayerController player)
        {
            statsText = txt;
            statsPanel = panel;
            playerController = player;
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey))
            {
                isVisible = !isVisible;
                if (statsPanel != null)
                {
                    statsPanel.SetActive(isVisible);
                }
            }

            accumulatedTime += Time.unscaledDeltaTime;
            frameCount++;

            if (accumulatedTime >= refreshInterval)
            {
                currentFps = frameCount / accumulatedTime;
                currentMs = (accumulatedTime / Mathf.Max(1, frameCount)) * 1000.0f;
                accumulatedTime = 0f;
                frameCount = 0;

                if (isVisible && statsText != null)
                {
                    string roomName = GetCurrentRoomName();
                    string stance = (playerController != null && playerController.IsCrouching) ? "Çömelmiş (0.65m)" : "Ayakta (1.75m)";
                    statsText.text = string.Format(
                        "FPS: {0:F1} ({1:F1} ms)\nKonum: {2}\nDuruş: {3} [C] | [F3] Gizle",
                        currentFps,
                        currentMs,
                        roomName,
                        stance);
                }
            }
        }

        public string GetCurrentRoomName()
        {
            if (playerController == null)
            {
                return "Bilinmiyor";
            }

            Vector3 pos = playerController.transform.position;

            if (pos.z >= 2.00f)
            {
                return pos.x < 0.00f ? "Yatak Odası" : "Salon";
            }
            if (pos.z <= 0.20f)
            {
                return pos.x < 0.50f ? "Mutfak" : "Ev Girişi ve Çıkış Kapısı";
            }
            return "Koridor";
        }
    }
}
