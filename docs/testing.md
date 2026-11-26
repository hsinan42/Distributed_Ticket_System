# Testler

## .NET birim ve entegrasyon testleri

```powershell
dotnet test --project tests/Ticketing.Tests/Ticketing.Tests.csproj
```

Docker Desktop açık olmalı: entegrasyon testleri geçici bir PostgreSQL konteyneri açar ve gerçek migration'ları uygular. Yarış testleri Redis olmadan çalışır; böylece garantinin veritabanından geldiği kanıtlanır. Kapsam: tek koltukta eşzamanlı istekler, çakışan çoklu koltuk istekleri, kullanıcı başına tek seçim, süre dolumu, inbox ile tekrar teslim, ödeme sonuçları, sipariş idempotency, salon programı çakışmaları ve katman bağımlılık kuralları.

## Uçtan uca test botu

Sistem Docker Compose ile çalışırken (`docker compose up -d --wait`), Python 3.10+ ile; ek paket gerekmez:

```powershell
python scripts/test_reservations.py --concurrency 100 --rounds 3 --verify-db
```

Bilgisayarda Python yoksa aynı testi Docker ile çalıştır:

```powershell
docker run --rm --network distributed_ticket_system_default -v "${PWD}:/repo:ro" -w /repo python:3.13-alpine python scripts/test_reservations.py --url http://nginx
```

Bot adresi, JWT anahtarını ve yönetici girişini `.env` dosyasından okur (ortam değişkenleri önceliklidir). Yarış katılımcıları için yerel anahtarla geliştirme token'ları üretir; bu yüzden yalnızca kendi geliştirme ortamında kullanılır. Oluşturduğu test etkinliklerini sonunda soft delete eder (`--keep-fixtures` ile bırakır). Her çalıştırma bir test kullanıcısı kaydeder.

Kontroller:

- Servis sağlığı, gateway'in `/internal/*` yollarını `403` ile kapatması.
- Anonim, müşteri ve sahte imzalı token ile yetki kuralları; kayıt ve giriş hataları.
- N kullanıcı, tek koltuk: tam bir `201`, N-1 adet `409`.
- Çoklu koltuk atomikliği, sahiplik, iptal, kullanıcı başına tek seçim, koltuk sınırı.
- Taslak, iptal edilmiş, başlamış ve silinmiş etkinlik kuralları.
- 20 paralel aynı `Idempotency-Key`: tek sipariş; saga'nın tamamlanması.
- Reddedilen, limit yetersiz ve zaman aşımı ödemelerinde koltuğun satışa dönmesi.
- Canlı koltuk akışında (SSE) değişikliğin gelmesi.

Seçenekler: `--verify-db` PostgreSQL kayıtlarını `docker compose exec` ile okur (bot bilgisayarda çalışırken). `--check-expiry` süre dolumunu da bekler; kısa tutmak için `.env` içine `RESERVATION_LIFETIME_SECONDS=15` yazıp `docker compose up -d` çalıştır. `--report rapor.json` sonuçları kaydeder. Çıkış kodları: `0` geçti, `1` kontrol başarısız, `2` test tamamlanamadı.

Botun yanlış başarı raporlamadığını doğrulayan testler:

```powershell
python -m unittest discover -s scripts/tests -v
```

## Yük testi (k6)

`.env` içindeki `JWT_SIGNING_KEY` ve `ADMIN_PASSWORD` değerlerini bu terminale yükle:

```powershell
Get-Content .env | Where-Object { $_ -cmatch '^(JWT_SIGNING_KEY|ADMIN_PASSWORD)=' } | ForEach-Object { $k, $v = $_ -split '=', 2; Set-Item "env:$k" $v }
```

500 kullanıcı, 1 koltuk (`USERS` ve `SEATS` değiştirilebilir):

```powershell
Get-Content scripts/load/seat-race.js -Raw -Encoding UTF8 | docker run --rm -i --network distributed_ticket_system_default -e JWT_SIGNING_KEY -e ADMIN_PASSWORD -e USERS=500 -e SEATS=1 grafana/k6 run -
```

Test, kazanan sayısı koltuk sayısını aşarsa, `201`/`409` dışında bir yanıt gelirse veya bir koltuk iki kez tutulursa başarısız olur.

26 Kasım 2026'da geliştirici bilgisayarında ölçülen sonuçlar (kapasite benchmark'ı değil, doğruluk kontrolü):

| Senaryo | Başarılı | Çakışma | Beklenmeyen | p95 yanıt |
| --- | --- | --- | --- | --- |
| 500 kullanıcı, 1 koltuk | 1 | 499 | 0 | 345 ms |
| 1000 kullanıcı, 100 koltuk | 100 | 900 | 0 | 677 ms |
