using UnityEngine;
using UnityEngine.UI;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Mevcut HUD_Canvas üzerinde üst-orta konumda, FPS göstergesi ve alt etkileşim panelleriyle çakışmayan
    /// modern ve sade deprem aşama/durum bilgi şeridi oluşturur.
    /// </summary>
    public class EarthquakeHudController : MonoBehaviour
    {
        private const string BannerObjectName = "EarthquakePhaseBanner";

        private Image bannerBackground;
        private Image accentBar;
        private Text titleText;
        private Text subtitleText;

        private EarthquakePhase lastPhase = (EarthquakePhase)(-1);
        private int lastRemainingSec = -1;
        private int lastSecuredCount = -1;
        private int lastProtectionCode = -1;
        private bool hudBuilt;

        private string stageHeaderPrefix = string.Empty;
        private bool showSecuredCountInPrep = true;
        private string prepSubtitleOverride = string.Empty;

        public void SetStageContext(string prefix, bool showSecuredInPrep, string prepSubtitle)
        {
            stageHeaderPrefix = prefix ?? string.Empty;
            showSecuredCountInPrep = showSecuredInPrep;
            prepSubtitleOverride = prepSubtitle ?? string.Empty;
            if (hudBuilt)
            {
                RefreshBanner(true);
            }
        }

        private void Start()
        {
            BuildPhaseBannerOnExistingCanvas();
            RefreshBanner(true);
        }

        private void Update()
        {
            if (!hudBuilt)
            {
                return;
            }

            RefreshBanner(false);
        }

        private void BuildPhaseBannerOnExistingCanvas()
        {
            GameObject canvasObj = GameObject.Find("HUD_Canvas");
            if (canvasObj == null)
            {
                Canvas anyCanvas = FindObjectOfType<Canvas>();
                if (anyCanvas != null)
                {
                    canvasObj = anyCanvas.gameObject;
                }
            }

            if (canvasObj == null)
            {
                return;
            }

            Transform existing = canvasObj.transform.Find(BannerObjectName);
            GameObject bannerObj;
            if (existing != null)
            {
                bannerObj = existing.gameObject;
            }
            else
            {
                bannerObj = new GameObject(BannerObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bannerObj.transform.SetParent(canvasObj.transform, false);
            }

            RectTransform bannerRt = bannerObj.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 1.0f);
            bannerRt.anchorMax = new Vector2(0.5f, 1.0f);
            bannerRt.pivot = new Vector2(0.5f, 1.0f);
            bannerRt.anchoredPosition = new Vector2(0f, -14f);
            bannerRt.sizeDelta = new Vector2(560f, 66f);

            bannerBackground = bannerObj.GetComponent<Image>();
            bannerBackground.color = new Color32(18, 22, 28, 222);
            bannerBackground.raycastTarget = false;

            Font uiFont = LoadTurkishFont();

            accentBar = GetOrCreateChildImage(bannerObj.transform, "AccentBar");
            RectTransform accentRt = accentBar.rectTransform;
            accentRt.anchorMin = new Vector2(0f, 0f);
            accentRt.anchorMax = new Vector2(0f, 1f);
            accentRt.pivot = new Vector2(0f, 0.5f);
            accentRt.anchoredPosition = Vector2.zero;
            accentRt.sizeDelta = new Vector2(6f, 0f);
            accentBar.color = new Color32(74, 144, 194, 255);
            accentBar.raycastTarget = false;

            titleText = GetOrCreateChildText(bannerObj.transform, "PhaseTitleText", uiFont, 18, FontStyle.Bold);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0.52f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(18f, 2f);
            titleRt.offsetMax = new Vector2(-14f, -6f);
            titleText.alignment = TextAnchor.MiddleLeft;
            titleText.color = Color.white;
            titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            titleText.verticalOverflow = VerticalWrapMode.Overflow;
            titleText.raycastTarget = false;

            subtitleText = GetOrCreateChildText(bannerObj.transform, "PhaseSubtitleText", uiFont, 15, FontStyle.Normal);
            RectTransform subRt = subtitleText.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(1f, 0.52f);
            subRt.offsetMin = new Vector2(18f, 6f);
            subRt.offsetMax = new Vector2(-14f, -2f);
            subtitleText.alignment = TextAnchor.MiddleLeft;
            subtitleText.color = new Color32(226, 232, 238, 255);
            subtitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            subtitleText.verticalOverflow = VerticalWrapMode.Overflow;
            subtitleText.raycastTarget = false;

            hudBuilt = true;
        }

        private void RefreshBanner(bool force)
        {
            EarthquakeManager manager = EarthquakeManager.Instance;
            if (manager == null || titleText == null || subtitleText == null)
            {
                return;
            }

            EarthquakePhase phase = manager.CurrentPhase;
            int remSec = Mathf.CeilToInt(manager.RemainingShakeTime);
            int secured = manager.SecuredObjectCount;
            int protCode = ComputeProtectionCode();

            if (!force &&
                phase == lastPhase &&
                remSec == lastRemainingSec &&
                secured == lastSecuredCount &&
                protCode == lastProtectionCode)
            {
                return;
            }

            lastPhase = phase;
            lastRemainingSec = remSec;
            lastSecuredCount = secured;
            lastProtectionCode = protCode;

            switch (phase)
            {
                case EarthquakePhase.Preparation:
                    accentBar.color = new Color32(74, 144, 194, 255);
                    if (showSecuredCountInPrep)
                    {
                        titleText.text = string.IsNullOrEmpty(stageHeaderPrefix)
                            ? string.Format("HAZIRLIK AŞAMASI   |   Sabitlenen Eşya: {0}/{1}", secured, manager.TotalSecurableCount)
                            : string.Format("{0}   |   Sabitlenen: {1}/{2}", stageHeaderPrefix, secured, manager.TotalSecurableCount);
                    }
                    else
                    {
                        titleText.text = string.IsNullOrEmpty(stageHeaderPrefix)
                            ? "HAZIRLIK AŞAMASI"
                            : stageHeaderPrefix;
                    }
                    subtitleText.text = !string.IsNullOrEmpty(prepSubtitleOverride)
                        ? prepSubtitleOverride
                        : "Odaları gez, çevrendeki riskleri incele ve mobilyaları sabitle [E]";
                    break;

                case EarthquakePhase.Shaking:
                    titleText.text = string.Format("DEPREM SARSINTISI   |   Kalan Süre: {0} sn", remSec);
                    if (protCode == 3)
                    {
                        accentBar.color = new Color32(52, 168, 83, 255);
                        subtitleText.text = "Güvenli korunma alanındasın — Sarsıntı sona erene kadar korunmaya devam et";
                    }
                    else if (protCode == 5)
                    {
                        accentBar.color = new Color32(46, 158, 110, 255);
                        subtitleText.text = "Olduğun yerde başını ve enseni koruyorsun — Sarsıntı bitene kadar bekle";
                    }
                    else if (protCode == 6)
                    {
                        accentBar.color = new Color32(234, 179, 8, 255);
                        subtitleText.text = "Masa yok: Olduğun yerde başını ve enseni koru [T], başka odaya koşma";
                    }
                    else if (protCode == 7)
                    {
                        accentBar.color = new Color32(230, 126, 34, 255);
                        subtitleText.text = "Başka odaya veya çıkışa koşma! Olduğun yerde çömel [C/Ctrl] ve başını koru [T]";
                    }
                    else if (protCode == 2)
                    {
                        accentBar.color = new Color32(234, 179, 8, 255);
                        subtitleText.text = "Güvenli korunma alanındasın — Başını ve enseni koru, tutun [T]";
                    }
                    else if (protCode == 1)
                    {
                        accentBar.color = new Color32(234, 179, 8, 255);
                        subtitleText.text = "Güvenli korunma alanındasın — Çömel [C/Ctrl] ve Tutun [T]";
                    }
                    else if (protCode == 0)
                    {
                        accentBar.color = new Color32(220, 53, 69, 255);
                        subtitleText.text = "Tehlikeli bir konumdasın! Sağlam masa altında Çök-Kapan-Tutun yap";
                    }
                    else
                    {
                        accentBar.color = new Color32(230, 126, 34, 255);
                        subtitleText.text = "Deprem başladı! Sağlam masa altında Çök-Kapan-Tutun ([C/Ctrl] + [T])";
                    }
                    break;

                case EarthquakePhase.Evacuation:
                    accentBar.color = new Color32(46, 158, 110, 255);
                    titleText.text = "TAHLİYE AŞAMASI   |   Sarsıntı Sona Erdi";
                    subtitleText.text = "Ana çıkış kapısına git, [E] ile aç ve güvenli şekilde dışarı çık";
                    break;

                case EarthquakePhase.Completed:
                    accentBar.color = new Color32(52, 168, 83, 255);
                    titleText.text = "TAHLİYE TAMAMLANDI – Güvenli şekilde tahliye oldunuz.";
                    subtitleText.text = "Senaryoyu sıfırlayıp tekrar denemek için [F7] tuşuna basabilirsin";
                    break;
            }
        }

        private static int ComputeProtectionCode()
        {
            SafeZoneManager szm = SafeZoneManager.Instance;
            if (szm == null) return 4;
            if (szm.IsFullyProtected) return 3;
            if (szm.IsCrouchingInSafeZone) return 2;
            if (szm.IsPlayerInsideSafeZone) return 1;
            if (szm.IsHeadNeckProtectedInPlace) return 5;
            if (szm.IsInNoTableArea && szm.IsPlayerCrouching) return 6;
            if (szm.IsInNoTableArea) return 7;
            if (szm.IsInDangerZone) return 0;
            return 4;
        }

        private static Font LoadTurkishFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 18);
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
        }

        private static Image GetOrCreateChildImage(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            if (existing == null)
            {
                go.transform.SetParent(parent, false);
            }
            Image img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            return img;
        }

        private static Text GetOrCreateChildText(Transform parent, string childName, Font font, int size, FontStyle style)
        {
            Transform existing = parent.Find(childName);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            if (existing == null)
            {
                go.transform.SetParent(parent, false);
            }
            Text txt = go.GetComponent<Text>();
            if (txt == null) txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            return txt;
        }
    }
}
