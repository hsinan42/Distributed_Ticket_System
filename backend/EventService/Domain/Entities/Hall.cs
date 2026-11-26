using EventService.Domain.Enums;
using EventService.Domain.ValueObjects;

namespace EventService.Domain.Entities
{
    /// <summary>
    /// A cinema hall. Seats sit on a grid (row index, column), so both the 2D seat map and a
    /// later 3D view can place them from the same data.
    /// </summary>
    public class Hall : BaseEntity
    {
        public const int MaxRows = 26;
        public const int MaxSeatsPerRow = 40;

        public string Name { get; private set; } = null!;
        public string Format { get; private set; } = null!;
        public int Rows { get; private set; }
        public int SeatsPerRow { get; private set; }

        /// <summary>A walkway follows each of these seat numbers.</summary>
        public int[] AisleAfter { get; private set; } = [];

        /// <summary>Number of rows at the back that are sold as VIP.</summary>
        public int VipRows { get; private set; }

        private Hall() { }

        public Hall(string name, string format, int rows, int seatsPerRow, int[] aisleAfter, int vipRows)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentException.ThrowIfNullOrWhiteSpace(format);
            ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, MaxRows);
            ArgumentOutOfRangeException.ThrowIfLessThan(seatsPerRow, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(seatsPerRow, MaxSeatsPerRow);
            ArgumentOutOfRangeException.ThrowIfNegative(vipRows);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(vipRows, rows);

            Name = name.Trim();
            Format = format.Trim();
            Rows = rows;
            SeatsPerRow = seatsPerRow;
            VipRows = vipRows;
            AisleAfter = aisleAfter
                .Where(x => x >= 1 && x < seatsPerRow)
                .Distinct()
                .Order()
                .ToArray();
        }

        public int Capacity => Rows * SeatsPerRow;

        /// <summary>Row 0 is the front row, closest to the screen.</summary>
        public IEnumerable<SeatPosition> GenerateSeats()
        {
            for (var rowIndex = 0; rowIndex < Rows; rowIndex++)
            {
                var label = ((char)('A' + rowIndex)).ToString();

                for (var number = 1; number <= SeatsPerRow; number++)
                {
                    var column = number - 1 + AisleAfter.Count(aisle => aisle < number);

                    var type = rowIndex >= Rows - VipRows
                        ? SeatType.Vip
                        : rowIndex == 0 && (number <= 2 || number > SeatsPerRow - 2)
                            ? SeatType.Accessible
                            : SeatType.Standard;

                    yield return new SeatPosition(label, rowIndex, number, column, type);
                }
            }
        }
    }
}
