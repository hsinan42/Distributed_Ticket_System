# Rezervasyon test botu

Python 3.10 veya üstü yeterli; ek paket kurulumu gerektirmez. Servisler ve migration uygulanmış PostgreSQL veritabanları çalışır durumda olmalı. ReservationService rezervasyon endpoint'i mevcut kodda yalnızca `Development` ortamında açıktır.

Repo kökünden, Docker Compose servis adresleriyle (EventService `http://localhost:8083`, ReservationService `http://localhost:8082`):

```powershell
python scripts/test_reservations.py --concurrency 50
```

EventService'in dış portu `8083` olarak ayarlanmıştır; Expo gibi uygulamaların sık kullandığı `8081` portuyla çakışmaz. Eski konteyner port eşlemesini güncellemek için `docker compose up -d --build event-service reservation-service` çalıştır. Konteyner içindeki EventService portu ve servisler arası adres `http://event-service:8080/` olarak kullanılır.

Bot test verisi oluşturmadan önce `/api/events` cevabının JSON etkinlik listesi olduğunu doğrular. Yanlış adresteki bir web uygulamasının `/health` isteğine HTML ile `200` dönmesi testi başlatmak için yeterli değildir. `Create test event ... 404` veya `EventService API was not found` hatasında `--event-url` ve Compose port eşlemesini kontrol et.

Her yarış turu yeni bir etkinlik ve tek bir bilet oluşturur. Etkinliği yayımlar ve farklı kullanıcı kimlikleriyle aynı bilete istek gönderir. Tüm katılımcılar bir `threading.Barrier` üzerinde hazır olduktan sonra birlikte serbest bırakılır. İstekler otomatik tekrar edilmez. Başlangıç zamanları arasındaki fark ve HTTP durum dağılımı raporlanır; bu bir istek yarışı testidir, sunucu kapasitesi benchmark'ı değildir.

Yerel `dotnet run` adresleriyle:

```powershell
python scripts/test_reservations.py --event-url http://localhost:5274 --reservation-url http://localhost:5107 --concurrency 50
```

Birden fazla taze biletle tekrar ve PostgreSQL doğrulaması:

```powershell
python scripts/test_reservations.py --concurrency 100 --rounds 3 --verify-db --report "$env:TEMP/reservation-test-report.json"
```

`--verify-db`, repo kökünde `docker compose exec -T reservation-db psql` çalıştırır. Mevcut Compose tanımındaki `reservationapp` kullanıcısı ve `reservationdb` veritabanını kullanır; şifreyi komut satırına yazmaz. Docker PATH'te değilse `--docker-command` ile executable'ın tam yolunu ver. SQL yalnızca botun bilet kimlikleri için okuma yapar. Bu, servisler arası veri erişimi değil, test aracının kalıcı veriyi denetlemesidir.

## Kontroller

- Servislerin `/health` endpoint'leri cevap verir.
- EventService'in iç endpoint cevabı doğrudan DTO'dur: JSON kökünde `ticketId`, `eventId`, `canReserve` bulunur. ReservationService HTTP istemcisi bu cevabı `TicketSnapshot` olarak okur.
- N eşzamanlı istek için tam bir `201`, N-1 adet `409` döner; `503`, `500` veya timeout testi başarısız yapar.
- Başarılı response içindeki rezervasyon, bilet ve kullanıcı kimlikleri geçerlidir; durum `Pending`, bildirilen TTL yaklaşık 10 dakikadır.
- Aynı kullanıcı ve farklı kullanıcı rezervasyonu tekrar istediğinde `409` döner. Bu kontrol idempotent response replay testi değildir.
- Olmayan bilet `404`, boş kimlik `422`, GUID biçimi bozuk kimlik `400` döndürür.
- Taslak etkinlik bilet listesi ve rezervasyonu, iptal edilmiş etkinlik rezervasyonu ve başlamış etkinlik rezervasyonu `422` döndürür.
- Silinmiş etkinlik rezervasyonu ve bilet listesi `404` döndürür.
- DB kontrolü açıksa başarılı bilette tam bir `Pending` rezervasyon, tam bir `Reserved` envanter, `Version=1` ve HTTP cevabıyla eşleşen rezervasyon/kullanıcı kimlikleri bulunur.
- Reddedilen iş kuralı senaryolarının biletlerinde rezervasyon ve envanter kaydı bulunmaz.

Exit kodları: `0` seçilen kontroller geçti; `1` kontrol başarısız; `2` hazırlık, servis erişimi veya API sözleşmesi nedeniyle test tamamlanamadı. DB seçeneği olmadan başarı yalnızca HTTP kontrollerini doğrular; ilk milestone için kalıcı veri de kontrol edilmelidir.

Bot kendi test kayıtlarını oluşturur ve kimliklerini yazdırır. Yarış etkinlikleri/rezervasyonları incelemek için kalır. İş kuralları için oluşturduğu ayrı etkinliği silme senaryosunda soft delete eder. Önceden mevcut etkinlikleri değiştirmez.

Otomatik rezervasyon expiration, ödeme, JWT authorization, mesajlaşma ve idempotent response replay bu testte yoktur. `expiresAt` kontrolü otomatik expiration'ın çalıştığını kanıtlamaz.

Botun kendisinin yanlış başarı raporlamadığını doğrulayan testler:

```powershell
python -m unittest discover -s scripts/tests -v
```
