namespace OrderFlow.Diagnostics;

/// <summary>
/// Inventory and reservation logs.
/// </summary>
/// <remarks>
/// Demonstrates the .NET 9+ shape where the generated methods read the logger from an
/// <see cref="ILogger"/> primary constructor parameter rather than from a field.
/// </remarks>
public sealed partial class InventoryLog(ILogger logger)
{
    [LoggerMessage(
        EventId = LogEvents.Inventory.StockLookupStarted,
        EventName = nameof(StockLookupStarted),
        Level = LogLevel.Debug,
        Message = "Stock lookup started for order {OrderId} across {SkuCount} skus in warehouse {Warehouse}")]
    public partial void StockLookupStarted(string orderId, int skuCount, string warehouse);

    [LoggerMessage(
        EventId = LogEvents.Inventory.StockLevelResolved,
        EventName = nameof(StockLevelResolved),
        Level = LogLevel.Trace,
        Message = "Sku {Sku} in {Warehouse}: onHand={OnHand}, reserved={Reserved}, available={Available}, requested={Requested}")]
    public partial void StockLevelResolved(
        string sku,
        string warehouse,
        int onHand,
        int reserved,
        int available,
        int requested);

    [LoggerMessage(
        EventId = LogEvents.Inventory.WarehouseRoutingDecided,
        EventName = nameof(WarehouseRoutingDecided),
        Level = LogLevel.Debug,
        Message = "Routing order {OrderId} to warehouse {Warehouse} (region {Region}, distance {DistanceKm:F1} km)")]
    public partial void WarehouseRoutingDecided(string orderId, string warehouse, string region, double distanceKm);

    [LoggerMessage(
        EventId = LogEvents.Inventory.ReservationCreated,
        EventName = nameof(ReservationCreated),
        Level = LogLevel.Information,
        Message = "Reservation {ReservationId} created for order {OrderId}: {UnitCount} units across {SkuCount} skus, expires {ExpiresAt:O}")]
    public partial void ReservationCreated(
        string reservationId,
        string orderId,
        int unitCount,
        int skuCount,
        DateTimeOffset expiresAt);

    [LoggerMessage(
        EventId = LogEvents.Inventory.InsufficientStock,
        EventName = nameof(InsufficientStock),
        Level = LogLevel.Warning,
        Message = "Insufficient stock for sku {Sku} on order {OrderId}: requested {Requested}, available {Available}, short {Shortfall}")]
    public partial void InsufficientStock(string sku, string orderId, int requested, int available, int shortfall);

    [LoggerMessage(
        EventId = LogEvents.Inventory.BackorderCreated,
        EventName = nameof(BackorderCreated),
        Level = LogLevel.Information,
        Message = "Backorder {BackorderId} created for order {OrderId}: sku {Sku} x{Quantity}, expected restock {RestockOn:yyyy-MM-dd}")]
    public partial void BackorderCreated(
        string backorderId,
        string orderId,
        string sku,
        int quantity,
        DateOnly restockOn);

    [LoggerMessage(
        EventId = LogEvents.Inventory.ReservationReleased,
        EventName = nameof(ReservationReleased),
        Level = LogLevel.Information,
        Message = "Reservation {ReservationId} released for order {OrderId} (reason {Reason}, {UnitCount} units returned to stock)")]
    public partial void ReservationReleased(string reservationId, string orderId, string reason, int unitCount);

    [LoggerMessage(
        EventId = LogEvents.Inventory.ReservationReleaseFailed,
        EventName = nameof(ReservationReleaseFailed),
        Level = LogLevel.Error,
        Message = "Failed to release reservation {ReservationId} for order {OrderId}; stock may be stranded")]
    public partial void ReservationReleaseFailed(Exception exception, string reservationId, string orderId);
}
