using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace OrderFlow.Functions;

/// <summary>
/// Sample HTTP trigger for trying the Error+ build tagging by hand:
/// <c>GET /api/PlaceOrder?orderId=ORD-1&amp;outcome=ok|reject|crash</c>.
/// <c>ok</c> logs at Information, <c>reject</c> at Error, and <c>crash</c> at Critical.
/// </summary>
public sealed class PlaceOrderFunction(ILogger<PlaceOrderFunction> logger)
{
    /// <summary>Name used for the function and its route.</summary>
    public const string FunctionName = "PlaceOrder";

    private const string DefaultOrderId = "ORD-SAMPLE";
    private const string GatewayName = "pay-primary";

    /// <summary>Requested outcome of the sample call.</summary>
    public enum Outcome
    {
        /// <summary>The order is accepted.</summary>
        Ok,

        /// <summary>The order fails validation.</summary>
        Reject,

        /// <summary>The payment gateway is down.</summary>
        Crash,
    }

    /// <summary>HTTP entry point.</summary>
    [Function(FunctionName)]
    public HttpResponseData Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", Route = FunctionName)] HttpRequestData request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string orderId = request.Query["orderId"] is { Length: > 0 } id ? id : DefaultOrderId;
        string? outcomeText = request.Query["outcome"];

        if (!TryParseOutcome(outcomeText, out Outcome outcome))
        {
            return Respond(request, HttpStatusCode.BadRequest, $"Unknown outcome '{outcomeText}'. Use ok, reject or crash.");
        }

        HttpStatusCode status = Process(orderId, outcome);
        return Respond(request, status, $"{orderId}: {outcome}");
    }

    /// <summary>Parses the <c>outcome</c> query value; a missing value means <see cref="Outcome.Ok"/>.</summary>
    public static bool TryParseOutcome(string? text, out Outcome outcome)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            return Enum.TryParse(text, ignoreCase: true, out outcome) && Enum.IsDefined(outcome);
        }

        outcome = Outcome.Ok;
        return true;

        // Enum.TryParse also accepts numbers such as "7", hence the IsDefined check.
    }

    /// <summary>Logs the requested outcome inside an order scope and returns the HTTP status to send.</summary>
    public HttpStatusCode Process(string orderId, Outcome outcome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);

        using IDisposable? scope = logger.BeginScope(new StructuredScope(
            new KeyValuePair<string, object>("OrderId", orderId)));

        logger.OrderReceived(orderId, outcome.ToString());

        switch (outcome)
        {
            case Outcome.Reject:
                logger.OrderRejected(orderId, "basket is empty");
                return HttpStatusCode.UnprocessableEntity;

            case Outcome.Crash:
                logger.PaymentGatewayDown(
                    new HttpRequestException($"{GatewayName} returned 503"), GatewayName, orderId);
                return HttpStatusCode.ServiceUnavailable;

            case Outcome.Ok:
            default:
                return HttpStatusCode.OK;
        }
    }

    private static HttpResponseData Respond(HttpRequestData request, HttpStatusCode status, string body)
    {
        HttpResponseData response = request.CreateResponse(status);
        response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
        response.WriteString(body);
        return response;
    }
}
