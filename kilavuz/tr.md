# Technoscope PTP Monitor · Kullanım kılavuzu {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Ana ekran](../ekran/ptp-tr-acik.png)

## Ne işe yarar? {#ne}

Bu program ağdaki **PTP (IEEE 1588)** saatlerini dinler: hangi cihaz grandmaster, kaç master var, hangi domain ve profil kullanılıyor, mesajlar düzenli geliyor mu. SMPTE ST 2110, AES67 ve Dante ağlarında sahada hızlı teşhis için yapıldı.

Program **sadece dinler**. Master modunu siz açmadıkça ağa hiçbir PTP mesajı göndermez. Kurulum gerekmez.

> Program bir teşhis aracıdır, ölçüm cihazı değildir. Windows yazılım zaman damgası kullandığı için nanosaniye seviyesinde offset ölçemez. "Yakl. fark" ve "Jitter" sütunları milisaniye seviyesinde fikir verir.

## Hızlı başlangıç {#hizli}

1. Zip'i indirin, açın, exe'ye çift tıklayın. Yönetici izni sorulursa **Evet** deyin (UDP 319/320 için güvenlik duvarı kuralı).
2. **Ağ kartı** listesinden PTP ağına bağlı kartı seçin.
3. Bu bilgisayarda Dante Controller ya da Dante Virtual Soundcard açıksa **"Dante Controller … açık"** kutusunu işaretleyin.
4. **Dinlemeyi başlat**'a basın. Birkaç saniye içinde grandmaster ve cihazlar görünür.

> Windows "bilinmeyen yayıncı" uyarısı verirse: **Ek bilgi → Yine de çalıştır**.

## Ağ kartı {#kart}

- Listede bütün kablolu ve Wi-Fi kartlar IP adresleriyle görünür. VLAN'lar Windows'ta ayrı bir sanal adaptör olarak görünüyorsa onları da seçebilirsiniz.
- Program seçili kart üzerinden 224.0.1.129 (PTP), 224.0.1.130–132 (PTPv1 alt alanları) ve 224.0.0.107 (P2P) gruplarına katılır.
- Kartın altında IP, maske ve MAC adresi görünür.

## Dante ve port paylaşımı {#dante}

PTP, UDP 319 ve 320 portlarını kullanır. Dante Controller ve Dante Virtual Soundcard da bu portları açar.

- **Kutucuk işaretli:** Portlar paylaşımlı açılır; program Dante yazılımıyla birlikte çalışır.
- **Kutucuk işaretsiz:** Portlar bu programa özel açılır. Başka bir program portu kullanıyorsa program onu adıyla söyler ve kutucuğu işaretlemenizi önerir.
- Port paylaşımlı modda da açılamıyorsa başka bir program portu özel olarak tutuyordur; o programı kapatın.

## Özet ve tablo {#tablo}

**Özet kutusu** her domain için BMCA'ya göre en iyi master'ı gösterir: olası profil, grandmaster kimliği ve üreticisi, Priority 1/2, Clock Class, doğruluk, zaman kaynağı, Sync ve Announce hızı, tek/iki adımlı çalışma ve istemci sayısı.

**Tablodaki sütunlar:**

| Sütun | Anlamı |
|---|---|
| Rol | Master (Announce gönderen), İstemci (Delay_Req / Pdelay gönderen), Bu PC (master modu) |
| Alan | PTPv2 domain numarası ya da PTPv1 alt alanı (ör. `_DFLT`) |
| Clock ID / Üretici | Saatin kimliği; MAC'ten üretilmişse üretici adı gösterilir |
| P1/P2, Class, Doğruluk | Announce mesajındaki grandmaster bilgileri |
| Sync/s, Ann./s | Saniyedeki mesaj sayısı (istemcilerde Delay_Req hızı) |
| Yakl. fark | PTP saati ile bu bilgisayarın saati arasındaki yaklaşık fark. `1970`: grandmaster gerçek saate ayarlı değil |
| Jitter | Sync mesajlarının varış aralığındaki sapma |

