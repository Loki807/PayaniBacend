using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>
/// The seat map of a vehicle: a grid of cells, each a bookable seat or a driver, door or aisle cell.
/// Layouts without an owner are templates every owner can use.
/// </summary>
public sealed class SeatLayout : AggregateRoot
{
    private readonly List<LayoutSeat> _seats = [];

    private SeatLayout()
    {
        Name = string.Empty;
    }

    public SeatLayout(Guid id, string name, VehicleType vehicleType, int rows, int columns, int decks = 1, Guid? ownerId = null)
        : base(id)
    {
        if (rows is < 1 or > 20 || columns is < 1 or > 6 || decks is < 1 or > 2)
        {
            throw new DomainException("layout.size", "A layout has 1-20 rows, 1-6 columns and 1-2 decks.");
        }

        Name = name.Trim();
        VehicleType = vehicleType;
        Rows = rows;
        Columns = columns;
        Decks = decks;
        OwnerId = ownerId;
    }

    public string Name { get; private set; }

    public VehicleType VehicleType { get; private set; }

    /// <summary>Null for a shared template; otherwise the owner who made it.</summary>
    public Guid? OwnerId { get; private set; }

    public int Rows { get; private set; }

    public int Columns { get; private set; }

    public int Decks { get; private set; }

    /// <summary>Number of bookable seats.</summary>
    public int SeatCount { get; private set; }

    public IReadOnlyCollection<LayoutSeat> Seats => _seats.AsReadOnly();

    public LayoutSeat AddCell(string label, int row, int column, SeatType type, int deck = 1, bool isWindow = false, bool ladiesOnly = false)
    {
        if (row < 1 || row > Rows || column < 1 || column > Columns || deck < 1 || deck > Decks)
        {
            throw new DomainException("layout.cell_outside", $"Cell {label} is outside the layout.");
        }

        if (_seats.Any(seat => seat.Deck == deck && seat.Row == row && seat.Column == column))
        {
            throw new DomainException("layout.cell_taken", $"Row {row}, column {column} is already used.");
        }

        var isBookable = type is SeatType.Standard or SeatType.Sleeper;
        if (isBookable && _seats.Any(seat => seat.IsBookable && string.Equals(seat.SeatNumber, label, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException("layout.duplicate_seat", $"Seat {label} appears twice.");
        }

        var cell = new LayoutSeat(Id, label.Trim().ToUpperInvariant(), deck, row, column, type, isWindow, isBookable, ladiesOnly);
        _seats.Add(cell);
        SeatCount = _seats.Count(seat => seat.IsBookable);
        return cell;
    }
}

/// <summary>One cell of a seat layout.</summary>
public sealed class LayoutSeat
{
    private LayoutSeat()
    {
        SeatNumber = string.Empty;
    }

    internal LayoutSeat(Guid layoutId, string seatNumber, int deck, int row, int column, SeatType type, bool isWindow, bool isBookable, bool ladiesOnly)
    {
        LayoutId = layoutId;
        SeatNumber = seatNumber;
        Deck = deck;
        Row = row;
        Column = column;
        SeatType = type;
        IsWindow = isWindow;
        IsBookable = isBookable;
        LadiesOnly = ladiesOnly;
    }

    public Guid LayoutId { get; private set; }

    /// <summary>Label on the seat, for example "1A" or "D" for the driver.</summary>
    public string SeatNumber { get; private set; }

    public int Deck { get; private set; }

    public int Row { get; private set; }

    public int Column { get; private set; }

    public SeatType SeatType { get; private set; }

    public bool IsWindow { get; private set; }

    public bool IsBookable { get; private set; }

    public bool LadiesOnly { get; private set; }
}
