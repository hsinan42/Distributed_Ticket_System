using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using ReservationService.Business.Exceptions;
using ReservationService.Domain.Entities;

namespace ReservationService.Business.Concretes
{
    public sealed class ReservationManager : IReservationManager
    {
        private readonly IEventCatalogClient _eventCatalogClient;
        private readonly IReservationRepository _reservationRepository;

        public ReservationManager(IEventCatalogClient eventCatalogClient, IReservationRepository reservationRepository)
        {
            _eventCatalogClient = eventCatalogClient;
            _reservationRepository = reservationRepository;
        }

        public async Task<ReservationResult> CreateAsync(Guid ticketId, Guid userId, CancellationToken cancellationToken = default)
        {
            if (ticketId == Guid.Empty || userId == Guid.Empty)
                throw new BusinessValidationException(
                    "TicketId and User Id cannot be empty.");

            var ticket = await _eventCatalogClient.GetTicketAsync(
                ticketId, cancellationToken);

            if (!ticket.CanReserve)
                throw new BusinessValidationException(
                    "Event is not available for reservation.");

            var reservation = new Reservation(
                ticket.TicketId,
                ticket.EventId,
                userId,
                DateTimeOffset.UtcNow.AddMinutes(10));

            if (!await _reservationRepository.TryCreateAsync(
                    reservation, cancellationToken))
            {
                throw new ConflictException(
                    "Ticket is already reserved by another user.");
            }

            return new ReservationResult(
                reservation.Id,
                reservation.TicketId,
                reservation.UserId,
                reservation.ExpiresAt,
                reservation.Status.ToString());
    
        }
    }
}