- **Yeşil satır:** domain'in en iyi master'ı.
- **Kırmızı satır:** çakışan ya da susmuş master.
- **Excel'e aktar** tabloyu renkli bir `.xlsx` dosyasına kaydeder; **Listeyi temizle** sayaçları sıfırlar.

Olası profil, domain ve mesaj aralıklarından tahmin edilir: domain 127 + Announce 4/s → SMPTE ST 2059-2; domain 0 + Sync 8/s → AES67 / Dante PTPv2; PTPv1 → Dante varsayılanı.

## Uyarılar {#uyarilar}

- **Birden fazla grandmaster:** Aynı domain'de farklı grandmaster'lar duyuru yapıyor. Normalde kaybeden pasife geçer; geçmiyorsa domain/profil ayarı yanlıştır.
- **Master'dan duyuru gelmiyor:** Son 3 Announce aralığında mesaj gelmedi (kablo, switch, IGMP veya GM arızası).
- **Clock class:** 248 serbest çalışma (referans yok), 7/14 holdover, 52/58/187/193 referans kaybı.
- **Sync seyrek:** Gelen Sync hızı beklenenin yarısından az; paket kaybı veya IGMP sorunu olabilir.
- **PTP zamanı 1970:** Grandmaster gerçek saate bağlı değil. Senkron için sorun değildir, zaman damgaları için GM'i GPS/NTP'ye bağlayın.
- **Birden fazla domain / PTPv1 + PTPv2:** Bilgi amaçlıdır; Dante'de AES67 modu açıksa ikisi birlikte görülür.

## Kayıt (uzun süreli izleme) {#kayit}

Ağı belli bir süre izleyip sonucu dosyaya kaydeder: ör. 15 dakika, 1 saat ya da bütün gece.

1. **● Kayıt…** düğmesine basın.
2. **Süre** (5 dakika – 24 saat ya da **Ben durdurana kadar**), **özet aralığı** (her 1 sn – her dakika), **dosya türü** ve **klasörü** seçin.
3. **● Kaydı başlat**'a basın. Dinleme açık değilse önce dinleme başlar.

- Kayıt sürerken düğmede geçen süre yazar (**■ 12:08**), alt satırda süre ve klasör görünür. Düğmeye basınca kayıt erken biter.
- Süre dolunca kayıt biter, **dinleme devam eder**. Dinlemeyi durdurursanız ya da programı kapatırsanız kayıt da biter ve dosyalar yazılır.
- **Metin (.log):** canlı yazılır; program beklenmedik şekilde kapansa da o ana kadarki kayıt kalır. Her satırda tarih-saat, tür (OLAY, DİKKAT, SORUN, BİTTİ, ÖZET) ve açıklama vardır. Sonunda alan başına özet bulunur.
- **Excel (.xlsx):** kayıt bitince yazılır, dört sayfadır:

| Sayfa | İçerik |
|---|---|
| Özet | Başlangıç / bitiş, toplam mesaj, uyarı sayıları; alan başına görülen grandmaster'lar, master'sız ve çakışmalı geçen süre, Sync/s en düşük / ortalama / en yüksek, en yüksek jitter |
| Zaman çizelgesi | Seçilen aralıkla her alan için: grandmaster, P1/P2, class, Sync/s, Announce/s, fark, jitter, master ve istemci sayısı, durum (sorunlu satırlar renkli) |
| Olaylar | Olay günlüğü, uyarıların başladığı ve bittiği anlar |
| Cihazlar | Kayıt boyunca görülen bütün PTP cihazları, ilk / son görülme zamanı ve mesaj sayıları |

- Seçilen grandmaster değişince olay günlüğüne "Seçilen grandmaster değişti: eski → yeni, fark: önce / sonra" satırı yazılır; kayıt açıksa .log ve Excel'e de geçer, Zaman çizelgesine o an mavi bir satır eklenir. Satır en geç 3 saniye içinde yazılır.
- Aynı uyarı içindeki sayılar değişse de (ör. Sync hızı) tek uyarı sayılır; sadece başladığı ve bittiği an yazılır.
- Varsayılan klasör: **Belgeler\Technoscope\PTP Kayıtları**. Dosya adı başlangıç zamanını içerir (ör. `PTP_kayit_2026-12-14_101500.xlsx`).
- Uzun kayıtlarda (saatler) özet aralığını 10 sn ya da daha uzun seçin; Excel dosyası küçük kalır.

