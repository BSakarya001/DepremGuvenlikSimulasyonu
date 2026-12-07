# DEPREM GÜVENLİK SİMÜLASYONU

## ANA PROJE ŞARTNAMESİ

- **Proje adı:** Deprem Güvenlik Simülasyonu
- **Unity sürümü:** 2020.3.49f1 LTS
- **Render Pipeline:** Built-In Render Pipeline
- **Platform:** Windows PC
- **Geliştirme aracı:** Unity ve Antigravity
- **Programlama dili:** C#
- **Hedef donanım:** Intel Core i3-7020U, 12 GB RAM, Intel HD Graphics 620
- **Geliştirme süresi:** 7 günlük yoğun geliştirme planı

---

## 1. PROJENİN AMACI

Deprem Güvenlik Simülasyonu, oyuncuya deprem öncesinde alınması gereken önlemleri, deprem sırasında doğru davranışları ve deprem sonrasında dikkat edilmesi gereken güvenlik kurallarını etkileşimli bir ortamda öğretmeyi amaçlayan 3D simülasyon oyunudur.

Proje, yalnızca bilgilendirici metinler sunan statik bir uygulama olmayacaktır.

Oyuncu birden fazla odadan oluşan gerçekçi bir ev ortamında (yatak odası, mutfak, salon, koridor, ev girişi ve çıkış kapısı) serbestçe hareket edebilecek, nesnelerle etkileşim kurabilecek, konuşan karakterlere sorular sorabilecek ve deprem sırasında gerçekleşen fiziksel olayları deneyimleyebilecektir.

Projenin temel hedefleri:

- Çok odalı, gerçek hayata yakın 3D ev ortamı oluşturmak.
- Dinamik fizik ve etkileşim sistemleri geliştirmek.
- Ev genelinde farklı odalara yayılmış deprem öncesi hazırlık görevleri sunmak.
- Deprem anında doğru davranışları uygulamalı öğretmek.
- LLM destekli doğal Türkçe konuşma sistemi oluşturmak.
- İnternet olmadığında da çalışabilen diyalog altyapısı sağlamak.
- Düşük donanımlı bilgisayarlarda çalışabilecek şekilde optimize etmek.

---

## 2. PROJE KAPSAMI

### 2.1. Ana geliştirme kapsamı

Proje yalnızca tek bir odadan oluşmayacaktır; birden fazla odadan oluşan gerçekçi bir ev ortamı tasarlanacaktır.

Ev içerisinde en az şu alanlar bulunacaktır:

- **Yatak odası:** Yatak, gardırop, çalışma masası, bilgisayar monitörü, sandalye, komodin, pencere, perde, halı, aydınlatma elemanları ve oda kapısı.
- **Mutfak:** Mutfak dolapları, tezgâh, buzdolabı/beyaz eşyalar, raflar, masa/sandalye, kırılabilir veya düşebilir mutfak eşyaları, aydınlatma ve mutfak kapısı/geçişi.
- **Salon:** Koltuk/kanepe, orta sehpa veya sağlam yemek masası, televizyon ve TV ünitesi/kitaplık, pencere, perde, halı, aydınlatma elemanları ve salon kapısı.
- **Koridor:** Odaları birbirine ve girişe bağlayan geçiş alanı, duvar/tavan aydınlatmaları, olası geçiş engelleri.
- **Ev girişi ve çıkış kapısı:** Ana daire giriş/çıkış kapısı, vestiyer/ayakkabılık veya giriş holü, tahliye yolunu etkileyebilecek nesneler ve deprem çantası/acil çıkış unsurları.

Oda geçişleri ve ortam kuralları:

- Oyuncu bu alanlar arasında kapılar ve koridorlar üzerinden serbestçe dolaşabilecektir; tek bir odaya kilitlenmeyecektir.
- Her odada ortama uygun deprem tehlikeleri, etkileşime girilebilen nesneler ve güvenli davranış fırsatları bulunacaktır.
- Deprem simülasyonu evin farklı alanlarını kapsayacaktır.
- Ev ve odalar gerçek hayattaki bir konut gibi tasarlanacaktır. Gereksiz boşluklardan, birbirinin aynısı görünen nesnelerden ve yapay bir ortam hissinden kaçınılacaktır.

### 2.2. Oyun deneyimi

Oyuncu:

1. Oyuna başlayacaktır.
2. Evin odalarını (yatak odası, salon, mutfak, koridor ve giriş alanını) serbestçe gezip inceleyecektir.
3. Konuşan karakterlerden bilgi alabilecektir.
4. Ev genelindeki deprem öncesi hazırlık görevlerini tamamlayacaktır.
5. Deprem olayını bulunduğunda ev ortamında deneyimleyecektir.
6. Bulunduğu odadaki uygun güvenli noktada Çök-Kapan-Tutun davranışını uygulayacaktır.
7. Sonuç ve puanlama ekranını görecektir.
8. Oyunu yeniden başlatabilecektir.

