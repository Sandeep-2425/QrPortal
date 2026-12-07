using QRPortal.Api.Services.Portal;

namespace QRPortal.Tests;

public class QrGenerationRulesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.5, 0)]        // less than one panel
    [InlineData(1, 1)]
    [InlineData(1.9, 1)]        // a fractional part is not a panel
    [InlineData(105, 105)]
    [InlineData(-3, 0)]
    public void Panels_is_the_whole_ordered_quantity(decimal quantity, int expected) =>
        Assert.Equal(expected, QrGenerationService.Panels(quantity));

    [Fact]
    public void Cancelled_orders_are_blocked() =>
        Assert.Contains("cancelled", QrGenerationService.BlockedReason(cancelled: true, portalCustomer: true));

    [Fact]
    public void Orders_of_customers_outside_the_portal_are_blocked() =>
        Assert.Contains("portal customer", QrGenerationService.BlockedReason(cancelled: false, portalCustomer: false));

    [Fact]
    public void Open_orders_of_portal_customers_are_not_blocked() =>
        Assert.Null(QrGenerationService.BlockedReason(cancelled: false, portalCustomer: true));
}