## Master (simülatör) modu {#master}

Sahada henüz grandmaster yokken bilgisayarı geçici bir PTPv2 grandmaster yapar: Announce, Sync ve Follow_Up gönderir, Delay_Req'lere Delay_Resp ile cevap verir.

1. Önce dinlemeyi başlatın.
2. Profil (AES67, ST 2059-2, IEEE 1588 varsayılan), domain, Priority 1/2 ve class seçin.
3. **Master'ı başlat**'a basın ve uyarıyı onaylayın.

- Varsayılan **P1 250 / class 248**: ağda gerçek bir grandmaster varsa o kazanır.
- Ağda daha iyi bir master görülürse program kendiliğinden **pasife geçer** ve yayını durdurur (BMCA).
- Dinleme durunca ya da program kapanınca yayın durur.

> **Sadece test ve lab için.** Yazılım zaman damgası yüzünden saat yüzlerce mikrosaniye oynayabilir. Canlı yayın ağında kullanmayın. Dante cihazları varsayılan olarak PTPv1 kullanır; bu modu ancak AES67 modu açıksa takip ederler.


## Güncelleme {#guncelleme}

Program açılışta internetten yeni sürüm olup olmadığına bir kez bakar. İnternet yoksa hiçbir şey göstermez.

- Yeni sürüm varsa başlıkta "by Kamil Özgen · Technoscope" yazısının yerinde sarı bir bağlantı çıkar: **Yeni sürüm vX.Y hazır · Güncelle**.
- Bağlantıya basınca program onay ister. **Evet** derseniz yeni sürümü indirir, aynı klasöre koyar, yeni sürümü açar ve eski exe'yi siler.
- Program kendiliğinden hiçbir şey kurmaz. Siz basmadıkça bir şey değişmez.
- Dinleme ya da Master modu açıksa önce durdurun.
- Ayarlarınız korunur.
- Program yazılamayan bir klasördeyse sürüm sayfası tarayıcıda açılır; yeni zip'i oradan indirin.
- Sağ üstteki **Güncellemeleri denetle** bağlantısı istediğiniz an bakar; yeni sürüm yoksa ya da internete ulaşılamazsa bunu söyler.
- Sağ alttaki **Masaüstüne kısayol oluştur** düğmesi masaüstüne "PTP Monitor" kısayolunu koyar. Güncellemeden sonra kısayol kendiliğinden yeni sürümü açar.
- Program ikinci kez açılmaz: kısayola yeniden basınca açık olan pencere öne gelir.
- Alttaki **Çarpıya basınca kapanmasın, saatin yanında çalışsın** kutusu seçiliyse pencereyi kapatınca program saatin yanında çalışmaya devam eder. Simgeye tıklayınca pencere gelir; sağ tıkta **Çıkış** vardır.
- **Windows ile başlat** Görev Zamanlayıcı'ya bir görev ekler; açılışta izin sorusu çıkmaz. **Windows açılışında saatin yanında başlasın** seçiliyse pencere açılmadan başlar. Dinleme kendiliğinden başlamaz.

## Sorunlar {#sorunlar}

- **Hiç mesaj gelmiyor:** Doğru kart mı seçili? Switch'te IGMP snooping varsa bir querier açık mı? PTP başka bir VLAN'da mı? Güvenlik duvarı kuralı eklendi mi (program yönetici olarak açılmalı)?
- **Port meşgul:** Dante Controller / DVS açıksa kutucuğu işaretleyin. Program portu tutan uygulamanın adını günlüğe yazar.
- **Sadece istemciler görünüyor:** Master başka bir VLAN'da ya da switch Announce/Sync mesajlarını bu porta iletmiyor olabilir.
- **Yakl. fark büyük:** Bu bilgisayarın saati yanlış olabilir; PTP grandmaster'ın değil. Karşılaştırma amaçlıdır.
- Soru ve öneriler için programdaki **İletişim** bağlantısını kullanın.