---

## 3. GÖRSEL TASARIM VE GERÇEKÇİLİK

### 3.1. Temel görsel hedef

Projenin görselliği gerçek hayata yakın olacaktır.

Düşük donanım hedeflenmesi, oyunun basit, oyuncak gibi veya kalitesiz görünmesi anlamına gelmez.

Görsel kalite doğru modelleme, materyal seçimi, ışıklandırma, gölge, ölçek ve kompozisyon ile sağlanacaktır.

### 3.2. Modelleme

- Mobilyalar gerçek hayattaki oranlara yakın modellenmelidir.
- Dolap, masa, yatak ve kapı gibi önemli nesneler yeterli geometrik ayrıntıya sahip olmalıdır.
- Nesnelerin kenarları, kalınlıkları ve bağlantı noktaları gerçekçi görünmelidir.
- Gereksiz yüksek poligon kullanımından kaçınılmalıdır.
- Uzakta kalan veya küçük görünen nesnelerde daha düşük geometrik ayrıntı kullanılmalıdır.
- Görsel kaliteyi etkilemeyen gereksiz geometriler oluşturulmamalıdır.

### 3.3. Materyaller ve dokular

Her nesneye aynı kalitede doku uygulanmayacaktır.

Önemli nesnelerde gerekli ayrıntılar kullanılacaktır.

Örnekler:

- Dolapta gerçekçi ahşap dokusu.
- Zeminde parke veya uygun zemin malzemesi.
- Perdede kumaş görünümü.
- Halıda kumaş dokusu.
- Duvarlarda uygun yüzey dokusu.
- Metal parçalarda metalik malzeme.
- Monitör ve elektronik cihazlarda uygun plastik ve cam malzemeleri.

Genel doku çözünürlüğü çoğunlukla 512 veya 1024 olacaktır. Gerektiğinde ve performans ölçümleri uygunsa daha yüksek çözünürlük kullanılabilir.

Normal Map ve diğer yüzey ayrıntısı teknikleri yalnızca gerekli nesnelerde kullanılacaktır.

### 3.4. LOD ve ayrıntı yönetimi

LOD (Level of Detail) sistemi gerektiğinde kullanılacaktır.

- Kameraya yakın nesneler daha ayrıntılı olabilir.
- Uzak nesnelerde daha düşük detay kullanılmalıdır.
- Her nesneye zorunlu olarak LOD eklenmemelidir.
- Küçük ve önemsiz nesnelerde gereksiz detay kullanılmamalıdır.

Detail Map ve benzeri yüzey detaylandırma teknikleri yalnızca görsel katkı sağladığı durumlarda değerlendirilmelidir.

---

## 4. AYDINLATMA SİSTEMİ

### 4.1. Baked Lighting

Projenin sabit ortam aydınlatmalarında Baked Lighting kullanılacaktır.

Amaç, gerçekçi aydınlatmayı korurken oyun çalışırken GPU üzerindeki yükü azaltmaktır.

- Sabit ışıklar mümkün olduğunca baked olacaktır.
- Lightmap kullanılacaktır.
- Dolaylı aydınlatma uygun şekilde hesaplanacaktır.
- Işık ve gölge dağılımı gerçekçi olmalıdır.
- Bake işlemleri sırasında bilgisayarın işlemci yükü dikkate alınmalıdır.
- Gereksiz yüksek çözünürlüklü lightmap kullanılmamalıdır.

### 4.2. Realtime Lighting

Her ışık gerçek zamanlı çalıştırılmayacaktır.

Gerçek zamanlı ışık yalnızca oyun mekaniği açısından gerekli olduğunda kullanılacaktır.

Deprem sırasında hareket eden nesneler için baked aydınlatma sisteminin bozulmaması sağlanmalıdır.

### 4.3. Shadows

- Sabit nesnelerde baked gölgeler tercih edilmelidir.
- Gerçek zamanlı gölgeler sınırlandırılmalıdır.
- Gereksiz yüksek shadow resolution kullanılmamalıdır.
- Gölge mesafesi ev ve oda ölçeğine göre ayarlanmalıdır.

---

## 5. DONANIM VE PERFORMANS POLİTİKASI

Hedef bilgisayar:

- Intel Core i3-7020U.
- 12 GB RAM.
- Intel HD Graphics 620 entegre ekran kartı.

Bu donanım projenin tüm kararlarında dikkate alınacaktır.

### 5.1. Temel kurallar

