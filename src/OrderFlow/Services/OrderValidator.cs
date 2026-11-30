namespace OrderFlow.Services;

/// <summary>Validates incoming orders before they enter fulfilment.</summary>
public interface IOrderValidator
{
    /// <summary>Runs every intake rule against <paramref name="order"/>.</summary>
    OrderFlow.Models.ValidationResult Validate(Order order);
}

/// <inheritdoc cref="IOrderValidator" />
/// <summary>Creates the validator.</summary>
public sealed class OrderValidator(ILogger<OrderValidator> logger, IOptions<OrderFlowOptions> options) : IOrderValidator
{
    private const string RuleSet = "intake-v3";

    private const int RuleCount = 6;

    private readonly IntakeLog _log = new(logger);

    private readonly OrderFlowOptions _options = options.Value;

    /// <inheritdoc />
    public OrderFlow.Models.ValidationResult Validate(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        long started = Stopwatch.GetTimestamp();

        _log.OrderReceived(
            order.OrderId,
            order.CustomerId,
            order.Lines.Count,
            order.Total,
            order.Currency,
            order.Payment.ToString());

        _log.ValidationStarted(order.OrderId, RuleSet, RuleCount);

        List<ValidationIssue> issues =
        [
            .. CheckLinesPresent(order),
            .. CheckQuantities(order),
            .. CheckPrices(order),
            .. CheckEmail(order),
            .. CheckCurrency(order),
            .. CheckAddress(order),
        ];

        foreach (ValidationIssue issue in issues)
        {
            _log.ValidationIssueFound(issue.Code, order.OrderId, issue.Field, issue.Detail);
        }

        OrderFlow.Models.ValidationResult result = new(issues, RuleCount);

        if (result.IsValid)
        {
            _log.ValidationSucceeded(order.OrderId);
            FlagHighValue(order);
        }
        else
        {
            _log.OrderRejected(order.OrderId, issues.Count, result.Codes);
        }

        _log.ValidationCompleted(
            order.OrderId,
            elapsedMs: Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            RuleCount,
            issues.Count);

        return result;
    }

    private void FlagHighValue(Order order)
    {
        if (order.Total <= _options.HighValueThreshold)
        {
            return;
        }

        // Same event id, caller-chosen severity: double the threshold escalates to Error.
        LogLevel level = order.Total > _options.HighValueThreshold * 2
            ? LogLevel.Error
            : LogLevel.Warning;

        _log.HighValueOrderFlagged(
            level,
            order.OrderId,
            order.Total,
            order.Currency,
            _options.HighValueThreshold);
    }

    private IEnumerable<ValidationIssue> CheckLinesPresent(Order order)
    {
        bool ok = order.Lines.Count > 0;
        Verdict("lines-present", "Lines", order, ok);

        if (!ok)
        {
            yield return new ValidationIssue("lines-present", "Lines", "ORD_EMPTY", "Order has no lines.");
        }
    }

    private IEnumerable<ValidationIssue> CheckQuantities(Order order)
    {
        foreach (OrderLine line in order.Lines)
        {
            bool ok = line.Quantity > 0;
            Verdict("quantity-positive", $"Lines[{line.Sku}].Quantity", order, ok);

            if (!ok)
            {
                yield return new ValidationIssue(
                    "quantity-positive",
                    $"Lines[{line.Sku}].Quantity",
                    "QTY_INVALID",
                    $"Quantity {line.Quantity} must be greater than zero.");
            }
        }
    }

    private IEnumerable<ValidationIssue> CheckPrices(Order order)
    {
        foreach (OrderLine line in order.Lines)
        {
            bool ok = line.UnitPrice > 0m;
            Verdict("price-positive", $"Lines[{line.Sku}].UnitPrice", order, ok);

            if (!ok)
            {
                yield return new ValidationIssue(
                    "price-positive",
                    $"Lines[{line.Sku}].UnitPrice",
                    "PRICE_INVALID",
                    $"Unit price {line.UnitPrice} must be greater than zero.");
            }
        }
    }

    private IEnumerable<ValidationIssue> CheckEmail(Order order)
    {
        bool ok = order.CustomerEmail.Contains('@', StringComparison.Ordinal)
            && order.CustomerEmail.Length > 4;

        Verdict("email-shape", "CustomerEmail", order, ok);

        if (!ok)
        {
            yield return new ValidationIssue(
                "email-shape",
                "CustomerEmail",
                "EMAIL_INVALID",
                "Customer email is missing or malformed.");
        }
    }

    private IEnumerable<ValidationIssue> CheckCurrency(Order order)
    {
        bool ok = order.Currency.Length == 3;
        Verdict("currency-iso", "Currency", order, ok);

        if (!ok)
        {
            yield return new ValidationIssue(
                "currency-iso",
                "Currency",
                "CURRENCY_INVALID",
                $"Currency '{order.Currency}' is not a 3-letter ISO code.");
        }
    }

    private IEnumerable<ValidationIssue> CheckAddress(Order order)
    {
        bool ok = !string.IsNullOrWhiteSpace(order.ShipTo.PostalCode)
            && !string.IsNullOrWhiteSpace(order.ShipTo.City);

        Verdict("address-complete", "ShipTo", order, ok);

        if (!ok)
        {
            yield return new ValidationIssue(
                "address-complete",
                "ShipTo",
                "ADDRESS_INCOMPLETE",
                "Destination city or postal code is missing.");
        }
    }

    private void Verdict(string rule, string field, Order order, bool ok) =>
        _log.FieldChecked(rule, field, order.OrderId, ok ? "pass" : "fail");
}
