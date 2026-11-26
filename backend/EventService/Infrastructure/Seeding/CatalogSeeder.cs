using EventService.Business.Abstractions;
using EventService.Domain.Entities;
using EventService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventService.Infrastructure.Seeding
{
    /// <summary>
    /// Fills an empty catalog with demo movies and halls, then keeps a rolling week of
    /// showtimes available so the demo never runs out of sessions. Enabled by Seed:Enabled.
    /// </summary>
    public sealed class CatalogSeeder(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        TimeProvider timeProvider,
        ILogger<CatalogSeeder> logger) : BackgroundService
    {
        private const int DaysAhead = 7;

        private static readonly TimeSpan[] DailySlots =
        [
            new(11, 0, 0), new(14, 15, 0), new(17, 30, 0), new(20, 45, 0), new(23, 45, 0)
        ];

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!configuration.GetValue<bool>("Seed:Enabled"))
                return;

            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));

            try
            {
                do
                {
                    try
                    {
                        await SeedAsync(stoppingToken);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        logger.LogError(exception, "Catalog seeding failed; retrying later.");
                    }
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal host shutdown.
            }
        }

        private async Task SeedAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<EventDbContext>();
            var showtimes = scope.ServiceProvider.GetRequiredService<IShowtimeRepository>();

            if (!await context.Movies.AnyAsync(cancellationToken))
            {
                context.Movies.AddRange(DemoMovies());
                await context.SaveChangesAsync(cancellationToken);
            }

            if (!await context.Halls.AnyAsync(cancellationToken))
            {
                context.Halls.AddRange(DemoHalls());
                await context.SaveChangesAsync(cancellationToken);
            }

            var movies = await context.Movies.Where(x => !x.IsDeleted)
                .OrderBy(x => x.Title).ToListAsync(cancellationToken);
            var halls = await context.Halls.Where(x => !x.IsDeleted)
                .OrderBy(x => x.Name).ToListAsync(cancellationToken);

            if (movies.Count == 0 || halls.Count == 0)
                return;

            var offset = TimeSpan.FromHours(configuration.GetValue("Seed:UtcOffsetHours", 3));
            var now = timeProvider.GetUtcNow();
            var today = now.ToOffset(offset).Date;
            var created = 0;

            for (var day = 0; day < DaysAhead; day++)
            {
                var date = today.AddDays(day);
                var dayStart = new DateTimeOffset(date, offset).ToUniversalTime();

                for (var hallIndex = 0; hallIndex < halls.Count; hallIndex++)
                {
                    var hall = halls[hallIndex];

                    if (await showtimes.HallHasShowtimeBetweenAsync(
                            hall.Id, dayStart, dayStart.AddDays(1), cancellationToken))
                        continue;

                    var lastEnd = DateTimeOffset.MinValue;

                    for (var slot = 0; slot < DailySlots.Length; slot++)
                    {
                        // Rotate the programme so every movie shows at different hours.
                        var movie = movies[(date.DayOfYear + hallIndex * 2 + slot) % movies.Count];
                        var startsAt = new DateTimeOffset(date + DailySlots[slot], offset).ToUniversalTime();

                        if (startsAt <= now || startsAt < lastEnd)
                            continue;

                        var basePrice = hall.Format switch
                        {
                            "IMAX" => 280m,
                            "Gold Class" => 420m,
                            _ => 190m
                        };

                        context.Events.Add(Event.CreateShowtime(movie, hall, startsAt, basePrice));
                        lastEnd = Event.HallFreeAt(startsAt, movie.DurationMinutes);
                        created++;
                    }

                    await context.SaveChangesAsync(cancellationToken);
                    context.ChangeTracker.Clear();
                }
            }

            if (created > 0)
                logger.LogInformation("Seeded {ShowtimeCount} showtimes.", created);
        }

        private static IEnumerable<Hall> DemoHalls() =>
        [
            new("Salon 1", "2D", 8, 14, [3, 11], 2),
            new("Salon 2", "IMAX", 10, 18, [4, 14], 2),
            new("Salon 3", "Gold Class", 5, 8, [4], 5)
        ];

        private static IEnumerable<Movie> DemoMovies() =>
        [
            Create("Yörüngedeki Sessizlik", "Bilim Kurgu", "Deniz Aksoy", 138, 2026, "13+",
                "#1b2a6b", "#41d1ff",
                "Terk edilmiş bir uzay istasyonundan gelen tek bir sinyal, yedi yıldır kayıp olan " +
                "mürettebatın izini sürmek için gönderilen mühendisi kendi geçmişiyle yüzleştirir."),
            Create("Son Perde", "Dram", "Elif Karaca", 112, 2026, "7+",
                "#5a0f1e", "#ff8a5b",
                "Kapanacak olan mahalle sinemasının yaşlı makinisti, son gösterim için elli yıl " +
                "önce yarım kalmış bir filmi tamamlamaya çalışır."),
            Create("Gece Vardiyası", "Gerilim", "Mert Güneş", 104, 2025, "16+",
                "#0b0b12", "#8b5cf6",
                "Bir hastanenin gece güvenliği, kameralarda yalnızca kendisinin gördüğü bir " +
                "ziyaretçinin her gece bir kat daha yaklaştığını fark eder."),
            Create("Rüzgârın Çocukları", "Animasyon", "Selin Ertan", 96, 2026, "Genel",
                "#0f766e", "#fde047",
                "Uçurtma ustası dedesinin haritasını bulan Ada, şehrin kaybolan rüzgârını geri " +
                "getirmek için konuşan bir martıyla yola çıkar."),
            Create("Kayıp Rota", "Macera", "Baran Tekin", 127, 2026, "13+",
                "#7c2d12", "#facc15",
                "Bir harita restoratörü, onarttığı on altıncı yüzyıl portolanında gizlenmiş rotayı " +
                "peşindeki koleksiyoncudan önce çözmek zorundadır."),
            Create("Yarım Kalan Şarkı", "Romantik", "Zeynep Oral", 108, 2025, "7+",
                "#831843", "#f9a8d4",
                "Aynı sokakta yıllardır birbirinden habersiz beste yapan iki müzisyen, bir " +
                "apartman boşluğunda birbirlerinin eksik dizelerini tamamlamaya başlar.")
        ];

        private static Movie Create(
            string title, string genre, string director, int minutes, int year, string rating,
            string primary, string secondary, string description) => new()
        {
            Title = title,
            Genre = genre,
            Director = director,
            DurationMinutes = minutes,
            ReleaseYear = year,
            AgeRating = rating,
            PrimaryColor = primary,
            SecondaryColor = secondary,
            Description = description
        };
    }
}