1. Her nesneye yüksek çözünürlüklü doku uygulanmayacaktır.
2. Gereksiz yüksek poligonlu modeller kullanılmayacaktır.
3. Baked Lighting ağırlıklı çalışılacaktır.
4. Realtime Shadows sınırlandırılacaktır.
5. Post Processing başlangıçta kapalı tutulacaktır.
6. HDR ve MSAA ihtiyaç olmadığı sürece kapalı tutulacaktır.
7. Gereksiz partikül sistemlerinden kaçınılacaktır.
8. Aynı anda çok sayıda Rigidbody çalıştırılmayacaktır.
9. Karmaşık MeshCollider yerine mümkün olduğunca BoxCollider, SphereCollider ve CapsuleCollider kullanılacaktır.
10. Gereksiz Update ve FixedUpdate hesaplamaları yapılmayacaktır.
11. Nesnelerin fizik hesaplamaları yalnızca gerektiğinde etkinleştirilecektir.
12. Gereksiz bellek ve kaynak kullanımı önlenecektir.
13. Çok odalı ev yapısında odalar arası görüşü optimize etmek için gerektiğinde Occlusion Culling veya oda bazlı görünürlük/detay yönetimi değerlendirilecektir.

### 5.2. Performans hedefleri

Başlangıç hedefleri:

- Aktif görüş alanı / aktif oda bazında yaklaşık 40.000 üçgen hedefi (tüm evin aynı anda yüksek poligonla çizilmesini önleyecek oda/görüş optimizasyonu ile).
- Draw Call sayısının mümkün olduğunca 50'nin altında tutulması (Static Batching ve ortak materyal kullanımı ile).
- Deprem sırasında en fazla yaklaşık 25 aktif CPU partikülü.
- 60 FPS hedeflenmesi; ancak gerçek sonuç bilgisayarda ölçülmelidir.

Bu değerler mutlak sınırlar değildir. Görsel kalite ve gerçek performans testlerine göre değerlendirilecektir.

60 FPS garanti edilmeyecektir. Öncelik kararlı ve oynanabilir performanstır.

### 5.3. Unity ayarları

Mevcut projede Ultra kalite profili bulunmaktadır.

Bu ayar hedef donanım için doğrudan kullanılmayacaktır.

Uygun kalite profili oluşturulmalı ve değişiklikler kontrollü şekilde yapılmalıdır.

Değişikliklerden önce mevcut ayarlar kaydedilmeli, her değişiklik sonrasında proje test edilmelidir.

---

## 6. OYUNCU HAREKETİ VE ETKİLEŞİM

### 6.1. Birinci şahıs kamera

Oyun First Person perspektifinde olacaktır.

Oyuncu:

- WASD ile hareket edebilecek.
- Mouse ile çevreye bakabilecek.
- Space ile zıplayabilecek veya bu özellik oyun tasarımına göre kapatılabilecek.
- C tuşu ile çömelebilecek.
- E tuşu ile nesnelerle etkileşime girebilecektir.

Kamera hareketi akıcı olmalıdır.

Mouse hassasiyeti ayarlanabilir olmalıdır.

### 6.2. Nesne etkileşimi

Oyuncu etkileşime uygun bir nesneye baktığında ekranda açıklama veya etkileşim bildirimi görünmelidir.

Örnek:

`[E] Dolap ile konuş`

`[E] Monitörü incele`

`[E] Kapı önündeki engeli kaldır`

Etkileşim sistemi merkezi bir yapı üzerinden yönetilmelidir.

---

## 7. DEPREM ÖNCESİ HAZIRLIK GÖREVLERİ VE ODA ETKİLEŞİMLERİ

Puanlama sistemindeki **3 ana hazırlık görevi** ve **100 puanlık toplam sistem** sabit tutulacaktır. Mutfak ve salondaki diğer eşyalar yeni puan kalemi eklemeden deprem tehlikesi, fiziksel simülasyon ve güvenlik inceleme unsurları olarak yer alacaktır.

### 7.1. Gardırobu Duvara Sabitleme (Ana Görev 1 – Yatak Odası, +25 Puan)

- **Ana Görev:** Oyuncu yatak odasındaki gardırobun sabitlenmediğini fark edecektir. Gardırop duvara sabitlenmelidir.
- **Diğer Odalardaki İnceleme Unsurları (Ek Puan Vermez):** Salon kitaplığı/vitrin veya mutfak yüksek dolapları deprem tehlikesi ve güvenlik inceleme unsuru olarak ortamda yer alır; yeni puanlama kalemi oluşturmaz.

Görev tamamlandığında:

- Görev durumu güncellenmelidir.
- Görsel olarak sabitlenmiş olduğu anlaşılmalıdır (sabitleme aparatı/L-braket görünümü).
- `+25` puan verilmelidir.
- Deprem sırasında gardırobun devrilme riski ortadan kaldırılmalıdır.

### 7.2. Monitörü Masaya Sabitleme (Ana Görev 2 – Yatak Odası Çalışma Masası, +20 Puan)

