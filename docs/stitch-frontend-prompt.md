# Perde Sineması için Stitch tasarım promptu

Bu dosya, ürünün ilk Stitch tasarım turunda kullanılan brief’i kaydeder. Uygulamanın güncel adı Nocturne.

Perde Sineması’nın mevcut web arayüzünü yeniden tasarla. Perde, Türkiye’de kullanılan bir sinema bilet uygulaması deneyimi sunar. Ziyaretçi vizyondaki filmleri ve seansları inceler, 2D plandan veya 3D salon önizlemesinden koltuk seçer, giriş yaptıktan sonra koltukları geçici olarak ayırır ve demo ödemeyi tamamlar. Biletini bir kodla görüntüler. Yönetici film ekler, seans açar ve seans iptal eder. Mevcut React + TypeScript uygulamasına uygulanabilecek, birbirine bağlı ve yüksek detaylı web ekranları üret. Aşağıdaki rotaları, veri alanlarını, rolleri ve işlem kurallarını esas al.

## Görsel yön

- Bağımsız bir sinemanın program sayfası hissini hedefle. Film afişleri ve kısa film bilgileri keşfe yön versin. Rezervasyon ekranlarında en belirgin öğeler seans, koltuklar, toplam tutar ve sıradaki işlem olsun.
- Mevcut marka kimliğindeki kömür-mor zemin (`#0C0A10`), koyu yüzey (`#16131D`), kırık beyaz metin (`#F3EFE8`) ve sıcak amber (`#F4B860`) renklerini başlangıç paleti olarak kullan. Amberi ana eylem, aktif sekme ve seçili koltuk için ayır. Metin, kenarlık ve durum renklerini kontrastı koruyacak biçimde düzenle. Koltuk durumları ve işlem sonuçları renk yanında şekil, simge veya yazıyla da anlaşılabilsin.
- Film adları ve ana başlıklarda Fraunces, gövde ve kontrollerde DM Sans kullan. Saat, fiyat, sayaç ve koltuk kodları rahat okunmalı. Markada Perde adını ve mevcut perde yayı ile üç koltuk noktasından oluşan işareti koru.
- Kurgusal filmlere özgün 2:3 afişler tasarla. Afiş alanı varsa `posterUrl` görselini kullan. Afişsiz film için başlık ve filmin iki katalog renginden üretilen, aynı ölçülerde bir afiş göster. Ana sayfada seanslara ulaşmak için uzun bir tanıtım alanının geçilmesi gerekmesin.
- Tüm metinler Türkçe olsun. Tarihleri ve saatleri `Europe/Istanbul`, sayıları `tr-TR` ve fiyatları TL biçiminde göster. Ana gezinmede `Vizyonda`, giriş yapan kullanıcıda `Biletlerim`, yönetici rolünde ayrıca `Yönetim` yer alsın. Misafire `Giriş yap`, giriş yapan kullanıcıya hesap adı ve `Çıkış` göster. Alt bilgide filmlerin kurgusal ve ödemelerin simüle olduğunu tek satırda belirt.

## Ekranlar

### Vizyonda · `/`

- Bir öne çıkan film için afiş, ad, tür, süre, yaş sınıfı, yıl ve kısa açıklama göster. `Seans seç` film detayını açsın.
- `Seanslar` bölümünde yalnızca seansı olan günleri göster. Bugün ve yarın için doğal etiketler, diğer günler için kısa gün adı ve tarih kullan. Gün değişince film kartları ve seans saatleri güncellensin. Mobilde tarih şeridi kendi içinde yatay kayabilsin.
- Film kartında afiş, başlık, tür, süre ve ilgili güne ait seans saatleri ile formatlar (`2D`, `IMAX`, `Gold Class`) olsun. Afiş ve başlık film detayına, saat doğrudan koltuk seçimine gitsin. Katalog boşken ve uygun seans yokken ilgili boş durumu göster.

### Film detayı · `/film/:movieId`

- Afiş, film adı, özet, yönetmen, tür, süre, yıl ve yaş sınıfını birlikte göster. Altına gün seçimi ve salona göre gruplandırılmış seansları yerleştir. Her grupta salon adı ve format, her seans eyleminde saat ve başlangıç fiyatı görünsün. Seans yoksa `Bu film için planlanmış seans yok.` mesajını kullan.

### Koltuk seçimi · `/seans/:showtimeId`

