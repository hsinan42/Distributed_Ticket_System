using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Business.Configurations;
using ReservationService.Business.DTOs;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using Ticketing.Shared.Errors;

namespace ReservationService.Business.Concretes
{
    public sealed class ReservationManager : IReservationManager
    {
        private const string SeatTakenMessage = "Seçilen koltuklardan en az biri başkası tarafından tutuluyor.";

        private readonly IEventCatalogClient _eventCatalogClient;
        private readonly IReservationRepository _reservationRepository;
        private readonly ISeatGate _seatGate;
        private readonly ISeatNotifier _seatNotifier;
        private readonly TimeProvider _timeProvider;
        private readonly ReservationOptions _options;

        public ReservationManager(
            IEventCatalogClient eventCatalogClient,
            IReservationRepository reservationRepository,
            ISeatGate seatGate,
            ISeatNotifier seatNotifier,
            TimeProvider timeProvider,
            IOptions<ReservationOptions> options)
        {
            _eventCatalogClient = eventCatalogClient;
            _reservationRepository = reservationRepository;
            _seatGate = seatGate;
            _seatNotifier = seatNotifier;
            _timeProvider = timeProvider;
            _options = options.Value;
        }

        public async Task<HoldDto> CreateHoldAsync(
            IReadOnlyCollection<Guid> ticketIds,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (userId == Guid.Empty || ticketIds.Count == 0 || ticketIds.Contains(Guid.Empty))
                throw new BusinessValidationException("Koltuk ve kullanıcı kimlikleri boş olamaz.");

            var requested = ticketIds.Distinct().ToArray();

            if (requested.Length > _options.MaxSeatsPerHold)
                throw new BusinessValidationException(
                    $"Tek seferde en fazla {_options.MaxSeatsPerHold} koltuk seçilebilir.");

            var tickets = await _eventCatalogClient.GetTicketsAsync(requested, cancellationToken);

            if (tickets.Select(x => x.EventId).Distinct().Count() != 1)
                throw new BusinessValidationException("Koltukların hepsi aynı seansa ait olmalı.");

            if (tickets.Any(x => !x.CanReserve))
                throw new BusinessValidationException("Bu seans rezervasyona açık değil.");

            await using var gate = await _seatGate.TryEnterAsync(requested, cancellationToken)
                ?? throw new ConflictException(SeatTakenMessage);

            var now = _timeProvider.GetUtcNow();
            var holdId = Guid.NewGuid();
            var eventId = tickets[0].EventId;
            var reservations = requested
                .Select(ticketId => new Reservation(
                    ticketId, eventId, userId, holdId, now.AddSeconds(_options.LifetimeSeconds)))
                .ToList();

            var result = await _reservationRepository.TryCreateHoldAsync(
                reservations, now, cancellationToken);

            if (result.Outcome == CreateHoldOutcome.UserAlreadyHolds)
            {
                var conflict = new ConflictException(
                    "Bu seans için zaten bekleyen bir koltuk seçiminiz var.");
                conflict.Extensions["holdId"] = result.ExistingHoldId;
                throw conflict;
            }

            if (result.Outcome == CreateHoldOutcome.SeatsTaken)
                throw new ConflictException(SeatTakenMessage);

            await _seatNotifier.NotifyAsync(
                eventId, ToStates(reservations, SeatStates.Held), cancellationToken);

            return HoldDto.From(reservations, now);
        }

        public async Task<HoldDto> GetHoldAsync(
            Guid holdId,
            Guid? userId,
            CancellationToken cancellationToken = default)
        {
            var reservations = await _reservationRepository.GetHoldAsync(holdId, cancellationToken);

            if (reservations.Count == 0 || (userId is not null && reservations[0].UserId != userId))
                throw HoldNotFound();

            return HoldDto.From(reservations, _timeProvider.GetUtcNow());
        }

        public async Task<HoldDto?> GetActiveHoldAsync(
            Guid userId,
            Guid eventId,
            CancellationToken cancellationToken = default)
        {
            var now = _timeProvider.GetUtcNow();
            var reservations = await _reservationRepository.GetActiveHoldAsync(
                userId, eventId, now, cancellationToken);

            return reservations.Count == 0 ? null : HoldDto.From(reservations, now);
        }

        public async Task CancelHoldAsync(
            Guid holdId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var result = await _reservationRepository.CancelHoldAsync(holdId, userId, cancellationToken);

            if (result.Outcome == CancelHoldOutcome.NotFound)
                throw HoldNotFound();

            if (result.Outcome == CancelHoldOutcome.NotCancellable)
                throw new ConflictException("Ödemesi başlamış veya sona ermiş seçim iptal edilemez.");

            await _seatNotifier.NotifyAsync(
                result.Released[0].EventId,
                ToStates(result.Released, SeatStates.Available),
                cancellationToken);
        }

        public async Task<IReadOnlyList<SeatStateDto>> ListSeatStatesAsync(
            Guid eventId,
            CancellationToken cancellationToken = default)
        {
            var taken = await _reservationRepository.ListTakenAsync(eventId, cancellationToken);

            return taken
                .Select(x => new SeatStateDto(
                    x.TicketId,
                    x.Status == ReservationStatus.Confirmed ? SeatStates.Sold : SeatStates.Held))
                .ToList();
        }

        private static NotFoundException HoldNotFound() => new("Koltuk seçimi bulunamadı.");

        private static List<SeatStateDto> ToStates(IEnumerable<Reservation> reservations, string status)
            => reservations.Select(x => new SeatStateDto(x.TicketId, status)).ToList();
    }
}