- **Ana Görev:** Oyuncu çalışma masasındaki bilgisayar monitörünün devrilme riskini fark edecektir. Monitör uygun bir sabitleme işlemiyle güvenli hâle getirilmelidir.
- **Diğer Odalardaki İnceleme Unsurları (Ek Puan Vermez):** Salondaki televizyon veya mutfaktaki tehlikeli konumlanmış eşyalar deprem tehlikesi ve güvenlik inceleme unsuru olarak ortamda yer alır; yeni puanlama kalemi oluşturmaz.

Görev tamamlandığında:

- Görsel durum değişmelidir.
- Görev tamamlandı olarak işaretlenmelidir.
- `+20` puan verilmelidir.
- Deprem sırasında monitörün hareket ve düşme riski azaltılmalıdır.

### 7.3. Kapı Önündeki ve Tahliye Yolundaki Engeli Kaldırma (Ana Görev 3 – Koridor / Ev Girişi ve Çıkış Kapısı, +20 Puan)

- **Ana Görev:** Koridor ile ana ev çıkış kapısı önünde tahliyeyi ve kapının açılmasını zorlaştıran bir engel/nesne bulunacaktır.
- Oyuncu bu nesneyi kaldırarak çıkış yolunu açık tutmalıdır.

Görev tamamlandığında:

- Kapı önü ve çıkış yolu boş olmalıdır.
- Görev tamamlanmalıdır.
- `+20` puan verilmelidir.

### 7.4. Oda Bazlı Tehlike, İnceleme ve Güvenlik Unsurları

- **Yatak Odası:** Gardırop devrilme riski (Ana Görev 1), çalışma masası üzerindeki monitör (Ana Görev 2), yatak başı/pencere kenarı riskleri; **çalışma masası doğrudan altında** puan kazandıran `SafeZoneTrigger` güvenli bölgesi.
- **Salon:** TV ünitesi/kitaplık ve geniş pencere camı deprem tehlikesi/inceleme unsurları; **sağlam salon yemek masası doğrudan altında** puan kazandıran `SafeZoneTrigger` güvenli bölgesi.
- **Mutfak:** Üst dolap kapakları, raflardan düşebilecek mutfak eşyaları ve beyaz eşya deprem tehlikesi/inceleme unsurları; **sağlam mutfak masası doğrudan altında** puan kazandıran `SafeZoneTrigger` güvenli bölgesi.
- **Koridor ve Ev Girişi / Çıkış Kapısı:** Çıkış kapısını bloke eden engel (Ana Görev 3), odalar arası geçiş holü ve deprem sonrasında güvenli tahliye noktası.

---

## 8. DİNAMİK DEPREM SİMÜLASYONU

Deprem sistemi oyunun temel mekaniklerinden biridir ve evin tüm alanlarını (yatak odası, salon, mutfak, koridor, giriş) kapsar.

Deprem başladığında yalnızca ekran titrememelidir. Evin farklı odalarında fiziksel olaylar da gerçekleşmelidir.

### 8.1. Deprem başlangıcı

Deprem başladığında:

- Kamera kontrollü biçimde sarsılmalıdır.
- Ortamda uygun ses efektleri kullanılmalıdır.
- Ev genelinde sabitlenmemiş nesneler hareket edebilmelidir (performans için oyuncunun bulunduğu ve görebildiği odalardaki fiziksel nesneler önceliklendirilmelidir).
- Güvenli şekilde sabitlenmiş nesneler daha stabil kalmalıdır.
- Oyuncu hareketini kontrol etmekte zorlanmalıdır.
- Deprem süresince oyuncuya doğru davranış konusunda yönlendirme verilmelidir.

### 8.2. Fizik sistemi

Rigidbody ve Collider sistemleri kullanılacaktır.

Fizik hesaplamaları gerçekçi ancak kontrollü olmalıdır.

Önemli kurallar:

- Sabitlenmemiş gardırop veya yüksek mobilya devrilme veya dengesini kaybetme davranışı gösterebilmelidir.
- Sabitlenmiş gardırop devrilmemelidir.
- Sabitlenmemiş monitör/elektronik veya mutfak/salon eşyaları hareket edebilmelidir.
- Sabitlenmiş monitör daha stabil kalmalıdır.
- Nesnelerin birbirinin içinden geçmesi engellenmelidir.
- Gereksiz fizik hesaplamalarından kaçınılmalıdır (oyuncunun bulunmadığı uzak odalarda gereksiz Rigidbody simülasyonu sınırlandırılmalıdır).

Her nesneye gerçekçi fizik uygulamak adına gereksiz sayıda Rigidbody eklenmemelidir.

### 8.3. Çök-Kapan-Tutun

Oyuncu deprem sırasında bulunduğu odada:

1. Çömelmelidir.
2. Sağlam bir masanın doğrudan altına girmelidir.
3. Masanın altındaki güvenli bölgede kalmalıdır.
4. Deprem bitene kadar güvenli davranışı sürdürmelidir.

