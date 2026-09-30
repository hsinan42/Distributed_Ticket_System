using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationService.Domain.Entities
{
    public class BaseEntity
    {
        public Guid Id { get; private set; } = Guid.NewGuid();
        public bool IsDeleted { get; private set; } = false;
        public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? UpdatedAt { get; private set; } = null;

        public void MarkAsDeleted()
        {
            IsDeleted = true;
        }

        public void CreateTimestamp()
        {
            CreatedAt = DateTimeOffset.UtcNow;
        }

        public void UpdateTimestamp()
        {
            UpdatedAt = DateTimeOffset.UtcNow;
        }

    }
}