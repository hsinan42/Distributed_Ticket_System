using EventService.Domain.Enums;

namespace EventService.Domain.ValueObjects
{
    public sealed record SeatPosition(
        string Row,
        int RowIndex,
        int Number,
        int Column,
        SeatType Type)
    {
        public string Label => $"{Row}-{Number}";
    }
}