Puan kazandıran `SafeZoneTrigger` alanları **yalnızca sağlam masaların doğrudan altında** bulunacaktır:

- **Yatak odası:** Çalışma masası altında (`SafeZoneTrigger`).
- **Salon:** Sağlam yemek masası altında (`SafeZoneTrigger`).
- **Mutfak:** Sağlam mutfak masası altında (`SafeZoneTrigger`).

Koltuk yanı, duvar kenarı, masanın yanı veya pencere/dolap önü puan kazandıran güvenli alan olarak **kabul edilmeyecektir**.

Güvenli davranışın doğru sayılması (+25 puan) için:

- Oyuncu çömelmiş olmalıdır (`C` tuşu).
- Oyuncu yukarıdaki sağlam masaların doğrudan altında yer alan `SafeZoneTrigger` tetikleyicisinin içerisinde bulunmalıdır.

### 8.4. Deprem sonrası

Deprem sona erdiğinde oyuncuya bilgilendirme yapılmalıdır.

Oyuncunun davranışları ve tamamladığı görevler değerlendirilmelidir.

---

## 9. LLM DESTEKLİ KARAKTER SİSTEMİ

Projenin önemli özelliklerinden biri doğal dil ile konuşabilen karakterlerdir.

Karakterler yalnızca önceden hazırlanmış tek cümleleri tekrar etmemelidir.

Oyuncu kendi cümleleriyle soru sorabilmeli ve sorusuna uygun Türkçe cevap alabilmelidir.

### 9.1. Dört konuşan karakter

Karakterler evin ilgili odalarına ve alanlarına yerleştirilecektir:

**Karakter 1: Gardırop (Yatak Odası)**

Konu:

- Mobilyaların duvara sabitlenmesi.
- Devrilme tehlikesi.
- Deprem öncesi alınacak önlemler.

**Karakter 2: Bilgisayar Monitörü (Yatak Odası / Çalışma Alanı)**

Konu:

- Elektronik eşyaların (monitör, TV vb.) sabitlenmesi.
- Düşme ve yaralanma tehlikesi.
- Masa ve ünite üzerindeki eşyaların güvenliği.

**Karakter 3: Çıkış Kapısı (Ev Girişi ve Koridor)**

Konu:

- Koridor ve çıkış yollarının açık tutulması.
- Kapı önündeki engeller.
- Deprem öncesi ev düzeni ve deprem sonrası güvenli tahliye.

**Karakter 4: Ev Arkadaşı / Uyuyan Arkadaş (Yatak Odası veya Salon)**

Konu:

- Evin farklı odalarında (yatak odası, salon, mutfak) deprem sırasında doğru davranış.
- Panik yapmama.
- Çök-Kapan-Tutun.
- Sağlam eşya ve güvenli alan seçimi.

Her karakterin kendine özgü konuşma biçimi ve bilgi alanı bulunmalıdır.

### 9.2. LLM entegrasyonu

Birincil model sağlayıcısı Gemini olarak planlanmaktadır.

Alternatif sağlayıcı olarak Groq değerlendirilebilir.

LLM entegrasyonu ana oyun mekaniklerinden bağımsız olmalıdır.

LLM:

- Oyuncunun sorusunu anlamalıdır.
- Türkçe cevap üretmelidir.
- Karakterin bilgi alanına uygun konuşmalıdır.
- Deprem güvenliği konusunda doğru ve anlaşılır bilgi sunmalıdır.
- Gereksiz uzun cevaplardan kaçınmalıdır.

### 9.3. Güvenlik

API anahtarları Unity projesinin içine açık şekilde yazılmayacaktır.

API anahtarları oyun dosyalarında, istemci tarafında veya dağıtılan Windows build içerisinde bulunmamalıdır.

Gerçek LLM entegrasyonu için güvenli bir sunucu tarafı proxy kullanılmalıdır.

LLM fizik sistemini, puanlamayı, görev durumunu veya oyun kurallarını doğrudan değiştirememelidir.

### 9.4. İnternet olmadığında çalışma

Oyun internete bağımlı olmamalıdır.

İnternet olmadığında önceden hazırlanmış Türkçe soru-cevap sistemi çalışmalıdır.

Bu sistem:

- Karaktere göre cevap vermelidir.
- Sık sorulan soruları tanımalıdır.
- Ana deprem güvenliği bilgilerini kapsamalıdır.
- LLM bağlantısı olmadığında oyuncuyu cevapsız bırakmamalıdır.

### 9.5. Öncelik sırası

1. Önce oyun mekanikleri.
2. Ardından çevrimdışı konuşma sistemi.
3. Sonra LLM bağlantısı.
4. Zaman kalırsa alternatif sağlayıcı.
5. Zaman ve teknik imkân varsa TTS ile sesli konuşma.

LLM veya ses sistemi yetişmediğinde temel oyun mekanikleri eksik bırakılmamalıdır.

