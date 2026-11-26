using System.Net;
using System.Text.Json;
using OrderService.Business.Abstractions;
using OrderService.Business.DTOs;
using Ticketing.Shared.Errors;

namespace OrderService.Infrastructure.ExternalServices;

internal static class ServiceCall
{
    /// <summary>Turns network problems, timeouts and unreadable answers into one 503 error.</summary>
    public static async Task<T> ExecuteAsync<T>(
        string service,
        Func<Task<T>> call,
        CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new ExternalServiceUnavailableException($"{service} servisine ulaşılamıyor.", exception);
        }
    }
}

public sealed class ReservationHttpClient(HttpClient httpClient) : IReservationClient
{
    public Task<HoldSnapshot?> GetHoldAsync(Guid holdId, CancellationToken cancellationToken = default)
        => ServiceCall.ExecuteAsync("ReservationService", async () =>
        {
            using var response = await httpClient.GetAsync($"internal/holds/{holdId}", cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<HoldSnapshot>(cancellationToken)
                ?? throw new JsonException("Empty hold response.");
        }, cancellationToken);
}

public sealed class CatalogHttpClient(HttpClient httpClient) : ICatalogClient
{
    public Task<IReadOnlyList<TicketSnapshot>> GetTicketsAsync(
        IReadOnlyCollection<Guid> ticketIds,
        CancellationToken cancellationToken = default)
        => ServiceCall.ExecuteAsync<IReadOnlyList<TicketSnapshot>>("EventService", async () =>
        {
            using var response = await httpClient.PostAsJsonAsync(
                "internal/tickets/lookup", new { ticketIds }, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new NotFoundException("Koltuk veya etkinlik bulunamadı.");

            response.EnsureSuccessStatusCode();

            var tickets = await response.Content.ReadFromJsonAsync<List<TicketSnapshot>>(cancellationToken);

            if (tickets is null || tickets.Count != ticketIds.Count)
                throw new JsonException("Incomplete ticket response.");

            return tickets;
        }, cancellationToken);
}
