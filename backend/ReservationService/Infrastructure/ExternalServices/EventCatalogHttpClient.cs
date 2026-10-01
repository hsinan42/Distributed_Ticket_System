using System.Net;
using System.Text.Json;
using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using ReservationService.Business.Exceptions;

namespace ReservationService.Infrastructure.ExternalServices
{
    public sealed class EventCatalogHttpClient(HttpClient httpClient) : IEventCatalogClient
    {
        public async Task<TicketSnapshot> GetTicketAsync(
            Guid ticketId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await httpClient.GetAsync(
                    $"internal/tickets/{ticketId}", cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                    throw new NotFoundException(
                        "Ticket or event not found.");

                if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                    throw new BusinessValidationException(
                        "Event is not available for reservation.");

                if (!response.IsSuccessStatusCode)
                    throw new ExternalServiceUnavailableException(
                        "EventService request failed.");

                var ticket = await response.Content
                    .ReadFromJsonAsync<TicketSnapshot>(
                        cancellationToken: cancellationToken);

                if (ticket is null
                    || ticket.TicketId != ticketId
                    || ticket.EventId == Guid.Empty)
                {
                    throw new ExternalServiceUnavailableException(
                        "EventService returned an invalid response.");
                }

                return ticket;
            }
            catch (Exception exception) when (
                exception is HttpRequestException or JsonException
                || (exception is OperationCanceledException
                    && !cancellationToken.IsCancellationRequested))
            {
                throw new ExternalServiceUnavailableException(
                    "EventService is not available.", exception);
            }
        }
    }
}