---

## 10. KONUŞMA ARAYÜZÜ

Oyuncu karakterle etkileşime girdiğinde konuşma penceresi açılmalıdır.

Arayüzde:

- Karakter adı.
- Karakterin konuşma balonu.
- Oyuncunun soru yazabileceği alan.
- Gönder butonu.
- Yanıt bekleme göstergesi.

bulunmalıdır.

Oyuncu klavyeden kendi sorusunu yazabilmelidir.

Cevaplar okunabilir ve Türkçe olmalıdır.

TTS tamamlanmazsa metin tabanlı konuşma yeterlidir.

---

## 11. PUANLAMA SİSTEMİ

Toplam puan 100 üzerinden hesaplanacaktır.

| Görev | Puan |
| :--- | :--- |
| Gardırop sabitleme | +25 |
| Monitör sabitleme | +20 |
| Kapı önünü temizleme | +20 |
| Güvenli bölgede doğru davranış | +25 |
| En az iki geçerli güvenlik sorusu sorma | +10 |
| Tehlikeli bölgede kalma | -15 |

Kurallar:

- Aynı görevden birden fazla puan alınamamalıdır.
- Puan 0 ile 100 arasında tutulmalıdır.
- Görevlerin tamamlanma durumu merkezi sistemde saklanmalıdır.
- LLM puan verememelidir.
- Puan hesaplaması Unity oyun kodunda yapılmalıdır.

---

## 12. SONUÇ EKRANI

Deprem simülasyonu sona erdiğinde sonuç ekranı gösterilmelidir.

Ekranda:

- Toplam puan.
- Tamamlanan görevler.
- Eksik görevler.
- Deprem sırasındaki davranış değerlendirmesi.
- Güvenlik konusunda kısa geri bildirim.
- Yeniden başlat butonu.
- Ana menüye dönme seçeneği.

bulunmalıdır.

Sonuç ekranı sade, anlaşılır ve profesyonel tasarlanmalıdır.

---

## 13. TEKNİK MİMARİ

Proje Unity 2020.3.49f1 ve Built-In Render Pipeline ile geliştirilecektir.

Kod yapısı modüler ve sürdürülebilir olmalıdır.

Önerilen ana sistemler:

- `GameManager`
- `PlayerController`
- `PlayerInteraction`
- `InteractionManager`
- `TaskManager`
- `ScoreManager`
- `EarthquakeManager`
- `SafeZoneManager`
- `DialogueManager`
- `AIConversationService`
- `OfflineDialogueService`
- `UIManager`
- `AudioManager`

Her sistem yalnızca kendi sorumluluğunu yerine getirmelidir.

Gereksiz bağımlılıklardan kaçınılmalıdır.

Tek bir devasa script içerisinde bütün oyun mantığı toplanmamalıdır.

Kodlarda açıklayıcı isimler ve gerekli yorumlar kullanılmalıdır.

Unity 2020.3 ile uyumsuz paketler veya API'ler kullanılmamalıdır.

---

## 14. KLASÖR YAPISI

`Assets` içerisinde düzenli bir yapı oluşturulmalıdır.

Önerilen yapı:

```text
Assets/
├── Scenes/
├── Scripts/
│   ├── Core/
│   ├── Player/
│   ├── Interaction/
│   ├── Tasks/
│   ├── Earthquake/
│   ├── Dialogue/
│   ├── AI/
│   ├── UI/
│   └── Audio/
├── Prefabs/
├── Materials/
├── Models/
├── Textures/
├── Audio/
├── Animations/
├── Lighting/
└── UI/
```

Gereksiz klasörler veya kullanılmayan dosyalar oluşturulmamalıdır.

---

## 15. SES VE ANİMASYON

Deprem sırasında uygun sarsıntı sesleri ve çevresel ses efektleri kullanılmalıdır.

Karakterlerin tepkileri basit ama anlaşılır animasyonlarla desteklenmelidir.

Öncelik:

- Deprem sesi.
- Nesne hareket sesleri.
- Etkileşim sesleri.
- Karakter tepkileri.

Gereksiz büyük ses dosyaları kullanılmamalıdır.

---

## 16. YEDİ GÜNLÜK GELİŞTİRME PLANI

Çok odalı evin oluşturulması, fizik/görev entegrasyonu, Baked Lighting hesaplama süreleri ve hedef donanımdaki (Intel Core i3-7020U, 12 GB RAM, Intel HD Graphics 620) test süreçleri dikkate alınarak iş yükü 7 güne dengeli biçimde dağıtılmıştır:

### 1. Gün: Proje hazırlığı, temel altyapı ve ev mimari iskeleti (Greybox)

