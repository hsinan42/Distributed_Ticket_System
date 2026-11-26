# Mimari yapılacaklar

## Tek bir API yanıt biçimine geç

**Durum:** Planlandı.

EventService yanıtları `{ isSuccess, message, data }` zarfıyla döner; diğer servisler veriyi doğrudan döner ve hataları dört serviste de `ProblemDetails` anlatır. Arayüz iki biçimi de `Frontend/src/api/client.ts` içinde ayırt ediyor. Zarf kaldırılırsa istemci, `scripts/test_reservations.py` ve `scripts/load/seat-race.js` birlikte güncellenmeli.

## Genel etkinlik uçlarını seans modeliyle birleştir

**Durum:** Karar bekliyor.

`/api/events` (salonsuz, `Seat-1` numaralı genel etkinlikler; `create`, `update`, `delete/{id}` yolları) ile `/api/showtimes` aynı `Event` tablosunu iki ayrı yoldan yönetiyor. Arayüz yalnızca seansları kullanıyor; genel uçları uçtan uca test botu ve yük testi kullanıyor. Genel etkinlikler gerekmiyorsa testler seans uçlarına taşınıp eski uçlar kaldırılabilir. Seanslar genel güncelleme ucundan değiştirilemez.

## Uzun süren ödeme çağrısını transaction dışına al

**Durum:** Gerçek ödeme sağlayıcısı eklenirken.

`ReservationLockedHandler`, sağlayıcıyı çağırırken veritabanı transaction'ını açık tutuyor. Simülasyonda sorun değil; gerçek sağlayıcıda önce "ödeme başlatıldı" kaydı yazılmalı, çağrı transaction dışında ve sağlayıcının idempotency anahtarıyla yapılmalı.

## Tamamlananlar

- **Katman bağımlılıkları otomatik denetleniyor.** [`ArchitectureTests`](../tests/Ticketing.Tests/ArchitectureTests.cs) kaynak dosyaları okur ve CI'da çalışır:
  - `Domain`, diğer katmanlara, EF Core'a veya ASP.NET Core'a bağımlı olamaz.
  - `Business`, `Infrastructure` veya `Api` tiplerine bağımlı olamaz.
  - `Infrastructure`, `Business` içindeki iş akışı sınıflarına (`Concretes`, `Services`, `Sagas`) ve `Api` katmanına bağımlı olamaz.
  - `Api`, depolamaya doğrudan erişemez.
  - Servisler kodu yalnızca `backend/Shared` üzerinden paylaşır.
