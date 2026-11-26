using System.Net;
using System.Text.Json;
using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using Ticketing.Shared.Errors;

namespace ReservationService.Infrastructure.ExternalServices
{
    public sealed class EventCatalogHttpClient(HttpClient httpClient) : IEventCatalogClient
    {
        public async Task<IReadOnlyList<TicketSnapshot>> GetTicketsAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await httpClient.PostAsJsonAsync(
                    "internal/tickets/lookup", new { ticketIds }, cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                    throw new NotFoundException("Koltuk veya etkinlik bulunamadı.");

                if (!response.IsSuccessStatusCode)
                    throw new ExternalServiceUnavailableException(
                        "Katalog servisi isteği yanıtlayamadı.");

                var tickets = await response.Content
                    .ReadFromJsonAsync<List<TicketSnapshot>>(
                        cancellationToken: cancellationToken);

                // Never trust a response that does not answer exactly what was asked.
                if (tickets is null
                    || tickets.Count != ticketIds.Count
                    || tickets.Any(x => !ticketIds.Contains(x.TicketId) || x.EventId == Guid.Empty))
                {
                    throw new ExternalServiceUnavailableException(
                        "Katalog servisi geçersiz bir yanıt döndürdü.");
                }

                return tickets;
            }
            catch (Exception exception) when (
                exception is HttpRequestException or JsonException
                || (exception is OperationCanceledException
                    && !cancellationToken.IsCancellationRequested))
            {
                throw new ExternalServiceUnavailableException(
                    "Katalog servisine ulaşılamıyor.", exception);
            }
        }
    }
}