- Unity projesinin doğrulanması ve klasör yapısının düzenlenmesi.
- Hedef donanıma (Intel HD Graphics 620) uygun kalite ve performans profilinin oluşturulması.
- Çok odalı evin mimari kat planının (Yatak odası, Mutfak, Salon, Koridor, Ev girişi ve çıkış kapısı) duvar, zemin, tavan ve kapı geçişleriyle oluşturulması ve erken FPS/performans ölçümü.
- Birinci şahıs oyuncu hareketinin (`PlayerController` – yürüme, çömelme, kamera) ve odalar arası serbest dolaşımın doğrulanması.
- Merkezi etkileşim altyapısının (`PlayerInteraction`, `InteractionManager`) hazırlanması.

### 2. Gün: Yatak odası, Koridor ve Ev Girişi yerleşimi + Güvenli alan altyapısı

- **Yatak odası** mobilyalarının (yatak, gardırop, çalışma masası, bilgisayar monitörü, sandalye, komodin, pencere/perde, halı) gerçekçi oranlarla yerleştirilmesi ve basit collider (`BoxCollider`) kurulumları.
- **Koridor ve Ev Girişi / Çıkış Kapısı** alanlarının, oda kapılarının ve kapı önü engel nesnesinin yerleştirilmesi.
- Yatak odası çalışma masası altındaki `SafeZoneTrigger` alanının oluşturulması.
- Bu alanlardaki nesnelerin etkileşime hazırlanması ve ilk donanım/poligon performans kontrolü.

### 3. Gün: Salon ve Mutfak yerleşimi + Görev ve puanlama sistemi

- **Salon** (koltuk, sağlam yemek masası, TV ünitesi/kitaplık) ve **Mutfak** (tezgâh, dolaplar, buzdolabı, sağlam mutfak masası, inceleme nesneleri) mobilyalarının ve basit collider'larının yerleştirilmesi.
- Salon yemek masası altı ve mutfak masası altındaki `SafeZoneTrigger` güvenli alanlarının tamamlanması.
- 3 ana hazırlık görevinin (Gardırop sabitleme `+25`, Monitör sabitleme `+20`, Kapı önü engelini kaldırma `+20`) ve diğer odalardaki güvenlik inceleme etkileşimlerinin kodlanması (`TaskManager`, `ScoreManager`).
- Tüm odalar aktifken Draw Call ve FPS performans testi.

### 4. Gün: Dinamik deprem sistemi ve çok odalı fizik/güvenli alan kontrolü

- Deprem başlangıcı, kamera sarsıntısı ve deprem ses sistemi (`EarthquakeManager`).
- Sabitlenmiş ve sabitlenmemiş nesneler (gardırop, monitör ve salon/mutfak tehlike unsurları) arasındaki fiziksel davranış farklarının oluşturulması.
- i3-7020U işlemci yükünü korumak için yalnızca gerekli/aktif nesnelerde `Rigidbody` simülasyonu çalıştırılması.
- Yatak odası çalışma masası, salon yemek masası ve mutfak masası altındaki `SafeZoneTrigger` alanlarında Çök-Kapan-Tutun (`C` tuşu ile çömelme) doğrulaması (`+25` puan) ve tehlikeli bölge kontrolü (`-15` puan).
- Deprem anı fizik ve FPS stres testi.

### 5. Gün: Konuşan karakterler, konuşma arayüzü ve LLM/çevrimdışı diyalog altyapısı

- Dört karakterin (Gardırop, Bilgisayar Monitörü, Çıkış Kapısı, Ev Arkadaşı) ilgili odalara yerleştirilmesi ve etkileşim bağlantıları.
- Konuşma arayüzünün (`DialogueManager`, karakter adı, konuşma balonu, serbest metin giriş alanı, gönder butonu, bekleme göstergesi) hazırlanması.
- Çevrimdışı Türkçe soru-cevap sisteminin (`OfflineDialogueService`) tüm karakterler ve çok odalı güvenlik konuları için tamamlanması (`+10` soru puanı entegrasyonu).
- Zaman ve test durumu uygunsa güvenli proxy üzerinden LLM (`AIConversationService` – Gemini) bağlantısının eklenmesi.

### 6. Gün: Sonuç ekranı, menü, materyal iyileştirme ve Baked Lighting

- Sonuç ve değerlendirme ekranı, yeniden başlatma ve ana menü akışının tamamlanması (`UIManager`, `GameManager`).
- Odalardaki önemli nesnelere seçici materyal/doku (512/1024) uygulanması ve Static Batching kontrolü.
- Çok odalı ev için işlemci yükünü zorlamayacak optimize çözünürlükte **Baked Lighting (Lightmap)** alınması.
- Işıklandırma sonrası tüm odalarda kapsamlı görsel ve performans (FPS, bellek, Draw Call) ölçümü.

### 7. Gün: Kapsamlı test, optimizasyon ve Windows Build teslimi

