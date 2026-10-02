using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ReservationService.Business.Abstractions;

namespace ReservationService.Business.Concretes
{
    public class ReservationExpirationManager : IReservationExpirationManager
    {

        private readonly IReservationRepository _reservationRepository;
        private readonly TimeProvider _timeProvider;

        public ReservationExpirationManager(IReservationRepository reservationRepository, TimeProvider timeProvider)
        {
            _reservationRepository = reservationRepository;
            _timeProvider = timeProvider;
        }

        public Task<int> ExpireDueAsync(int batchSize, CancellationToken cancellationToken = default)
        {
            return _reservationRepository.ExpireDueAsync(
                _timeProvider.GetUtcNow(),
                batchSize,
                cancellationToken
            );
        }
    }
}