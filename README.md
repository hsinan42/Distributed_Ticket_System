# Distributed Ticket System

A .NET 10 ticketing backend being developed as independently deployable microservices. The current foundation contains two services:

| Service | Owns |
| --- | --- |
| EventService | Event details and ticket catalog data such as seat and price |
| ReservationService | Ticket availability and, in the next stages, reservations |

Each service has one application project with `Domain`, `Business`, `Infrastructure`, and `Api` folders. The services do not reference each other's projects or share domain entities. Order and payment services, persistence, messaging, and reservation behavior are planned but are not implemented yet.

From the repository root, build both services with `dotnet build backend/DistributedTicketSystem.sln`. Each service currently exposes `/health` and has its own Dockerfile. To run them locally, use `dotnet run --project backend/EventService` and `dotnet run --project backend/ReservationService` in separate terminals.

## Yeni servis oluşturma (PowerShell)

Repo kökünde çalıştır:

```powershell
.\New-Service.ps1 -Name Order
```

`-Name` yalnızca kök adı alır: `Order` değeriyle `backend/OrderService` projesi, `OrderDbContext` ve varsayılan `ConnectionStrings:OrderDb` bağlantı anahtarı oluşturulur. Script tek bir .NET 10 projesini `backend/DistributedTicketSystem.sln` çözümüne ekler. `Domain`, `Business`, `Infrastructure`, `Api` klasörleri; `BaseEntity`, `IRepository<TEntity>` ve EF Core uygulaması; PostgreSQL ve DI kaydı; hata middleware'i, `/health`, Swagger, Dockerfile ve yerel HTTP profili hazır gelir. Farklı bağlantı anahtarı veya port gerekiyorsa `-ConnectionStringName MyDb -HttpPort 5110` kullan. Port verilmezse mevcut launch profillerindeki portlara bakılarak 5100-5999 aralığından biri seçilir. Aynı isimde klasör varsa script dosyaları değiştirmeden durur.

Bağlantı bilgisini koda yazma. Yerel geliştirme için örneğin .NET user secrets kullan:

```powershell
dotnet user-secrets set "ConnectionStrings:OrderDb" "<PostgreSQL bağlantı adresi>" --project backend/OrderService/OrderService.csproj
dotnet build backend/OrderService/OrderService.csproj
dotnet run --project backend/OrderService/OrderService.csproj
```

Yeni servisin PostgreSQL veritabanını ve gerekiyorsa Compose tanımını ayrıca oluştur. Kendi entity, iş kuralları, API sözleşmeleri ve EF migration'ları servis ihtiyacına göre eklenir. Repository değişiklikleri `SaveChangesAsync` çağrısıyla kaydedilir; `Delete` soft delete uygular. `Query` yalnızca aynı servis içindeki gerekli özel sorgular için kullanılmalıdır.

## EventService migration işlemleri (PowerShell)

Komutları **repo kökünde** çalıştır. Docker Desktop açık olmalı; `.env` dosyasında `.env.example` içindeki `EVENT_DB_PASSWORD` değeri tanımlı olmalı. İlk kullanımda EF araç imajını oluştur ve veritabanını başlat:

```powershell
docker compose build event-ef
docker compose up -d event-db
```

Entity veya EF yapılandırmasını değiştirdikten sonra yeni migration oluştur. `YeniMigrationAdi` yerine değişikliği anlatan, daha önce kullanılmamış bir ad yaz:

```powershell
docker compose --profile tools run --rm --entrypoint /bin/sh event-ef -c 'dotnet restore backend/EventService/EventService.csproj --force && dotnet-ef migrations add YeniMigrationAdi --project backend/EventService/EventService.csproj --startup-project backend/EventService/EventService.csproj --context EventDbContext --output-dir Infrastructure/Persistence/Migrations'
```

Bu komut yalnızca `backend/EventService/Infrastructure/Persistence/Migrations` altında dosya üretir; veritabanını değiştirmez. Oluşan migration dosyasındaki `Up` ve `Down` işlemlerini kontrol et. Özellikle mevcut kayıtlara eklenecek zorunlu sütunların varsayılan değerlerini incele.

Dosya doğruysa bekleyen migration'ları EventService veritabanına uygula:

```powershell
docker compose --profile tools run --rm --entrypoint /bin/sh event-ef -c 'dotnet restore backend/EventService/EventService.csproj --force && dotnet-ef database update --project backend/EventService/EventService.csproj --startup-project backend/EventService/EventService.csproj --context EventDbContext'
```

**Önceki hatanın nedeni:** `event-ef`, Windows'taki proje klasörünü Linux konteynerine bağlıyor. Windows'ta yapılan NuGet restore işlemi `obj/project.assets.json` dosyasına `C:\Program Files (x86)\Microsoft Visual Studio\Shared\NuGetPackages` yolunu yazmıştı. Linux'ta bu yol bulunmadığından migration komutu derleme sırasında durdu. Yukarıdaki `dotnet restore --force` paket yollarını konteyner için yeniden oluşturur. `--rm` her komutta yeni konteyner açtığı için restore ve EF komutu **aynı `run` içinde** çalışır. Sonrasında Windows'ta yerel derleme benzer bir yol hatası verirse repo kökünde `dotnet restore backend/EventService/EventService.csproj --force` çalıştır.
