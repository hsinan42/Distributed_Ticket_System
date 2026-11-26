using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using Ticketing.Shared.Errors;

namespace EventService.Business.Concretes
{
    public sealed class HallManager(IRepository<Hall> halls) : IHallManager
    {
        public async Task<IReadOnlyList<HallDto>> ListAsync(CancellationToken cancellationToken = default)
        {
            var entities = await halls.GetAllAsync(null, cancellationToken);
            return entities.OrderBy(x => x.Name).Select(x => x.ToDto()).ToList();
        }

        public async Task<HallDto> CreateAsync(CreateHallDto dto, CancellationToken cancellationToken = default)
        {
            if (dto.VipRows > dto.Rows)
                throw new BusinessValidationException("VIP sıra sayısı toplam sıra sayısını aşamaz.");

            var name = dto.Name.Trim();
            var existing = await halls.GetAllAsync(x => x.Name == name, cancellationToken);

            if (existing.Count > 0)
                throw new ConflictException("Bu isimde bir salon zaten var.");

            var hall = new Hall(name, dto.Format, dto.Rows, dto.SeatsPerRow, dto.AisleAfter, dto.VipRows);

            await halls.AddAsync(hall, cancellationToken);
            await halls.SaveChangesAsync(cancellationToken);

            return hall.ToDto();
        }
    }
}