- Üstte film detayına dönüş, film adı, tarih, saat, salon ve formatı göster. Koltuk akışı için küçük bir `Canlı` veya `Bağlanıyor` durumu kullan. Masaüstünde salon görünümü sol tarafta, seçim özeti sağ tarafta olsun. Mobilde seçilen adet, toplam ve ana eylem için ekranın altına kompakt bir özet yerleştir. Koltuk listesine erişilebilsin ve sabit özet haritayı, 3D kontrollerini veya mesajları örtmesin.
- İlk kullanımda `2D plan` açılsın. Perde üstte, A sırası perdeye en yakın konumda olsun. Sıra harfleri, koltuk numaraları ve gerçek koridor boşlukları okunabilsin. Geniş plan kendi alanında yatay kayabilsin. Koltuk tipi `Standart`, `VIP` veya `Erişilebilir` olabilir. Kullanılabilir, seçili, başkası tarafından geçici olarak tutulan ve satılan koltukları farklı görsel işaretlerle göster. Tutulan ve satılan koltuklar seçilemesin. Lejant, dokunma ve klavye odak durumlarını tasarla. Koltuk kodu, türü, fiyatı ve durumu erişilebilir şekilde okunabilsin.
- `3D salon` seçildiğinde aynı koltuklar ve aynı seçim korunsun. Salonun genel görünümünde sürükleme ve yakınlaştırma, `Görünümü sıfırla` ve `Kalite: Yüksek / Hafif` kontrollerini göster. Bir koltuğa dokunma veya tıklama perdeyi koltuk hizasından gösteren önizlemeyi açsın. Koltuk kartında kod, tür, fiyat veya müsaitlik durumu, yaklaşık görüş açısı ve perde mesafesi, komşu koltuk okları, `Bu koltuğu seç` veya `Seçimi kaldır` ve `Salona dön` yer alsın. Mobilde koltuk kartı görüntünün altında açılsın. 3D yükleniyor ve `2D plana dön` hata durumlarını tasarla. WebGL desteği olmayan cihazda 2D plan kullanılabilsin.
- Özette seçilen koltukların kodu, fiyatı, kaldırma eylemi ve toplam yer alsın. En fazla altı koltuk seçilebilir. Misafir `Giriş yap ve devam et` ile girişe gider, sonra aynı seansa ve geçerli seçimine döner. Giriş yapan kullanıcı `Koltukları ayır` ile seçimin tamamını tek seferde ayırır. Sayaç, ayırma başarılı olduktan sonra görünür.
- Seçili bir koltuğu başkası tuttuğunda o koltuğu seçimden çıkaran, toplamı güncelleyen ve nedenini açıklayan bir durum göster. Aynı seans için kullanıcının önceden ayrılmış koltukları varsa bunları `Sizin için ayrıldı` olarak vurgula ve `Ödemeye devam et` eylemini göster. Ödeme başlamamışsa `Koltukları bırak` da sun. Koltuk seçilmemişken, ayırma isteği sürerken ve seans satışa kapalıyken ana eylemin pasif durumunu göster.

### Giriş ve kayıt · `/giris`

- Aynı ekranda `Giriş yap` ve `Kayıt ol` sekmeleri kullan. Girişte e-posta ve şifre, kayıtta ek olarak ad soyad bulunur. Kayıt şifresi en az 8 karakterdir. Alan etiketleri, doğrulama hataları ve gönderim sırasında bekleme durumu görünür olsun. Kimlik doğrulama başarılı olunca kullanıcı geldiği ekrana dönsün.

### Demo ödeme · `/odeme/:holdId`

- Film, seans, salon, ayrılmış koltuklar, her koltuğun fiyatı ve toplamı göster. Ayırmanın sonlanma zamanına göre çalışan bir geri sayım tasarla. Varsayılan ayırma süresi 10 dakikadır. Son dakikayı sayı ve görsel durumla belirginleştir. Süre dolduğunda `Süre doldu` ekranı ve `Yeniden seç` eylemi kullanıcıyı aynı seansa döndürsün.
- Ödeme formunda tek bir test kart numarası alanı bulunur. `Demo ödeme. Gerçek kart bilgisi girmeyin.` uyarısını alanın yanında göster. Tıklanabilir seçenekler `Başarılı ödeme` (4242), `Kart reddedilir` (0002), `Limit yetersiz` (9995) ve `Zaman aşımı` (0044) olsun. Kartı seçince alan dolsun. Toplam tutar ana ödeme eyleminde görünsün. Yardımcı eylem `Vazgeç ve koltukları bırak` olsun. Ödeme isteği gönderilirken ana eylem pasif kalsın. Sipariş zaten oluşturulmuşsa işlem sonucu ekranına yönlendir.

### Sipariş sonucu · `/siparis/:orderId`

