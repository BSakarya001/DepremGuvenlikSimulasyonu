# DEPREM GÜVENLİK SİMÜLASYONU – OYUN KONTROLLERİ

Bu belge, projede şu ana kadar uygulanan ve doğrulanan oyuncu kontrollerini içerir.

---

## Temel Hareket ve Etkileşim Kontrolleri

- **W:** İleri hareket
- **S:** Geri hareket
- **A:** Sola hareket
- **D:** Sağa hareket
- **Fare:** Etrafa bakış
- **E:** Kapılarla etkileşim
- **C:** Çömelme / ayağa kalkma (Unity Play modunda test edildi, başarılı)
- **Sol Ctrl:** Çömelme / ayağa kalkma (Unity Play modunda test edildi, başarılı)
- **Sağ Ctrl:** Çömelme / ayağa kalkma (Unity Play modunda test edildi, başarılı)

---

## Önemli Notlar

- **Çömelme / Ayağa Kalkma (`C`, `Sol Ctrl`, `Sağ Ctrl`):** Her üç tuş da aynı çömelme durumunu (`1.75 m` ayakta ↔ `0.65 m` çömelmiş) değiştirir (toggle). Tek basışta çömelme, tekrar basışta (baş üstünde engel yoksa) ayağa kalkma gerçekleşir.
- **Test Durumu:**
  - **C:** Çömelme ve ayağa kalkma başarılı (Unity Play modunda test edildi, başarılı).
  - **Sol Ctrl:** Çömelme ve ayağa kalkma başarılı (Unity Play modunda test edildi, başarılı).
  - **Sağ Ctrl:** Çömelme ve ayağa kalkma başarılı (Unity Play modunda test edildi, başarılı).
- **Ana Çıkış Kapısı Davranışı:** Ev girişindeki **Ana Çıkış Kapısı (`Door_4_MainExit`) tasarım gereği açılmaz**. Oyuncu bu kapıyla `E` tuşuyla etkileşime girdiğinde dışarı çıkmak yerine deprem güvenliği ve tahliye yolu bilgilendirme mesajı gösterilir. İç oda kapıları (Yatak Odası, Salon, Mutfak) ise `E` tuşu ile `90°` açılıp kapanır.
