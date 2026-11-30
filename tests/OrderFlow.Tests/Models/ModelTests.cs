using ValidationResult = OrderFlow.Models.ValidationResult;

namespace OrderFlow.Tests.Models;

public sealed class ModelTests
{
    [Test]
    public async Task Order_TotalsAndUnitCount_SumAllLines()
    {
        // Arrange
        Order order = TestData.Order("ORD-1001");

        // Assert: 2 x 49.99 + 1 x 19.99
        using (Assert.Multiple())
        {
            await Assert.That(order.Total).IsEqualTo(119.97m);
            await Assert.That(order.UnitCount).IsEqualTo(3);
        }
    }

    [Test]
    public async Task ValidationResult_IsValidOnlyWithoutIssues_AndJoinsTheCodes()
    {
        // Arrange
        ValidationResult valid = new([], 6);
        ValidationResult invalid = new(
            [new("r1", "F1", "QTY_INVALID", "d"), new("r2", "F2", "EMAIL_INVALID", "d")],
            6);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(valid.IsValid).IsTrue();
            await Assert.That(valid.Codes).IsEqualTo(string.Empty);
            await Assert.That(invalid.IsValid).IsFalse();
            await Assert.That(invalid.Codes).IsEqualTo("QTY_INVALID,EMAIL_INVALID");
        }
    }

    [Test]
    public async Task ReservationResult_IsBackordered_OnlyWithABackorderId()
    {
        using (Assert.Multiple())
        {
            await Assert.That(new ReservationResult(true, "RES-1", 3, "VNO-1").IsBackordered).IsFalse();
            await Assert.That(new ReservationResult(false, null, 0, "VNO-1", "BO-1", "SKU").IsBackordered).IsTrue();
        }
    }

    [Test]
    public async Task OrderFlowOptions_HaveTheDocumentedDefaults()
    {
        // Arrange
        OrderFlowOptions options = new();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(options.Seed).IsEqualTo(20261121);
            await Assert.That(options.HighValueThreshold).IsEqualTo(5_000m);
            await Assert.That(options.MaxPaymentAttempts).IsEqualTo(3);
            await Assert.That(options.Formatter).IsEqualTo("simple");
            await Assert.That(options.EmitAuditReport).IsTrue();
        }
    }
}