- **İşleniyor.** Ödeme sonucu beklenirken otomatik güncellenen bir ekran tasarla. `Ödemeniz işleniyor` başlığı ve kısa durum açıklaması yeterli. Bilet kodu ancak sipariş tamamlandığında görünür.
- **Başarılı.** `İyi seyirler!` başlığıyla bilet kartını göster. Kartta film, tarih, saat, salon, koltuklar, toplam tutar ve gişede gösterilecek okunabilir bilet kodu (`K7MD-3RW8` gibi) yer alsın. Kartı hem sipariş sonucunda hem `Biletlerim` ekranında kullan. Kodun yanında çizgi motifi kullanılırsa dekoratif olsun. `Biletlerim` ve `Ana sayfa` bağlantıları ver.
- **Başarısız.** Kart reddi, yetersiz limit veya zaman aşımı gibi sunucudan gelen nedeni açıkça göster. İade onaylandığında `Tutar iade edildi` bilgisini kullan. `Koltukları yeniden seç` aynı seansa, ikinci eylem ana sayfaya dönsün.

### Biletlerim · `/biletlerim`

- Tamamlanan biletleri bilet kartlarıyla göster. Bekleyen ve başarısız siparişleri `Tamamlanmayan işlemler` altında daha kompakt satırlarda göster. Satırda film, tarih ve saat, durum veya hata nedeni ve tutar yer alsın. Satır sipariş sonucunu açsın. Bileti olmayan kullanıcıyı `Filmlere göz at` ile vitrine yönlendir.

### Yönetim · `/yonetim`

- Yöneticiye özel bir çalışma ekranı tasarla. Başlıca eylemler `Yeni seans`, `Yeni film` ve yaklaşan seansları görüntüleme ve iptal etme olsun.
- `Yeni seans` formunda film, salon, Türkiye saatiyle başlangıç tarih ve saati, taban fiyat bulunur. Salon listesinde ad, format ve kapasite göster. Dolu salon saat aralığı, doğrulama hatası ve başarılı kayıt durumlarını tasarla.
- `Yeni film` formunda ad, açıklama, tür, yönetmen, dakika, yıl, yaş sınıfı, ana renk, vurgu rengi ve isteğe bağlı afiş adresi bulunur.
- Yaklaşan seanslarda tarih, saat, film, salon ve `İptal et` eylemini göster. İptal onayında film adı ve seans zamanı yer alsın. Mobilde seans satırları ve iptal eylemi rahat kullanılabilsin.

## Prototip ve teslim

- Tasarım kapsamını yukarıdaki ekran ve eylemlerle sınırla. Örnek verileri prototipte kullan. Uygulamaya aktarımda mevcut katalog ve fiyat verisini, canlı müsaitliği, oturum yönlendirmelerini, rezervasyonun bitiş zamanını ve sipariş durumunu kullan.
- 1440 px masaüstü ve yaklaşık 390 px mobil için aynı tasarım sistemini kullanan ekranlar üret. Dar ekranlarda metin, form alanları ve düğmeler okunabilir olsun. Tarih şeridi ve koltuk planı gibi kendi içinde kayan alanları gövde kaydırmasından bağımsız tasarla.
- Örnek akışta aynı seans ve tutar her adımda tutarlı kalsın. `Yörüngedeki Sessizlik` · Bilim Kurgu · 138 dk · 13+ · `Salon 2` · `IMAX` · `20:45` kullan. `D-7` ve `D-8` koltukları için koltuk başına ₺280, toplam ₺560 göster. Diğer katalog afişlerinde `Son Perde`, `Gece Vardiyası`, `Rüzgârın Çocukları`, `Kayıp Rota` ve `Yarım Kalan Şarkı` adlarını kullanabilirsin.
- Önce `Vizyonda → Film detayı → 2D / 3D koltuk seçimi → Giriş → Aynı seans → Ödeme → İşleniyor → Bilet hazır → Biletlerim` yolunu bağla. Süre dolumu, koltuk çakışması, mevcut ayırmaya dönüş, reddedilen ödeme ve yönetimde seans iptalini de tıklanabilir durumlar olarak göster. 3D sahnesinin genel ve koltuğa odaklanmış durumlarını, mevcut 3D bileşenin bağlanacağı alanı gösteren prototip çerçeveleri olarak tasarla.
- Yükleniyor, boş, hata ve `Tekrar dene` durumlarını ilgili ekranlarla birlikte göster. Erişilemeyen rota için `Sayfa bulunamadı` ve `Ana sayfa` eylemi ekle. Klavye odağı, belirgin seçili durum, ikon düğmelerinin metin karşılıkları ve okunabilir hata mesajları tasarımın parçası olsun.
- Renk ve tipografi değerleriyle beraber seans düğmesi, gün sekmesi, koltuk, lejant, seçim özeti, bilet kartı, form alanı ve işlem durumlarını yeniden kullanılabilir bileşenler olarak göster. Tasarım ekranlarını, bağlı prototipi ve varsa tasarım sisteminin `DESIGN.md` çıktısını aynı Stitch projesinde teslim et.
