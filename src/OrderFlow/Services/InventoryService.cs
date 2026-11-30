namespace OrderFlow.Services;

/// <summary>Reserves and releases stock for orders.</summary>
public interface IInventoryService
{
    /// <summary>Attempts to reserve every line of <paramref name="order"/>.</summary>
    ReservationResult Reserve(Order order);

    /// <summary>Releases a reservation during compensation. Throws if the warehouse refuses.</summary>
    void Release(Order order, string reservationId, string reason);
}

/// <inheritdoc cref="IInventoryService" />
/// <summary>Creates the service.</summary>
public sealed class InventoryService(ILogger<InventoryService> logger, IJitterSource jitter) : IInventoryService
{
    private static readonly FrozenDictionary<string, StockLevel> Stock = new Dictionary<string, StockLevel>
    {
        ["SKU-KEY-1"] = new(500, 20),
        ["SKU-HUB-2"] = new(120, 5),
        ["SKU-CAB-3"] = new(80, 0),
        ["SKU-LUX-7"] = new(10, 2),
        ["SKU-RARE-9"] = new(3, 0),
        ["SKU-VCH-5"] = new(9_999, 0),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly InventoryLog _log = new(logger);

    /// <inheritdoc />
    public ReservationResult Reserve(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        string warehouse = RouteWarehouse(order);

        _log.StockLookupStarted(order.OrderId, order.Lines.Count, warehouse);

        foreach (OrderLine line in order.Lines)
        {
            StockLevel level = Stock.TryGetValue(line.Sku, out StockLevel known) ? known : new StockLevel(0, 0);

            _log.StockLevelResolved(
                line.Sku,
                warehouse,
                level.OnHand,
                level.Reserved,
                level.Available,
                line.Quantity);

            if (level.Available >= line.Quantity)
            {
                continue;
            }

            return Backorder(order, line, level, warehouse);
        }

        string reservationId = $"RES-{order.OrderId[^4..]}-{order.UnitCount:D3}";
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(30);

        _log.ReservationCreated(reservationId, order.OrderId, order.UnitCount, order.Lines.Count, expiresAt);

        return new ReservationResult(true, reservationId, order.UnitCount, warehouse);
    }

    /// <inheritdoc />
    public void Release(Order order, string reservationId, string reason)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (order.Simulation.CompensationThrows)
        {
            InvalidOperationException failure = new(
                $"Warehouse {RouteWarehouse(order)} rejected the release of reservation {reservationId}: lock held by picking wave PW-88.");

            _log.ReservationReleaseFailed(failure, reservationId, order.OrderId);

            throw failure;
        }

        _log.ReservationReleased(reservationId, order.OrderId, reason, order.UnitCount);
    }

    private ReservationResult Backorder(Order order, OrderLine line, StockLevel level, string warehouse)
    {
        int shortfall = line.Quantity - level.Available;

        _log.InsufficientStock(line.Sku, order.OrderId, line.Quantity, level.Available, shortfall);

        string backorderId = $"BO-{order.OrderId[^4..]}-{line.Sku[^1..]}";
        DateOnly restockOn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(jitter.Next(5, 15));

        _log.BackorderCreated(backorderId, order.OrderId, line.Sku, shortfall, restockOn);

        return new ReservationResult(
            IsReserved: false,
            ReservationId: null,
            UnitsReserved: 0,
            Warehouse: warehouse,
            BackorderId: backorderId,
            ShortSku: line.Sku);
    }

    private string RouteWarehouse(Order order)
    {
        (string warehouse, string region) = order.ShipTo.Country switch
        {
            "LT" or "LV" or "EE" => ("VNO-1", "baltics"),
            "US" or "CA" => ("NJ-3", "north-america"),
            _ => ("AMS-2", "europe-west"),
        };

        _log.WarehouseRoutingDecided(order.OrderId, warehouse, region, jitter.NextDouble(8.5, 940.0));

        return warehouse;
    }

    private readonly record struct StockLevel(int OnHand, int Reserved)
    {
        public int Available => OnHand - Reserved;
    }
}
