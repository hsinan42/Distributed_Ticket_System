# Perde · Dağıtık Sinema Bilet Sistemi

Aynı koltuğa yüzlerce istek geldiğinde bile tek koltuğu iki kez satmayan bir sinema bilet sistemi. Backend .NET 10 mikroservisleri, arayüz React ile yazıldı. Ödemeler simüledir; gerçek para veya kart bilgisi kullanılmaz.

## Hızlı başlangıç

Yalnızca Docker Desktop gerekir.

```powershell
.\Setup.ps1
```

```powershell
docker compose up -d --build --wait
```

[http://localhost:8080](http://localhost:8080) adresini aç. Boş katalog ilk açılışta demo filmler, salonlar ve bir haftalık seansla doldurulur; veritabanı migration'ları kendiliğinden uygulanır.

- `Setup.ps1`, `.env` dosyasındaki eksik şifre ve anahtarları rastgele üretir. Var olan değerleri değiştirmez.
- Yönetici girişi `.env` içindeki `ADMIN_EMAIL` ve `ADMIN_PASSWORD` değerleridir.
- 8080 portu doluysa: `.\Setup.ps1 -GatewayPort 8090` (`.env` içindeki `GATEWAY_PORT` satırı).

| Adres | Ne |
| --- | --- |
| `http://localhost:8080` | Web arayüzü ve API gateway (Nginx) |
| `http://localhost:8080/{identity,event,reservation,order,payment}/swagger` | Servislerin Swagger sayfaları |
| `http://localhost:16686` | Jaeger: servisler arası istek izleme |
| `http://localhost:15672` | RabbitMQ yönetimi (kullanıcı `ticketing`, şifre `RABBITMQ_PASSWORD`) |
| `http://localhost:5050` | pgAdmin (isteğe bağlı: `docker compose --profile tools up -d pgadmin`) |

Test kartları: `4242 4242 4242 4242` başarılı, `4000 0000 0000 0002` reddedilir, `4000 0000 0000 9995` limit yetersiz, `4000 0000 0000 0044` zaman aşımı.

## Mimari

```mermaid
flowchart LR
    Browser --> Nginx[Nginx gateway]
    Nginx --> Web[React arayüz]
    Nginx --> Identity & Event & Reservation & Order
    Reservation -- HTTP --> Event
    Order -- HTTP --> Event
    Order -- HTTP --> Reservation
    Reservation <--> MQ[(RabbitMQ)]
    Order <--> MQ
    Payment <--> MQ
    Reservation <--> Redis[(Redis)]
    Identity --- IDB[(identitydb)]
    Event --- EDB[(eventdb)]
    Reservation --- RDB[(reservationdb)]
    Order --- ODB[(orderdb)]
    Payment --- PDB[(paymentdb)]
```

| Servis | Sorumluluk |
| --- | --- |
| IdentityService | Kayıt, giriş, JWT üretimi |
| EventService | Filmler, salonlar, seanslar (`Event`), koltuk ve fiyat bilgisi |
| ReservationService | Koltuk müsaitliği, geçici ayırma, süre dolumu, canlı koltuk akışı |
| OrderService | Sipariş, idempotency, satın alma sonucu |
| PaymentService | Simüle ödeme ve iade |

Her servisin kendi veritabanı vardır; hiçbiri başkasının tablosunu okumaz. Tek proje içinde `Domain`, `Business`, `Infrastructure`, `Api` klasörleri kullanılır ve bağımlılık yönü mimari testlerle denetlenir. `backend/Shared` yalnızca teknik altyapıyı (JWT doğrulama, hata yanıtları, loglama, outbox/inbox, mesaj sözleşmeleri) taşır; iş kuralı içermez.

## Satın alma akışı (choreography saga)

```mermaid
sequenceDiagram
    participant C as Tarayıcı
    participant O as Order
    participant R as Reservation
    participant P as Payment
    C->>R: POST /api/reservations (koltuklar)
    R-->>C: 201 holdId, 10 dakika
    C->>O: POST /api/orders (Idempotency-Key)
    O-->>C: 202 Pending
    O->>R: OrderCreated
    R->>P: ReservationLocked (koltuklar siparişe kilitlendi)
    alt ödeme başarılı
        P->>R: PaymentSucceeded
        R->>O: ReservationConfirmed (koltuk Sold)
    else ödeme başarısız
        P->>R: PaymentFailed (koltuk serbest)
        P->>O: PaymentFailed (sipariş Failed)
    end
    opt ödeme sürerken kilit süresi dolarsa
        R->>O: ReservationRejected
        R->>P: ReservationRejected (başarılı ödeme iade edilir)
        P->>O: PaymentRefunded
    end
```

## Çözülen problemler

**Overselling.** Garanti PostgreSQL'dedir: `TicketInventories.Version` üzerinde optimistic concurrency ve aktif rezervasyonlar için kısmi unique index (`UX_Reservations_ActiveTicket`). Çoklu koltuk isteği tek transaction'dır: ya hepsi ayrılır ya hiçbiri. Koltuklar sıralı işlenir, böylece çakışan istekler deadlock oluşturmaz.

**Koltuk istifleme.** Bir kullanıcının seans başına tek bekleyen seçimi olabilir (en fazla 6 koltuk). Paralel istekler `pg_advisory_xact_lock` ile sıraya girer.

**Redis.** Koltuk başına kısa ömürlü kilit, yarışı kaybedecek isteklerin çoğunu veritabanına gitmeden reddeder; ayrıca koltuk değişikliklerini pub/sub ile yayınlar (tarayıcıya Server-Sent Events). Redis kapalıysa sistem veritabanı garantisiyle çalışmaya devam eder.

**Idempotency.** `POST /api/orders` zorunlu `Idempotency-Key` alır. Sipariş, anahtar kaydı ve giden mesaj tek transaction'da yazılır. Aynı anahtar aynı yanıtı döndürür; farklı gövdeyle kullanılırsa `422`.

**Outbox.** İş değişikliği ve yayınlanacak olay aynı transaction'a yazılır; arka plan işçisi broker onayı aldıktan sonra işaretler. Teslimat "en az bir kez"dir.

**Inbox.** Tüketici mesaj kimliğini iş değişikliğiyle aynı transaction'da `ProcessedMessages` tablosuna yazar; tekrar teslim edilen mesaj ikinci kez işlenmez. Hata alan mesaj 5 saniye arayla yeniden denenir, 5 denemeden sonra `<kuyruk>.dead` kuyruğuna ayrılır.

**Güvenlik.** Kullanıcı kimliği istekten değil doğrulanmış JWT'den okunur; fiyat katalogdan alınır; başkasının kaydı `404` döner; `/internal/*` yolları gateway'de kapalıdır; giriş denemeleri hız sınırlıdır.

**Gözlemlenebilirlik.** Serilog logları `TraceId` taşır; OpenTelemetry izleri HTTP, veritabanı ve RabbitMQ boyunca aynı trace'te Jaeger'a gider.

## Geliştirme

.NET 10 SDK kurulu ise:

```powershell
dotnet build backend/DistributedTicketSystem.sln
```

```powershell
dotnet test --project tests/Ticketing.Tests/Ticketing.Tests.csproj
```

Entegrasyon testleri Testcontainers ile geçici PostgreSQL açar. Uçtan uca testler ve yük testi için [docs/testing.md](docs/testing.md).

Arayüzü sıcak yenilemeyle geliştirmek için (Node 24+; sistem Docker'da çalışırken), `Frontend` klasöründe `npm install` sonra `npm run dev`. Gateway 8080'de değilse `Frontend/.env.local` içine `VITE_API_TARGET=http://localhost:8090` yaz.

### Migration

```powershell
.\Migrate.ps1 Event Add AddSomething
```

```powershell
.\Migrate.ps1 Order Update
```

Servis adı: `Identity`, `Event`, `Reservation`, `Order`, `Payment`. `Add` dosya üretir (uygulamadan önce `Up`/`Down` kodunu incele), `List` durumu gösterir. Komut projeyi Linux konteynerinde restore eder; ardından Windows'ta yol hatası görürsen `dotnet restore backend/DistributedTicketSystem.sln --force` çalıştır.

`New-Service.ps1 -Name <Ad>Service` bağımsız bir servis iskeleti üretir; ortak altyapıyı kullanacaksa `Shared` referansını ve Compose tanımını ayrıca ekle.

### Klasörler

```text
backend/      mikroservisler ve Shared
Frontend/     React + TypeScript arayüz
tests/        xUnit birim ve entegrasyon testleri
scripts/      uçtan uca test botu ve k6 yük testi
docker/       Nginx, pgAdmin ve EF aracı ayarları
```

## Sınırlar ve sıradaki adımlar

Bu bir portföy/öğrenme projesidir; canlıya almadan önce en az şunlar gerekir: TLS, gizli anahtar yönetimi, `ASPNETCORE_ENVIRONMENT=Production` (Swagger kapanır), simetrik JWT anahtarı yerine asimetrik imza ve token yenileme, işlenmiş outbox/inbox kayıtlarını temizleyen bir görev, dead-letter kuyrukları için uyarı ve gerçek ödeme sağlayıcısı.

Planlananlar:

- **3D salonda koltuk seçimi.** Salon verisi her koltuğun sıra ve sütun konumunu verir. [`SeatPickerProps`](Frontend/src/seating/types.ts) sözleşmesini uygulayan bir 3D bileşen, rezervasyon mantığına dokunmadan 2D planın yerine geçebilir.
- Bildirim servisi (bilet e-postası).
- Bilinen mimari iyileştirmeler: [docs/architecture-backlog.md](docs/architecture-backlog.md).