- Tüm odalar arası serbest dolaşımın, 3 ana görevin, oda incelemelerinin ve 100 puanlık sistemin uçtan uca test edilmesi.
- Her üç masanın (yatak odası çalışma masası, salon yemek masası, mutfak masası) altındaki `SafeZoneTrigger` ve deprem fiziğinin test edilmesi.
- Konuşma sisteminin ve internetsiz (offline) çalışma modunun doğrulanması.
- Hedef donanımda (i3-7020U, HD Graphics 620) son performans optimizasyonları.
- Windows Build alınması ve temiz klasörde oyunun sorunsuz çalıştığının doğrulanması.
- Teslim ekran görüntüleri ve kısa oynanış kaydının hazırlanması.

Yedi günlük süre yoğun bir hedeftir. Özellikle gerçek LLM, TTS ve gelişmiş görsel ayrıntılar için süre yetmezse temel oynanabilir simülasyona öncelik verilecektir.

---

## 17. TEST VE KABUL KRİTERLERİ

Projenin tamamlanmış kabul edilmesi için:

1. Oyun Windows üzerinde açılmalıdır.
2. Oyuncu evin odaları (yatak odası, mutfak, salon, koridor, ev girişi ve çıkış kapısı) arasında kapılar ve koridorlar üzerinden serbestçe hareket edebilmelidir.
3. Oyuncu farklı odalardaki nesnelerle etkileşime girebilmelidir.
4. Üç temel hazırlık görevi ve oda etkileşimleri tamamlanabilmelidir.
5. Görev puanları doğru hesaplanmalıdır.
6. Deprem olayı başlatılabilmelidir ve evin farklı alanlarını kapsamalıdır.
7. Sabitlenmiş ve sabitlenmemiş nesneler farklı davranmalıdır.
8. Çök-Kapan-Tutun sistemi çalışmalıdır.
9. Güvenli bölgeler sağlam masaların altında doğru konumlandırılmış olmalıdır.
10. Dört karakterle konuşma sistemi bulunmalıdır.
11. Çevrimdışı diyaloglar çalışmalıdır.
12. LLM bağlantısı tamamlandıysa gerçek doğal dil cevapları alınabilmelidir.
13. Sonuç ekranı doğru puanı göstermelidir.
14. Yeniden başlatma çalışmalıdır.
15. Oyunun hedef bilgisayarda oynanabilir performans göstermesi sağlanmalıdır.

Test edilmemiş özellikler tamamlanmış olarak raporlanmamalıdır.

---

## 18. ANTIGRAVITY ÇALIŞMA KURALLARI

Antigravity proje boyunca aşağıdaki kurallara uymalıdır:

1. Önce mevcut dosyaları incele.
2. Değişiklik yapmadan önce hangi dosyaların etkileneceğini açıkla.
3. Gereksiz dosya oluşturma.
4. Var olan çalışan sistemleri sebepsiz yere değiştirme.
5. Bir aşamayı tamamlamadan diğerine geçme.
6. Unity sürümünü ve Built-In Render Pipeline uyumluluğunu koru.
7. Performans kurallarını bütün aşamalarda uygula.
8. Gereksiz paket yükleme.
9. API anahtarlarını istemci tarafında saklama.
10. Test edilmemiş özellikleri tamamlandı olarak gösterme.
11. Her geliştirme aşamasından sonra değişen dosyaları listele.
12. Derleme ve Console hatalarını kontrol et.
13. Gerektiğinde kullanıcıdan onay iste.
14. Kullanıcının mevcut Akıllı Gıda Bağışı projesine hiçbir şekilde müdahale etme.

### Geliştirme aşamalarında raporlama

Her günün sonunda şu bilgiler verilmelidir:

- Tamamlanan işler.
- Oluşturulan dosyalar.
- Değiştirilen dosyalar.
- Yapılan testler.
- Test sonuçları.
- Bilinen hatalar.
- Sonraki aşamanın hedefi.

---

## 19. NİHAİ PROJE HEDEFİ

Ortaya çıkacak ürün:

Gerçek hayata yakın görselliğe sahip, düşük donanım için optimize edilmiş, dinamik fizik olayları içeren, oyuncunun nesnelerle etkileşime girebildiği, dört farklı karakterle doğal Türkçe konuşabildiği ve deprem güvenliği davranışlarını uygulamalı öğreten tamamlanmış bir Windows simülasyon oyunudur.

Projenin temel öncelikleri:

1. Oynanabilir ve hatasız temel oyun.
2. Gerçekçi ve inandırıcı görsellik.
3. Dinamik deprem ve fizik sistemi.
4. Çalışan çevrimdışı diyalog sistemi.
5. LLM destekli doğal konuşma.
6. Performans ve optimizasyon.
7. Profesyonel sunum ve teslim.

Bu şartname projenin ana referans belgesidir. Geliştirme boyunca bu belgeye bağlı kalınmalı, kapsam değişiklikleri kullanıcı onayı olmadan yapılmamalıdır.
