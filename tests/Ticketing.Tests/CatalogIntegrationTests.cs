using EventService.Business.Concretes;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using EventService.Domain.Enums;
using EventService.Infrastructure.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Ticketing.Shared.Errors;

namespace Ticketing.Tests;

[Collection(PostgresCollection.Name)]
public sealed class CatalogIntegrationTests(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Noon =
        new(DateTime.UtcNow.Date.AddDays(3).AddHours(12), TimeSpan.Zero);

    [Fact]
    public async Task A_hall_stays_busy_until_the_movie_ends_and_the_hall_is_cleaned()
    {
        var (movie, hall) = await AddMovieAndHallAsync(movieMinutes: 90);
        await ScheduleAsync(movie, hall, Noon);

        // 90 minutes of film and 15 of turnaround.
        await Assert.ThrowsAsync<ConflictException>(() => ScheduleAsync(movie, hall, Noon.AddMinutes(104)));
        await Assert.ThrowsAsync<ConflictException>(() => ScheduleAsync(movie, hall, Noon.AddMinutes(-104)));
        await ScheduleAsync(movie, hall, Noon.AddMinutes(105));
        await ScheduleAsync(movie, hall, Noon.AddMinutes(-105));
    }

    [Fact]
    public async Task Parallel_requests_schedule_a_slot_only_once()
    {
        var (movie, hall) = await AddMovieAndHallAsync(movieMinutes: 90);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(async () =>
        {
            try
            {
                await ScheduleAsync(movie, hall, Noon);
                return true;
            }
            catch (ConflictException)
            {
                return false;
            }
        }, Token)));

        Assert.Equal(1, results.Count(scheduled => scheduled));
    }

    [Fact]
    public async Task A_showtime_cannot_be_moved_through_the_general_event_update()
    {
        var (movie, hall) = await AddMovieAndHallAsync(movieMinutes: 90);
        var showtimeId = await ScheduleAsync(movie, hall, Noon);

        await using var context = postgres.Events();
        var manager = new EventManager(new EventRepository(context));
        var update = new UpdateEventDto
        {
            Id = showtimeId,
            Name = "Moved",
            Venue = "Elsewhere",
            StartDate = Noon.AddHours(1),
            Status = EventStatus.Published
        };

        await Assert.ThrowsAsync<BusinessValidationException>(() => manager.UpdateEventAsync(update, Token));
    }

    [Fact]
    public async Task A_duplicate_row_is_answered_with_409_instead_of_500()
    {
        var (_, hall) = await AddMovieAndHallAsync(movieMinutes: 90);
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider()
        };
        http.Response.Body = new MemoryStream();

        // What the loser of two parallel "create hall" requests runs into.
        var middleware = new ExceptionHandlingMiddleware(
            async _ =>
            {
                await using var context = postgres.Events();
                context.Halls.Add(new Hall(hall.Name, "2D", 2, 2, [], 0));
                await context.SaveChangesAsync(Token);
            },
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(http);

        Assert.Equal(StatusCodes.Status409Conflict, http.Response.StatusCode);
    }

    private async Task<(Movie Movie, Hall Hall)> AddMovieAndHallAsync(int movieMinutes)
    {
        var movie = new Movie
        {
            Title = "Film",
            Description = "Test",
            Genre = "Test",
            Director = "Test",
            DurationMinutes = movieMinutes,
            AgeRating = "7+",
            PrimaryColor = "#000000",
            SecondaryColor = "#ffffff"
        };
        var hall = new Hall($"Hall {Guid.NewGuid():N}", "2D", 2, 4, [], 0);

        await using var context = postgres.Events();
        context.AddRange(movie, hall);
        await context.SaveChangesAsync(Token);

        return (movie, hall);
    }

    private async Task<Guid> ScheduleAsync(Movie movie, Hall hall, DateTimeOffset startsAt)
    {
        await using var context = postgres.Events();
        var manager = new ShowtimeManager(
            new ShowtimeRepository(context),
            new Repository<Movie>(context),
            new Repository<Hall>(context),
            new EventRepository(context),
            TimeProvider.System);

        return await manager.CreateAsync(new CreateShowtimeDto(movie.Id, hall.Id, startsAt, 100m), Token);
    }
}
