# Deprem Güvenlik Simülasyonu

**Deprem Güvenlik Simülasyonu**, ev içi deprem tehlikelerini uygulamalı olarak öğreten, iki aşamalı ("hazırlıksız" vs. "hazırlıklı") karşılaştırmalı deneyime sahip, **Unity 2020.3.49f1 LTS** tabanlı birinci şahıs (FPS) 3D afet eğitim simülasyonudur. Proje, ev içindeki 9 konuşabilen nesneyle Türkçe yazılı ve sesli (STT/TTS) eğitim diyalogu sunmak için **Google Gemini API** destekli yerel bir **ASP.NET Core (.NET 9)** ara sunucusu, **Windows DPAPI** anahtar koruma katmanı ve kurulumsuz çalışabilen bir **WinForms** masaüstü başlatıcı içerir.

---

## İçindekiler

1. [Projenin Adı ve Kısa Tanıtımı](#1-projenin-adı-ve-kısa-tanıtımı)
2. [Problem Tanımı](#2-problem-tanımı)
3. [Projenin Amacı ve Toplumsal Faydası](#3-projenin-amacı-ve-toplumsal-faydası)
4. [Projenin Özgün Yönleri](#4-projenin-özgün-yönleri)
5. [Hedef Kullanıcı Kitlesi](#5-hedef-kullanıcı-kitlesi)
6. [Kullanılan Teknolojiler ve Sürümleri](#6-kullanılan-teknolojiler-ve-sürümleri)
7. [Sistem Mimarisi](#7-sistem-mimarisi)
8. [Proje Klasör Yapısı](#8-proje-klasör-yapısı)
9. [Ev Tasarımı ve Odalar](#9-ev-tasarımı-ve-odalar)
10. [Konuşabilen 9 Nesnenin Listesi](#10-konuşabilen-9-nesnenin-listesi)
11. [Sabitlenebilir 12 Eşyanın Listesi](#11-sabitlenebilir-12-eşyanın-listesi)
12. [İki Aşamalı Deprem Senaryosu](#12-i̇ki-aşamalı-deprem-senaryosu)
13. [Deprem Fiziği ve Güvenli Alan Mekanizması](#13-deprem-fiziği-ve-güvenli-alan-mekanizması)
14. [Puanlama Algoritması](#14-puanlama-algoritması)
15. [Gemini LLM Entegrasyonu](#15-gemini-llm-entegrasyonu)
16. [STT ve TTS Çalışma Mantığı](#16-stt-ve-tts-çalışma-mantığı)
17. [Çevrimdışı Eğitim Sistemi](#17-çevrimdışı-eğitim-sistemi)
18. [API Kota ve Hata Yönetimi](#18-api-kota-ve-hata-yönetimi)
19. [DPAPI Anahtar Saklama ve Güvenlik Mimarisi](#19-dpapi-anahtar-saklama-ve-güvenlik-mimarisi)
20. [Windows Otomatik Başlatıcı](#20-windows-otomatik-başlatıcı)
21. [Kurulum ve Çalıştırma Rehberi](#21-kurulum-ve-çalıştırma-rehberi)
22. [Kendi Gemini API Anahtarını Oluşturma ve Kullanma](#22-kendi-gemini-api-anahtarını-oluşturma-ve-kullanma)
23. [Tüm Oyuncu Kontrolleri](#23-tüm-oyuncu-kontrolleri)
24. [Donanım Gereksinimleri ve Performans Optimizasyonları](#24-donanım-gereksinimleri-ve-performans-optimizasyonları)
25. [Test Sonuçları](#25-test-sonuçları)
26. [Bilinen Sınırlamalar](#26-bilinen-sınırlamalar)
27. [Gelecekte Yapılabilecek Geliştirmeler](#27-gelecekte-yapılabilecek-geliştirmeler)
28. [Akademik ve Toplumsal Katkılar](#28-akademik-ve-toplumsal-katkılar)

---

## 1. Projenin Adı ve Kısa Tanıtımı

**Deprem Güvenlik Simülasyonu**, kullanıcıların tek katlı gerçekçi bir ev ortamında deprem öncesi hazırlık (eşya sabitleme, çıkış yolunu açma, deprem çantasını kontrol etme), deprem anı doğru davranışı (**Çök–Kapan–Tutun**) ve deprem sonrası güvenli tahliye adımlarını yaşayarak öğrenmelerini sağlayan etkileşimli bir masaüstü eğitim yazılımıdır.

Kullanıcı aynı sarsıntı profilini önce **hazırlıksız** bir evde, ardından konuşan eşyalardan rehberlik alıp önlemlerini uyguladığı **hazırlıklı** bir evde deneyimler; simülasyon sonunda iki deneyimin fiziksel hasar, korunma ve tahliye sonuçları yan yana karşılaştırılır.

---

## 2. Problem Tanımı

Türkiye gibi yüksek sismik risk taşıyan bölgelerde deprem kaynaklı ev içi yaralanmaların ve tahliye gecikmelerinin önemli bir bölümü **yapısal olmayan tehlikelerden** (sabitlenmemiş gardırop, kitaplık, televizyon, monitör, mutfak dolabı, duvar tablosu/aynası ve çıkış yolunu tıkayan eşyalar) ve sarsıntı sırasındaki yanlış reflekslerden kaynaklanmaktadır.

Geleneksel broşür, afiş veya pasif video içerikleri bilgi aktarsa da:

- Sabitlenmemiş bir eşyanın sarsıntı anında oluşturduğu fiziksel riski somut biçimde göstermez,
- Çıkış yolundaki bir engelin tahliyeyi nasıl zorlaştırdığını deneyimletmez,
- Kullanıcının aklındaki spesifik sorulara ("Bu dolabı neden sabitlemeliyim?", "Deprem çantasını nerede saklamalıyım?") bağlama duyarlı yanıt vermez.

---

## 3. Projenin Amacı ve Toplumsal Faydası

Projenin temel amacı, ev içi yapısal olmayan riskleri ve doğru deprem davranışlarını **deneyimleyerek öğrenme** yöntemiyle kalıcı hale getirmektir.

Toplumsal faydaları:

- Ev içi tehlikelerin somut sonuçlarını güvenli bir sanal ortamda göstererek önlem alma motivasyonunu artırır.
- Çocuklardan yetişkinlere kadar farklı yaş gruplarına **Çök–Kapan–Tutun** ve güvenli tahliye refleksini uygulamalı olarak kazandırır.
- İnternet veya API anahtarı olmadan da tam çalışabilen **çevrimdışı eğitim modu** sayesinde okullar, belediyeler ve bireysel kullanıcılar için erişilebilir bir afet farkındalık aracı sunar.
- Düşük donanımlı (entegre grafikli) Windows bilgisayarlarda ek kurulum gerektirmeden çalışacak şekilde tasarlanmıştır.

---

## 4. Projenin Özgün Yönleri

- **İki Aşamalı Karşılaştırmalı Pedagoji:** Kullanıcı önce hazırlıksız evdeki yıkımı ve tahliye zorluğunu görür, ardından önlemleri kendisi uygulayarak aynı sarsıntıda oluşan farkı doğrudan ölçer.
- **Bağlam Farkında Konuşan Nesneler:** Evdeki 9 nesne, yalnızca sabit metin göstermek yerine bulunduğu oda, sabitlenme durumu, çıkış engeli durumu ve aktif aşama bilgisiyle **Gemini LLM** üzerinden eğitici, sakin ve nesneye özgü Türkçe cevaplar üretir; her nesne kategorisi için ayrı ses profiliyle seslendirilir.
- **Tam Güvenli Yerel Mimari:** API anahtarı asla Unity istemcisine veya proje klasörüne gömülmez; yalnızca kullanıcı profilinde **Windows DPAPI (`CurrentUser`)** ile şifrelenir ve yalnızca `127.0.0.1:5088` yerel ara sunucusu üzerinden kullanılır.
- **Kesintisiz Çevrimdışı Yedekleme:** İnternet kesintisi, API kotası dolması veya anahtar girilmemesi durumlarında Türkçe niyet eşleştirmeli yerel eğitim servisi otomatik devreye girer.
- **Tek Tıkla Kurulumsuz Dağıtım:** `.NET 9` self-contained başlatıcı + yerel ara sunucu + Unity `Win64` build tek taşınabilir klasörde birleştirilir.

---

## 5. Hedef Kullanıcı Kitlesi

- İlköğretim, ortaöğretim ve üniversite öğrencileri
- Aileler ve ev içi afet hazırlığı yapmak isteyen bireyler
- Afet bilinci eğitimi düzenleyen öğretmenler, eğitmenler ve yerel yönetimler
- Oyun tabanlı öğrenme (serious games) ve afet teknolojileri alanında çalışan akademisyenler ve geliştiriciler

---

## 6. Kullanılan Teknolojiler ve Sürümleri

| Bileşen | Teknoloji / Sürüm | Kullanım Amacı |
|---|---|---|
| **Oyun Motoru** | Unity `2020.3.49f1 LTS` (Built-in Render Pipeline) | 3D ev sahnesi, fizik simülasyonu, FPS kontrol ve UI |
| **Oyun Programlama Dili** | C# (Unity Scripting Runtime) | Etkileşim, deprem fiziği, senaryo akışı, diyalog ve puanlama |
| **Arayüz (Unity)** | `com.unity.ugui 1.0.0`, `com.unity.textmeshpro 3.0.6` | HUD panelleri, diyalog penceresi, kontrol listesi ve karşılaştırma ekranı |
| **Yerel Ara Sunucu (Proxy)** | ASP.NET Core Minimal API, `.NET 9.0` (`win-x64` self-contained) | `127.0.0.1:5088` üzerinde Gemini LLM / STT / TTS köprüsü ve kota koruması |
| **Masaüstü Başlatıcı** | Windows Forms (WinForms), `.NET 9.0-windows` (`win-x64` self-contained) | DPAPI anahtar yönetimi, proxy sağlık kontrolü ve tek tıkla başlatma |
| **Anahtar Güvenliği** | Windows DPAPI (`crypt32.dll`, `CryptProtectData` / `CryptUnprotectData`) | Kullanıcıya özel şifreli API anahtarı saklama |
| **Üretken Yapay Zekâ (LLM)** | Google Gemini API (`gemini-3.1-flash-lite`) | Bağlam farkında Türkçe güvenlik diyalogları |
| **Konuşmadan Metne (STT)** | Google Gemini API (`gemini-3.5-transcribe`) | 16 kHz mono WAV mikrofon kaydının Türkçe yazıya dökülmesi |
| **Metinden Konuşmaya (TTS)** | Google Gemini API (`gemini-3.8-flash-lite-tts`) | Nesne kategorisine göre hazır ses profilleriyle seslendirme |
| **Paketleme Otomasyonu** | PowerShell (`Publish_Windows_Release.ps1`) | Taşınabilir Windows 64-bit dağıtım paketinin oluşturulması |

---

## 7. Sistem Mimarisi

```mermaid
flowchart LR
    User["Kullanıcı (Windows 10/11 x64)"] --> Launcher["DepremSimulasyonuLauncher<br/>(.NET 9 WinForms)"]
    Launcher -->|"CryptProtectData / UnprotectData"| DPAPI["Windows DPAPI<br/>(%LOCALAPPDATA%\\DepremGuvenlikSimulasyonu)"]
    Launcher -->|"GEMINI_API_KEY (süreç ortam değişkeni)<br/>+ /health doğrulaması"| Proxy["GeminiDialogueProxy<br/>(ASP.NET Core, 127.0.0.1:5088)"]
    Launcher -->|"Süreç yaşam döngüsü yönetimi"| Unity["Unity 3D Simülasyon<br/>(DepremGuvenlikSimulasyonu.exe)"]

    subgraph UnityModules["Unity İstemci Modülleri"]
        direction TB
        Player["Player & Interaction<br/>(FPS, Raycast, 12 Sabitleme, Kapı, Koli)"]
        Quake["Earthquake & SafeZone<br/>(Fizik, Sarsıntı, Çök-Kapan-Tutun, Tahliye)"]
        Scenario["Scenario & Scoring<br/>(2 Aşama, 0-100 Puan, HUD, [L] Listesi)"]
        Dialogue["Dialogue & Speech<br/>(Online Proxy + Offline Yedek, WAV STT/TTS)"]
    end

    Unity --- UnityModules
    Dialogue -->|"HTTP localhost:5088<br/>/api/dialogue, /api/speech/*"| Proxy
    Dialogue -.->|"Anahtar yok / Çevrimdışı / Kota"| Offline["OfflineDialogueService<br/>(Yerel Türkçe Niyet Eşleştirme)"]
    Proxy -->|"HTTPS x-goog-api-key<br/>Rate Limit + TTS Cache"| Gemini["Google Gemini API<br/>(LLM + STT + TTS)"]
```

---

## 8. Proje Klasör Yapısı

```text
UnityDepremProjesi/
├── DepremGuvenlikSimulasyonu/              # Unity 2020.3.49f1 LTS projesi
│   ├── Assets/
│   │   ├── Scenes/
│   │   │   └── SampleScene.unity           # Tek sahneli 3D ev ve dış ortam
│   │   ├── Scripts/
│   │   │   ├── Core/                       # HouseSceneBuilder, PerformanceMonitor
│   │   │   ├── Dialogue/                   # DialogueManager, GeminiProxyDialogueService,
│   │   │   │                               # GeminiSpeechService, OfflineDialogueService,
│   │   │   │                               # ObjectVoiceProfiles, WavUtility, HUD
│   │   │   ├── Earthquake/                 # EarthquakeManager, EarthquakePhysicsBody,
│   │   │   │                               # EarthquakeCameraShake, SafeZoneManager,
│   │   │   │                               # SafeZoneTrigger, EvacuationExitTrigger
│   │   │   ├── Interaction/                # SecurableObject, DoorInteractable,
│   │   │   │                               # ExitObstacleInteractable, EarthquakeKitInteractable
│   │   │   ├── Player/                     # PlayerController, PlayerInteraction
│   │   │   └── Scenario/                   # ScenarioFlowManager, ScoreManager,
│   │   │                                   # ScoreHudController, ExperienceMetricsTracker,
│   │   │                                   # ComparisonResultController
│   │   ├── Materials/                      # Düşük maliyetli Built-in RP materyalleri
│   │   └── Textures/                       # Duvar tablosu ve yüzey dokuları
│   ├── Packages/manifest.json              # Unity paket bağımlılıkları
│   └── ProjectSettings/                    # Unity proje ve fizik ayarları
├── GeminiDialogueProxy/                    # ASP.NET Core (.NET 9) yerel ara sunucu
│   ├── Program.cs                          # /health, /api/dialogue, /api/speech/transcribe|synthesize
│   ├── appsettings.json                    # Model adları, RPM limitleri ve önbellek ayarları
│   └── GeminiDialogueProxy.csproj
├── DepremSimulasyonuLauncher/              # WinForms (.NET 9) masaüstü başlatıcı
│   ├── Program.cs
│   ├── LauncherForm.cs                     # API anahtarı girişi ve mod seçimi arayüzü
│   ├── DpapiKeyStore.cs                    # Windows DPAPI şifreleme/çözme katmanı
│   ├── ProcessCoordinator.cs               # Proxy + Oyun süreç yaşam döngüsü yöneticisi
│   └── DepremSimulasyonuLauncher.csproj
├── Publish_Windows_Release.ps1             # Taşınabilir Win64 paketleme betiği
├── BENI_OKU.txt                            # Son kullanıcı kurulumsuz kullanım kılavuzu
├── README.md                               # Proje dokümantasyonu
└── .gitignore                              # GitHub dışlama kuralları
```

---

## 9. Ev Tasarımı ve Odalar

Simülasyon, gerçekçi ölçülere ve oda geçişlerine sahip tek katlı bir konut ve çevre dış ortamından oluşur:

- **Yatak Odası:** Gardırop, çalışma masası, monitör, yatak, başucu detayları ve masa altı güvenli alan (`SafeZoneTrigger`).
- **Salon:** Televizyon ve TV ünitesi, kitaplık, duvar tablosu, oturma grubu, orta masa ve pencere kenarı risk bölgesi.
- **Mutfak:** Buzdolabı, ocak üstü davlumbaz, üç adet üst mutfak dolabı (Batı, Güney Sol, Güney Sağ), mutfak tezgâhı ve yemek masası altı güvenli alan.
- **Koridor:** Odaları birbirine bağlayan iç geçit ve duvara asılı koridor geyik tablosu (masa bulunmayan alanlarda yerinde baş–ense koruma senaryosu).
- **Giriş (Antre) ve Ana Çıkış:** Giriş duvar aynası, acil durum **Deprem Çantası**, çıkış yolunu tıkayan **Koli (Çıkış Engeli)** ve dış ortama açılan **Ana Çıkış Kapısı**.
- **Dış Ortam (Tahliye Alanı):** Evden dışarı çıkıldığında ulaşılan açık tahliye bölgesi (`EvacuationExitTrigger`), ağaçlar ve çevre düzenlemesi.

---

## 10. Konuşabilen 9 Nesnenin Listesi

2. Deneyim hazırlık aşamasında oyuncu aşağıdaki **9 konuşabilen nesneye** yaklaşıp `[F]` tuşu ile yazılı veya sesli soru sorabilir. Her kategori için sabit, sakin ve eğitici bir Gemini TTS ses profili tanımlanmıştır (`ObjectVoiceProfiles.cs`):

| # | Nesne Adı | Sahne Nesnesi | Oda | Kategori | Gemini Ses Profili |
|---|---|---|---|---|---|
| 1 | Yatak Odası Gardırobu | `Wardrobe_Bedroom` | Yatak Odası | `Wardrobe` | `Charon` |
| 2 | Çalışma Masası Monitörü | `Monitor_Bedroom` | Yatak Odası | `Monitor` | `Puck` |
| 3 | Salon Televizyonu | `Television_LivingRoom` | Salon | `Television` | `Orus` |
| 4 | Salon Kitaplığı | `Bookshelf_LivingRoom` | Salon | `Bookshelf` | `Fenrir` |
| 5 | Mutfak Üst Dolabı (Batı) | `Kitchen_UpperCabinet_West` | Mutfak | `UpperCabinet` | `Leda` |
| 6 | Mutfak Üst Dolabı (Güney Sol) | `Kitchen_UpperCabinet_SouthLeft` | Mutfak | `UpperCabinet` | `Leda` |
| 7 | Mutfak Üst Dolabı (Güney Sağ) | `Kitchen_UpperCabinet_SouthRight` | Mutfak | `UpperCabinet` | `Leda` |
| 8 | Deprem Çantası | `EarthquakeKit_Backpack` | Giriş | `EarthquakeKit` | `Kore` |
| 9 | Ana Çıkış Kapısı | `Door_4_MainExit` | Giriş | `MainExitDoor` | `Aoede` |

---

## 11. Sabitlenebilir 12 Eşyanın Listesi

2. Deneyim hazırlık aşamasında oyuncu evdeki **12 sabitlenebilir eşyayı** `[E]` tuşu ile sabitleyebilir. Hazırlık HUD panelindeki **`[L]` kontrol listesi**, sabitlenmemiş kalan eşyaları adları ve odalarıyla anlık olarak gösterir:

| # | Eşya Adı (Türkçe) | Sahne Nesnesi | Oda |
|---|---|---|---|
| 1 | Yatak Odası Gardırobu | `Wardrobe_Bedroom` | Yatak Odası |
| 2 | Çalışma Masası Monitörü | `Monitor_Bedroom` | Yatak Odası |
| 3 | Salon Duvar Tablosu | `WallPainting_LivingRoom` | Salon |
| 4 | Salon Televizyonu | `Television_LivingRoom` | Salon |
| 5 | Salon Kitaplığı | `Bookshelf_LivingRoom` | Salon |
| 6 | Mutfak Buzdolabı | `Refrigerator_Kitchen` | Mutfak |
| 7 | Mutfak Davlumbazı | `RangeHood_Kitchen` | Mutfak |
| 8 | Batı Üst Mutfak Dolabı | `Kitchen_UpperCabinet_West` | Mutfak |
| 9 | Güney Sol Üst Dolap | `Kitchen_UpperCabinet_SouthLeft` | Mutfak |
| 10 | Güney Sağ Üst Dolap | `Kitchen_UpperCabinet_SouthRight` | Mutfak |
| 11 | Koridor Geyik Tablosu | `Hallway_WallArt_Frame` | Koridor |
| 12 | Giriş Duvar Aynası | `Entrance_WallMirror` | Giriş |

---

## 12. İki Aşamalı Deprem Senaryosu

Simülasyon `ScenarioFlowManager.cs` tarafından yönetilen iki ardışık deneyimden oluşur:

1. **1. Deneyim – Hazırlıksız Deprem:**
   - Evdeki 12 eşya sabitlenmemiş, çıkış yolu koli ile engellenmiş durumdadır.
   - Kısa keşif süresinin ardından deprem başlar (`20 saniye` sarsıntı).
   - Oyuncu sabitlenmemiş eşyaların devrildiğini/yer değiştirdiğini doğrudan gözlemler, sarsıntı boyunca **Çök–Kapan–Tutun** uygular ve sarsıntı bitince engeli aşarak dışarı tahliye olur.
   - `ExperienceMetricsTracker` düşen/devrilen, yer değiştiren eşya, korunma süresi, çıkış yolu durumu ve tahliye sonucunu kaydeder.
2. **2. Deneyim – Hazırlıklı Deprem (Önlem + Puanlama):**
   - Ev başlangıç haline sıfırlanır; **konuşan nesneler (`[F]`)**, **eşya sabitleme (`[E]`)**, **çıkış yolunu açma (`[E]`)**, **deprem çantası kontrolü (`[E]`)** ve **`[L]` sabitlenmemiş eşya listesi** etkinleşir.
   - Oyuncu hazırlığını tamamladığında `[H]` tuşuna basarak onay verir (veya bekleme süresi dolduğunda) ikinci deprem başlar.
   - Sarsıntı ve tahliye tamamlandığında **Karşılaştırma ve Puanlama Ekranı** (`ComparisonResultController`) iki deneyimin sonuçlarını yan yana gösterir.

---

## 13. Deprem Fiziği ve Güvenli Alan Mekanizması

- **Deprem Aşamaları (`EarthquakeManager`):** `Preparation` → `Shaking` (`20.0 sn`) → `Evacuation` → `Completed`.
- **Fiziksel Tepki (`EarthquakePhysicsBody`):** Sabitlenmemiş nesneler `Rigidbody` kuvvet ve tork darbeleriyle sarsılır, kayar veya devrilir; sabitlenen nesneler sarsıntıda yerinde kalır.
- **Kamera ve Prosedürel Ses (`EarthquakeCameraShake`):** Sarsıntı şiddetine orantılı kamera titreşimi ile harici ses dosyası gerektirmeyen prosedürel uğultu (`rumble`) ve çarpma (`impact`) sesleri üretilir.
- **Çök–Kapan–Tutun (`SafeZoneManager` & `SafeZoneTrigger`):**
  - Sağlam masa altı (`SafeZoneTrigger`) içinde **`C` / `Ctrl`** ile çömelme ve **`T`** ile tutunma tam koruma sağlar.
  - Masa bulunmayan alanlarda (ör. koridor) çömelip **`T`** ile yerinde baş–ense koruma yapılabilir.
  - Pencere çevresi (`1.35 m` tehlike yarıçapı) ve sabitlenmemiş ağır eşyaların yakını tehlikeli bölge olarak izlenir ve oyuncuya anlık HUD uyarısı verilir.
- **Tahliye Güvenliği:** Sarsıntı sırasında çıkış kolisinin kaldırılması ve ana kapıdan dışarı koşulması engellenir; güvenli tahliye sarsıntı bittikten sonra açılır (`EvacuationExitTrigger`).

---

## 14. Puanlama Algoritması

2. Deneyim güvenlik puanı `ScoreManager.cs` tarafından **0–100** aralığında (`Mathf.Clamp(rawScore, 0, 100)`) deterministik olarak hesaplanır:

| Kriter | Puan | Koşul |
|---|---:|---|
| Yatak Odası Gardırobunu sabitleme (`Wardrobe_Bedroom`) | **+25** | Tek seferlik |
| Çalışma Masası Monitörünü sabitleme (`Monitor_Bedroom`) | **+20** | Tek seferlik |
| Çıkış yolundaki koliyi kaldırma (`ExitObstacleInteractable`) | **+20** | Tek seferlik |
| Doğru Çök–Kapan–Tutun davranışı | **+25** | Sarsıntı sırasında en az `6.0 saniye` geçerli koruma |
| Konuşan nesnelere geçerli güvenlik sorusu sorma | **+10** | `2` farklı geçerli soru (`+5 × 2`) |
| Tehlikeli alanda korunmasız kalma cezası | **-15** | Geçerli koruma sağlanamazsa ve tehlikeli alanda `≥ 4.0 saniye` kalınırsa (tek seferlik) |
| **Toplam Maksimum Puan** | **100** | `[0, 100]` aralığına sınırlandırılır |

> Ayrıca tüm 12 sabitlenebilir eşyanın durumu `ScoreHudController` ve karşılaştırma ekranındaki **Kalan Riskler** bölümünde ayrı olarak takip edilir.

---

## 15. Gemini LLM Entegrasyonu

- Unity istemcisi doğrudan Google sunucularına bağlanmaz; tüm istekler yerel ara sunucuya (`http://127.0.0.1:5088/api/dialogue`) gönderilir.
- Ara sunucu, `GEMINI_API_KEY` ortam değişkenini `x-goog-api-key` HTTP başlığına ekleyerek `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.1-flash-lite:generateContent` uç noktasına iletir.
- Her istekte nesnenin adı, odası, kategorisi, sabitlenme durumu, çıkış yolu durumu ve aktif deprem aşaması sistem yönergesine (`SafetyPromptBuilder`) eklenir.
- Üretim sınırları (`appsettings.json`): `MaxOutputTokens: 220`, `Temperature: 0.50`, HTTP zaman aşımı `10 saniye`.
- Yanıtlar kısa, sakin, çocuk/genç dostu ve Türkçe afet güvenliği odaklı olacak şekilde sınırlandırılır.

---

## 16. STT ve TTS Çalışma Mantığı

Sesli diyalog akışı `GeminiSpeechService.cs`, `WavUtility.cs` ve `GeminiDialogueProxy` üzerinden çalışır:

- **Konuşmadan Metne (STT – `/api/speech/transcribe`):**
  - Kullanıcı onayı olmadan mikrofon açılmaz.
  - Kayıt en fazla **10 saniye** (`min 0.35 sn`), **16 kHz mono 16-bit PCM WAV** formatındadır; yalnızca fiilen kaydedilen örnekler kırpılıp gönderilir (`MaxAudioBytes: 600000`).
  - `gemini-3.5-transcribe` modeli Türkçe metin döndürür ve metin otomatik olarak nesneye soru olarak iletilir.
- **Metinden Konuşmaya (TTS – `/api/speech/synthesize`):**
  - `gemini-3.8-flash-lite-tts` modeli, nesne kategorisinin hazır ses profilini (`ObjectVoiceProfiles`) kullanarak ses üretir (`MaxTtsTextLength: 600`).
  - Ara sunucu bellek içi **TTS önbelleği** (`TtsMemoryCache`, `32` kayıt) tutar; aynı metin tekrar istendiğinde ek API çağrısı yapılmaz.
  - Unity tarafındaki **"Tekrar Dinle"** butonu mevcut `AudioClip` nesnesini yeniden oynatır, yeni API isteği göndermez.
- **Güvenli Kesme:** Deprem başladığında, `ESC` ile diyalog kapatıldığında veya `F7` ile sıfırlama yapıldığında tüm aktif mikrofon kayıtları, ses oynatma ve HTTP istekleri anında iptal edilir.

---

## 17. Çevrimdışı Eğitim Sistemi

`OfflineDialogueService.cs`, API anahtarı girilmediğinde, **Çevrimdışı Başlat** seçildiğinde veya çevrimiçi çağrı başarısız olduğunda kesintisiz devreye girer:

- Türkçe karakter normalizasyonu, farklı soru kalıpları ve eş anlamlı kelimelerle nesneye ve soruya özgü eğitim yanıtları üretir.
- Öncelik sırası: Risk ve sonuç ifadeleri (*"neden"*, *"niçin"*, *"sabitlemezsem"*, *"ölüm"*, *"yaralanma"*, *"zarar"*, *"devrilirse"*) önce tehlike/risk açıklamasına yönlendirilir; ardından sabitleme yöntemi, deprem anı davranışı ve deprem çantası saklama yeri gibi konular eşleştirilir.
- Tanınmayan veya belirsiz sorularda alakasız yanıt vermek yerine kullanıcıyı diyalog panelindeki hazır sorulara yönlendirir.
- Çevrimdışı modda mikrofon, seslendirme, tekrar dinleme ve sesi durdurma butonları pasifleştirilir ve yalnızca yazılı eğitim cevaplarının etkin olduğu açıkça bildirilir.

---

## 18. API Kota ve Hata Yönetimi

Ücretsiz Gemini API katmanını korumak için hem istemci hem ara sunucu tarafında çok katmanlı koruma uygulanır:

| Servis | Dakikalık Sınır (RPM) | Zaman Aşımı | Hata / Kota Davranışı |
|---|---:|---:|---|
| **LLM (`/api/dialogue`)** | `12 RPM` | `10 sn` | `429` / `502` / `503` veya zaman aşımında otomatik çevrimdışı eğitim yanıtına düşer |
| **STT (`/api/speech/transcribe`)** | `3 RPM` | `18 sn` | Kullanıcıya sakin Türkçe bilgilendirme gösterir; yazılı soru akışı kesilmez |
| **TTS (`/api/speech/synthesize`)** | `3 RPM` | `18 sn` | Yazılı cevap ekranda korunur; önbellek (`32` kayıt) tekrar çağrıları engeller |

---

## 19. DPAPI Anahtar Saklama ve Güvenlik Mimarisi

- **Sıfır Gömülü Sır:** Kaynak kodlarda, Unity sahnesinde, `appsettings.json` dosyasında ve dağıtım paketinde (`Release_Dist`) hiçbir API anahtarı bulunmaz.
- **Windows DPAPI (`DpapiKeyStore.cs`):** Kullanıcının başlatıcıya girdiği anahtar, `crypt32.dll` (`CryptProtectData`, `CurrentUser` kapsamı ve uygulama entropisi `DepremGuvenlikSimulasyonu.DPAPI.v1`) ile şifrelenerek proje dışında şu yola kaydedilir:
  ```text
  %LOCALAPPDATA%\DepremGuvenlikSimulasyonu\gemini_api_key.dpapi
  ```
- **Bellek Temizliği:** Şifreleme ve çözme işlemlerinden sonra düz metin bayt dizileri `CryptographicOperations.ZeroMemory` ile sıfırlanır.
- **Yalnızca Yerel Dinleme:** `GeminiDialogueProxy` yalnızca `http://127.0.0.1:5088` üzerinde dinler (dış ağa kapalıdır) ve `/health` uç noktası anahtar içeriğini asla döndürmez (`apiKeyConfigured: true/false`).

---

## 20. Windows Otomatik Başlatıcı

`DepremSimulasyonuLauncher` (.NET 9 WinForms) son kullanıcının komut satırı veya terminal açmadan oyunu kullanmasını sağlar:

- Maskeli API anahtarı girişi, **Anahtarı Kaydet / Güncelle** ve **Kayıtlı Anahtarı Sil** işlemleri.
- **Oyunu Başlat (Gemini + Sesli):** DPAPI'den anahtarı çözer, yalnızca `GeminiDialogueProxy.exe` alt sürecinin ortam değişkenine (`GEMINI_API_KEY`) aktarır, `/health` uç noktasını doğrular ve `Game\DepremGuvenlikSimulasyonu.exe` oyununu başlatır.
- **Çevrimdışı Başlat:** Ara sunucu açmadan ve hiçbir ağ isteği göndermeden doğrudan oyunu başlatır.
- **Otomatik Kapanış:** Oyun penceresi kapandığında yerel ara sunucu süreci `ProcessCoordinator` tarafından otomatik sonlandırılır.

---

## 21. Kurulum ve Çalıştırma Rehberi

### Seçenek A – Hazır Taşınabilir Windows Paketi (Son Kullanıcılar İçin)

Unity, Visual Studio veya .NET SDK kurulumu gerekmez:

1. `DepremGuvenlikSimulasyonu_Win64` klasörünü bilgisayarınızda bir dizine çıkarın.
2. Klasör kökündeki **`DepremSimulasyonuLauncher.exe`** dosyasına çift tıklayın.
3. Gemini + Sesli mod için API anahtarınızı kaydedip **"Oyunu Başlat (Gemini + Sesli)"** butonuna, internet veya anahtar olmadan oynamak için **"Çevrimdışı Başlat"** butonuna tıklayın.

### Seçenek B – Kaynak Koddan Derleme ve Paketleme (Geliştiriciler İçin)

Gereksinimler: **Unity 2020.3.49f1 LTS**, **.NET 9 SDK**, **Windows 10/11 (64-bit)**.

1. Unity Hub ile `DepremGuvenlikSimulasyonu/` klasörünü açın ve `File → Build Settings → PC, Mac & Linux Standalone (Windows x86_64)` hedefi ile çıktıyı `DepremGuvenlikSimulasyonu/Builds/` klasörüne alın.
2. Proje kökünde taşınabilir paketi üretmek için PowerShell üzerinden şu komutu çalıştırın:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Publish_Windows_Release.ps1
   ```
3. Paket `Release_Dist\DepremGuvenlikSimulasyonu_Win64\` klasöründe oluşturulur.

---

## 22. Kendi Gemini API Anahtarını Oluşturma ve Kullanma

1. [Google AI Studio](https://aistudio.google.com/apikey) adresine Google hesabınızla giriş yapın.
2. **"Create API key"** seçeneği ile yeni bir Gemini API anahtarı oluşturun ve kopyalayın.
3. `DepremSimulasyonuLauncher.exe` uygulamasını açın, anahtarı maskeli giriş kutusuna yapıştırın ve **"Anahtarı Kaydet / Güncelle"** butonuna tıklayın.
4. **"Oyunu Başlat (Gemini + Sesli)"** ile oyunu başlatın.

> **Gizlilik Notu:** Ücretsiz Gemini API katmanında ses ve metin soruları Google sunucularında işlenebilir. Mikrofon veya yazılı sohbet üzerinden kişisel, finansal ya da hassas bilgi paylaşmayınız.

---

## 23. Tüm Oyuncu Kontrolleri

| Tuş / Giriş | İşlev |
|---|---|
| **`W` `A` `S` `D`** | Hareket etme |
| **`Fare`** | Etrafa bakma / nişan alma |
| **`E`** | Kapı açma/kapama, eşya sabitleme (`12` nesne), deprem çantası inceleme, çıkış kolisini kaldırma |
| **`F`** | Konuşabilen nesnelerle (`9` nesne) diyalog penceresini açma (2. Deneyim) |
| **`C`** veya **`Sol Ctrl`** | Çömelme (**Çök–Kapan–Tutun**) |
| **`T`** | Masa altında tutunma veya masa yoksa yerinde baş–ense koruma |
| **`L`** | 2. Deneyim hazırlık panelinde **Sabitlenmemiş Eşyalar** kontrol listesini açma/kapama |
| **`H`** | 2. Deneyimde **"Hazırlığımı Tamamladım"** onayı (ikinci depremi başlatma) |
| **`ESC`** | Diyalog penceresini kapatma / fare imlecini serbest bırakma veya kilitleme |
| **`F3`** | FPS performans göstergesini açma/kapama |
| **`F6`** | *(Geliştirici testi)* Depremi manuel başlatma |
| **`F7`** | *(Geliştirici testi)* Senaryoyu tam sıfırlama |

---

## 24. Donanım Gereksinimleri ve Performans Optimizasyonları

Proje, düşük donanımlı dizüstü bilgisayarlar hedeflenerek geliştirilmiştir:

- **Minimum / Hedeflenen Test Donanımı:** Windows 10/11 (64-bit), Intel Core i3-7020U (veya eşdeğeri), Intel HD Graphics 620 (entegre GPU), 8–12 GB RAM, ~350 MB boş disk alanı.
- **Uygulanan Optimizasyonlar:**
  - Built-in Render Pipeline (URP/HDRP yerine hafif gölgelendiriciler ve düşük materyal maliyeti).
  - Çalışma zamanında `Update()` döngülerinde LINQ ve gereksiz bellek ayırması (`GC allocation`) kullanılmaması; sahne bileşenlerinin `Start()`/`Awake()` aşamasında önbelleğe alınması.
  - Harici ağır ses kütüphaneleri yerine hafif prosedürel deprem sesi üretimi.
  - TTS için bellek içi önbellek (`32` kayıt) ve istemci tarafında mevcut `AudioClip` üzerinden tekrar dinleme.

---

## 25. Test Sonuçları

### Canlı Oyun Testi Sonuçları (7 Aralık 2026)

Son Windows canlı oyun testinde iki aşamalı senaryonun (Hazırlıksız vs. Hazırlıklı) karşılaştırmalı ölçümleri aşağıdadır:

| Ölçüm Metriği | 1. Deneyim (Hazırlıksız) | 2. Deneyim (Hazırlıklı) | Gözlenen Fark |
|---|---:|---:|---|
| Sabitlenen Eşya Sayısı | `0 / 12` | `12 / 12` | Tam sabitleme |
| Düşen / Devrilen Eşya Sayısı | `20` | `4` | Simülasyonda `%80` azalma |
| Yer Değiştiren Eşya Sayısı | `21` | `4` | `17` daha az yer değiştirme |
| Korunma Süresi (Çök–Kapan–Tutun) | `17 sn` | `18 sn` | `+1 sn` |
| Tahliye Sonucu | Başarılı | Başarılı | Her iki deneyimde güvenli çıkış |
| 2. Deneyim Güvenlik Puanı | — | **`90 / 100`** | — |

> *Not: Yukarıdaki `%80` azalma oranı yalnızca bu 3D simülasyon sahnesindeki düşen/devrilen nesne sayısına ait deneysel gözlemdir; gerçek dünyadaki deprem riskinin aynı oranda azalacağı iddiası taşımaz.*

### Windows Dağıtım Paketi Bütünlük Doğrulaması

- **Paket Boyutu:** Yaklaşık `269 MB` (`268.98 MB`), toplam `134` dosya.
- **Bütünlük:** `Builds/` ve `Game/` arasında `128/128` dosya eşleşmesi ve `Assembly-CSharp.dll` SHA-256 doğrulaması başarılıdır.
- **Güvenlik:** Dağıtım klasöründe API anahtarı, `.dpapi`, `.env` veya yedek dosya sızıntısı bulunmamaktadır.

---

## 26. Bilinen Sınırlamalar

- **Platform:** Başlatıcı (`WinForms`) ve anahtar koruma (`DPAPI`) yalnızca **Windows 10/11 (64-bit)** ortamını destekler.
- **Sesli Mod Bağımlılığı:** Mikrofonla soru sorma (STT) ve sesli yanıt (TTS) yalnızca geçerli Gemini API anahtarı ve internet bağlantısı varken çalışır; çevrimdışı modda yalnızca yazılı eğitim yanıtları sunulur.
- **Ücretsiz Kota Sınırları:** Google Gemini ücretsiz katmanında yoğun ardışık sesli kullanımda dakikalık (`3 RPM`) veya günlük kota sınırlarına ulaşılabilir; bu durumda sistem yazılı çevrimdışı eğitime geçer.
- **Fiziksel Kapsam:** Simülasyon yapısal olmayan ev içi eşya güvenliğine odaklanır; bina taşıyıcı sistem analizi veya yapısal mühendislik simülasyonu değildir.

---

## 27. Gelecekte Yapılabilecek Geliştirmeler

- Çoklu konut planları (apartman dairesi, okul sınıfı, ofis senaryoları) eklenmesi.
- Artçı sarsıntı, gaz/elektrik vanası kapatma ve aile toplanma alanı senaryolarının genişletilmesi.
- Yerel (çevrimdışı) Türkçe STT/TTS desteği ile internetsiz tam sesli deneyim sunulması.
- Öğretmenler ve eğitmenler için oturum raporu dışa aktarma (PDF/CSV) özelliği.
- Çoklu dil desteği ve erişilebilirlik iyileştirmeleri (altyazı boyutu, yüksek kontrast modu).

---

## 28. Akademik ve Toplumsal Katkılar

- **Eğitim Teknolojileri Katkısı:** İki aşamalı karşılaştırmalı simülasyon modeli ile **bağlam farkında üretken yapay zekâ (LLM + STT + TTS)** yaklaşımını düşük donanımlı masaüstü ortamlarda birleştiren uygulanabilir bir mimari sunar.
- **Güvenli Yapay Zekâ Mühendisliği:** Masaüstü oyun istemcilerinde API anahtarlarının istemciye gömülmeden yerel ara sunucu + işletim sistemi düzeyinde şifreleme (DPAPI) + hız sınırlama ile nasıl güvenle yönetilebileceğine dair somut bir referans tasarım sağlar.
- **Toplumsal Afet Bilinci:** Ev içi eşya sabitleme, çıkış yolunu açık tutma ve **Çök–Kapan–Tutun** davranışlarını korkutucu olmadan, sakin ve ölçülebilir biçimde öğreten erişilebilir bir farkındalık aracı oluşturur.
