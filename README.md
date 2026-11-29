# Nocturne · Dağıtık Sinema Bilet Sistemi

Nocturne, canlı koltuk seçimi ve demo ödeme sunan bir sinema bilet uygulamasıdır. React arayüzünün arkasındaki .NET 10 mikroservisleri aynı koltuğun iki kez satılmasını PostgreSQL ile önler.

![Nocturne vizyon programı, gün ve salon filtreleriyle film kartlarını gösteriyor](docs/images/nocturne-programme.jpg)

- **Seyirci akışı.** Film ve seans seçimi, canlı 2D koltuk planı, 3D salon önizlemesi, süreli koltuk ayırma ve gişede gösterilebilen bilet kodu.
- **Yönetim.** Film ekleme, salon takvimini görüntüleme, seans oluşturma ve seans iptal etme.
- **Dağıtık satın alma.** RabbitMQ üzerinden ödeme ve rezervasyon saga’sı, tekrar edilen siparişleri engelleyen idempotency anahtarları ve uçtan uca izleme.

Demo katalogdaki filmler kurgusaldır. Ödeme ekranı dört test senaryosu sunar. [Yarış testi sonuçları ve test komutları](docs/testing.md).

## Hızlı başlangıç

Docker Compose ve PowerShell gerekir. Windows’ta depo kökünde aşağıdaki komutları çalıştır. macOS ve Linux’ta ilk komutu `pwsh -File ./Setup.ps1` olarak kullan.

```powershell
.\Setup.ps1
```

```powershell
docker compose up -d --build --wait
```

[http://localhost:8080](http://localhost:8080) adresini aç. Boş katalog ilk açılışta demo filmler, salonlar ve bir haftalık seansla doldurulur; veritabanı migration'ları kendiliğinden uygulanır.

- `Setup.ps1`, `.env` dosyasındaki eksik şifre ve anahtarları rastgele üretir. Var olan değerleri değiştirmez.
- Yönetici girişi `.env` içindeki `ADMIN_EMAIL` ve `ADMIN_PASSWORD` değerleridir.
- 8080 portu doluysa ilk kurulumda `.\Setup.ps1 -GatewayPort 8090` kullan. Mevcut kurulumda `.env` dosyasında `GATEWAY_PORT=8090` ayarla ve Compose’u tekrar başlat.

### Telefondan deneme

Sistem varsayılan olarak yalnızca kurulu olduğu bilgisayardan açılır. Güvendiğin bir yerel ağda Nginx'i ağa açmak için:

```powershell
$env:GATEWAY_BIND='0.0.0.0'; docker compose up -d --no-deps nginx; Remove-Item Env:GATEWAY_BIND
```

Telefonda `http://<bilgisayarın IPv4 adresi>:<GATEWAY_PORT>` adresini aç. Aynı ağdaki herkes arayüze, API'ye ve Swagger sayfalarına erişebilir ve bağlantı şifresizdir; yönetici hesabıyla telefondan girme. Veritabanı ve yönetim portları kapalı kalır. Ayar bilgisayar yeniden başlasa da sürer; kapatmak için:

```powershell
docker compose up -d --no-deps nginx
```

| Adres | Ne |
| --- | --- |
| `http://localhost:8080` | Web arayüzü ve API gateway (Nginx) |
| `http://localhost:8080/{identity,event,reservation,order,payment}/swagger` | Servislerin Swagger sayfaları |
| `http://localhost:16686` | Jaeger: servisler arası istek izleme |
| `http://localhost:15672` | RabbitMQ yönetimi (kullanıcı `ticketing`, şifre `RABBITMQ_PASSWORD`) |
| `http://localhost:5050` | pgAdmin (isteğe bağlı: `docker compose --profile tools up -d pgadmin`) |

Test kartları: `4242 4242 4242 4242` başarılı, `4000 0000 0000 0002` reddedilir, `4000 0000 0000 9995` limit yetersiz, `4000 0000 0000 0044` zaman aşımı.

## 3D salon (prototip)

Koltuk sayfasında **3D salon önizleme** ile perdeyi seçilen koltuktan görebilir ve oklarla komşu koltuklara geçebilirsin. 2D ve 3D görünümleri aynı seçimi ve canlı müsaitlik bilgilerini paylaşır.

![Nocturne’de koltuk seçimi ve üç boyutlu salon önizlemesi](docs/images/nocturne-3d-hall.jpg)

- Salon, koltuk verisinden (sıra, sütun, koridor, VIP sırası, salon formatı) kodla üretilir; yeni bir salon için model hazırlamak gerekmez. Gerçek salon ölçüleri tutulmadığı için perde boyutu ve mesafeler formata göre varsayılır, ekrandaki değerler yaklaşıktır.
- Bilgisayarda yüksek kalite (ayrıntılı koltuk, temas gölgeleri), telefon, tablet ve zayıf cihazlarda hafif sürüm açılır; sağ alttaki veya sağ üstteki **Kalite** düğmesiyle değiştirilebilir.
- 3D kodu ve koltuk modelleri, bu görünüm ilk kez açıldığında yüklenir.
- Koltuk modellerini Blender 5.x ve [model oluşturma betiği](scripts/blender/make_seat.py) ile yeniden üretebilirsin.

```sh
blender --background --factory-startup --python scripts/blender/make_seat.py -- --out Frontend/src/seating/three/models
```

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

Arayüzü sıcak yenilemeyle geliştirmek için Docker servisleri çalışırken `Frontend` klasöründe Node 24 ile `npm ci` ve `npm run dev` çalıştır. Gateway 8090 portundaysa `Frontend/.env.local` içine `VITE_API_TARGET=http://localhost:8090` yaz.

Demo afişleri Stitch tasarım çıktısından, Nocturne logosu bu proje için hazırlanan marka çalışmasından geliyor. Arayüz, katalogda bir afiş adresi varsa o görseli kullanır. [İlk Stitch tasarım brief’i](docs/stitch-frontend-prompt.md).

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
scripts/      uçtan uca test botu, k6 yük testi ve Blender koltuk modeli
docker/       Nginx, pgAdmin ve EF aracı ayarları
```

## Sınırlar ve sıradaki adımlar

Bu bir portföy/öğrenme projesidir; canlıya almadan önce en az şunlar gerekir: TLS, gizli anahtar yönetimi, `ASPNETCORE_ENVIRONMENT=Production` (Swagger kapanır), simetrik JWT anahtarı yerine asimetrik imza ve token yenileme, işlenmiş outbox/inbox kayıtlarını temizleyen bir görev, dead-letter kuyrukları için uyarı ve gerçek ödeme sağlayıcısı.

Planlananlar:

- **3D salonun geliştirilmesi.** Gerçek salon ölçüleri, perdede film görseli ve gerçek telefonlarda performans ölçümü. 2D ve 3D görünüm aynı [`SeatPickerProps`](Frontend/src/seating/types.ts) sözleşmesini kullanır.
- Bildirim servisi (bilet e-postası).
- Bilinen mimari iyileştirmeler: [docs/architecture-backlog.md](docs/architecture-backlog.md).
