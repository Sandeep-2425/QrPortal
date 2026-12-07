using QRPortal.Api.Configuration;
using QRPortal.Api.Integration.SalesOrders;

namespace QRPortal.Tests;

public class SapB1MappingTests
{
    [Theory]
    [InlineData("O", "bost_Open")]
    [InlineData("C", "bost_Close")]
    [InlineData(" o ", "bost_Open")]
    [InlineData("X", null)]
    [InlineData(null, null)]
    public void DocumentStatus_maps_sql_codes_to_service_layer_names(string? code, string? expected) =>
        Assert.Equal(expected, SapB1Mapping.DocumentStatus(code));

    [Theory]
    [InlineData("Y", true)]
    [InlineData("N", false)]
    [InlineData("C", false)]       // the cancellation document itself is not "cancelled"; the reader skips it
    [InlineData(null, false)]
    public void IsCancelled_only_for_Y(string? canceled, bool expected) => Assert.Equal(expected, SapB1Mapping.IsCancelled(canceled));

    [Theory]
    [InlineData("Y", "N", true)]
    [InlineData(null, null, true)]
    [InlineData("N", "N", false)]
    [InlineData("Y", "Y", false)]
    public void IsActive_unless_inactive_or_frozen(string? validFor, string? frozenFor, bool expected) =>
        Assert.Equal(expected, SapB1Mapping.IsActive(validFor, frozenFor));

    [Theory]
    [InlineData("C", "cCustomer")]
    [InlineData("S", "cSupplier")]
    [InlineData("L", "cLid")]
    [InlineData("", null)]
    public void CardType_maps_to_service_layer_names(string? code, string? expected) => Assert.Equal(expected, SapB1Mapping.CardType(code));

    [Fact]
    public void BaseType_minus_one_means_no_base_document()
    {
        Assert.Null(SapB1Mapping.BaseType(-1));
        Assert.Null(SapB1Mapping.BaseType(null));
        Assert.Equal(17, SapB1Mapping.BaseType(17));
    }

    [Fact]
    public void Text_trims_blanks_to_null_and_truncates_to_the_column_length()
    {
        Assert.Null(SapB1Mapping.Text("   ", 10));
        Assert.Equal("abc", SapB1Mapping.Text("  abc ", 10));
        Assert.Equal("abcde", SapB1Mapping.Text("abcdefgh", 5));
        Assert.Equal("", SapB1Mapping.Required(null, 5));
    }

    [Fact]
    public void Date_drops_the_time_part() =>
        Assert.Equal(new DateOnly(2026, 10, 29), SapB1Mapping.Date(new DateTime(2026, 10, 29, 13, 45, 0)));

    [Fact]
    public void Options_reject_table_names_that_are_not_plain_identifiers()
    {
        var o = new SalesOrderSourceOptions();
        o.Validate();                                                   // SAP defaults are valid
        o.Tables.SalesOrders = "ORDR]; DROP TABLE x;--";
        Assert.Throws<InvalidOperationException>(o.Validate);
        o.Tables.SalesOrders = "ORDR";
        o.Schema = "dbo.x";
        Assert.Throws<InvalidOperationException>(o.Validate);
    }

    [Fact]
    public void Options_allow_the_optional_hsn_sources_to_be_switched_off_but_not_injected()
    {
        var o = new SalesOrderSourceOptions { Tables = { HsnCodes = "" }, LineHsnTextColumn = "" };
        o.Validate();
        o.LineHsnTextColumn = "U_HSN]; --";
        Assert.Throws<InvalidOperationException>(o.Validate);
        o.LineHsnTextColumn = "U_HSN";
        o.Tables.Warehouses = "";                                       // required tables may not be empty
        Assert.Throws<InvalidOperationException>(o.Validate);
    }

    [Theory]
    [InlineData(-1, null)]                                              // SAP's "-No Sales Employee-"
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(7, 7)]
    public void SalesEmployee_minus_one_means_none(int? code, int? expected) => Assert.Equal(expected, SapB1Mapping.SalesEmployee(code));

    [Theory]
    [InlineData(" PCS ", "Manual", "SET", "KGS", "PCS")]               // the line's own unit wins
    [InlineData("", "Manual", "SET", "KGS", "SET")]                    // "Manual" is not a unit: item sales unit
    [InlineData(null, "manual", null, "KGS", "KGS")]                   // then the inventory unit
    [InlineData(null, "BOX", "SET", "KGS", "BOX")]                     // a real UoM code is kept
    [InlineData(null, null, null, null, null)]
    public void Uom_falls_back_past_Manual(string? line, string? code, string? sales, string? inventory, string? expected) =>
        Assert.Equal(expected, SapB1Mapping.Uom(line, code, sales, inventory, 20));

    [Theory]
    [InlineData("9506.69.40", "6103.43.00", "9506.69.40")]             // HSN master first
    [InlineData(null, " 6103.43.00 ", "6103.43.00")]                   // else the line text field
    [InlineData(" ", "", null)]
    public void Hsn_prefers_the_master_then_the_text_field(string? master, string? text, string? expected) =>
        Assert.Equal(expected, SapB1Mapping.Hsn(master, text, 20));

    [Theory]
    [InlineData(1.0, 4524.38, 0.0, 4524.38)]                          // local-currency document: rate 1, FC = 0
    [InlineData(95.25, 4524.38, 47.5, 47.5)]                           // USD document: the FC column
    [InlineData(null, 100.0, null, 100.0)]                             // imported before FC columns existed
    public void Amounts_are_shown_in_the_document_currency(double? rate, double local, double? fc, double expected) =>
        Assert.Equal((decimal)expected, QRPortal.Api.Controllers.Portal.OrdersController.InDocCurrency(
            (decimal?)rate, (decimal)local, (decimal?)fc));
}
