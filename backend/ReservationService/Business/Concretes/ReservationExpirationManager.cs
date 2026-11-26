using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using Ticketing.Shared.Messaging;

namespace ReservationService.Business.Concretes
{
    public class ReservationExpirationManager : IReservationExpirationManager
    {
        private readonly IReservationRepository _reservationRepository;
        private readonly IOutbox _outbox;
        private readonly ISeatNotifier _seatNotifier;
        private readonly TimeProvider _timeProvider;

        public ReservationExpirationManager(
            IReservationRepository reservationRepository,
            IOutbox outbox,
            ISeatNotifier seatNotifier,
            TimeProvider timeProvider)
        {
            _reservationRepository = reservationRepository;
            _outbox = outbox;
            _seatNotifier = seatNotifier;
            _timeProvider = timeProvider;
        }

        public async Task<int> ExpireDueAsync(int batchSize, CancellationToken cancellationToken = default)
        {
            var expired = await _reservationRepository.ExpireDueAsync(
                _timeProvider.GetUtcNow(),
                batchSize,
                reservations =>
                {
                    // A payment that never finished must not leave its order pending forever.
                    foreach (var hold in reservations.Where(x => x.OrderId is not null).GroupBy(x => x.OrderId))
                    {
                        _outbox.Add(new ReservationRejected(
                            hold.Key!.Value,
                            hold.First().HoldId,
                            "Ödeme süresi doldu."));
                    }
                },
                cancellationToken);

            foreach (var seats in expired.GroupBy(x => x.EventId))
            {
                await _seatNotifier.NotifyAsync(
                    seats.Key,
                    seats.Select(x => new SeatStateDto(x.TicketId, SeatStates.Available)).ToList(),
                    cancellationToken);
            }

            return expired.Count;
        }
    }
}
