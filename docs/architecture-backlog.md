# Mimari yapılacaklar

## Katman bağımlılıklarını otomatik denetle

**Durum:** Planlandı.

Her mikroservis tek bir `.csproj` içinde `Domain`, `Business`, `Infrastructure` ve `Api` klasörlerini kullanıyor. Klasörler ve namespace'ler bağımlılık yönünü anlatıyor, ancak derleyici aynı proje içindeki katmanlar arasında yanlış referansı engellemiyor. Bu nedenle katman kuralları şu anda kod incelemesine bağlı.

İleride mimari test veya analyzer ekleyerek şu kuralları otomatik doğrula:

- `Domain` katmanı, `Business`, `Infrastructure` veya `Api` katmanlarına ya da EF Core/ASP.NET Core gibi dış ayrıntılara bağımlı olmamalı.
- `Business`, `Domain` ve kendi soyutlamalarını kullanabilmeli; `Infrastructure` veya `Api` tiplerine bağımlı olmamalı.
- `Infrastructure`, `Business` soyutlamalarını ve `Domain` tiplerini kullanabilmeli.
- `Api` endpointleri iş akışını `Business` üzerinden çağırmalı. Uygulama başlangıcındaki DI kayıtları `Infrastructure` uygulamalarını bağlayabilmeli.

**Tamamlanma ölçütü:** Kuralları ihlal eden örnek bir referans testte başarısız olmalı; test CI'da çalışmalı. Kontrol, servis başına tek uygulama projesi kuralını korumalı.
