using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

// Schema "sap": read-only mirror of SAP B1 data. Duplicate synchronization is blocked by the
// unique indexes on the SAP natural keys (DocEntry, CardCode, ItemCode ...).

public class SapCustomerConfig : IEntityTypeConfiguration<SapCustomer>
{
    public void Configure(EntityTypeBuilder<SapCustomer> b)
    {
        b.ToTable("Customer", "sap");
        b.SapSourced();
        b.Property(x => x.CardCode).HasMaxLength(15);
        b.Property(x => x.CardName).HasMaxLength(100);
        b.Property(x => x.CardType).HasMaxLength(20);
        b.Property(x => x.EmailAddress).HasMaxLength(100);
        b.Property(x => x.Phone1).HasMaxLength(20);
        b.HasIndex(x => x.CardCode).IsUnique();
    }
}

public class SapItemGroupConfig : IEntityTypeConfiguration<SapItemGroup>
{
    public void Configure(EntityTypeBuilder<SapItemGroup> b)
    {
        b.ToTable("ItemGroup", "sap");
        b.SapSourced();
        b.Property(x => x.GroupName).HasMaxLength(100);
        b.HasIndex(x => x.GroupNumber).IsUnique();
    }
}

public class SapItemConfig : IEntityTypeConfiguration<SapItem>
{
    public void Configure(EntityTypeBuilder<SapItem> b)
    {
        b.ToTable("Item", "sap");
        b.SapSourced();
        b.Property(x => x.ItemCode).HasMaxLength(50);
        b.Property(x => x.ItemName).HasMaxLength(200);
        b.Property(x => x.InventoryUom).HasMaxLength(20);
        b.HasIndex(x => x.ItemCode).IsUnique();
        b.HasIndex(x => x.ItemsGroupCode);
    }
}

public class SapSalesOrderConfig : IEntityTypeConfiguration<SapSalesOrder>
{
    public void Configure(EntityTypeBuilder<SapSalesOrder> b)
    {
        b.ToTable("SalesOrder", "sap");
        b.SapSourced();
        b.Property(x => x.CardCode).HasMaxLength(15);
        b.Property(x => x.CardName).HasMaxLength(100);
        b.Property(x => x.NumAtCard).HasMaxLength(100);
        b.Property(x => x.Project).HasMaxLength(40);
        b.Property(x => x.ShipToCode).HasMaxLength(100);
        b.HasIndex(x => new { x.CustomerId, x.ShipToCode });            // orders of a primary by ship-to (secondary customer)
        b.Property(x => x.DocCurrency).HasMaxLength(10);
        b.Property(x => x.DocumentStatus).HasMaxLength(20);
        b.Property(x => x.Comments).HasMaxLength(500);
        b.Property(x => x.SalesPersonName).HasMaxLength(155);
        b.HasIndex(x => x.DocEntry).IsUnique();                 // one row per SAP order, ever
        b.HasIndex(x => x.DocNum);
        b.HasIndex(x => new { x.CustomerId, x.DocDate });
        b.HasIndex(x => x.SapUpdatedAt);                        // incremental sync lookups
        b.HasAlternateKey(x => new { x.Id, x.CustomerId });     // target of tenant-consistency FKs
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
    }
}

public class SapSalesOrderLineConfig : IEntityTypeConfiguration<SapSalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SapSalesOrderLine> b)
    {
        b.ToTable("SalesOrderLine", "sap");
        b.Property(x => x.ItemCode).HasMaxLength(50);
        b.Property(x => x.ItemDescription).HasMaxLength(200);
        b.Property(x => x.WarehouseCode).HasMaxLength(20);
        b.Property(x => x.UomCode).HasMaxLength(20);
        b.Property(x => x.LineStatus).HasMaxLength(20);
        b.Property(x => x.PriceCurrency).HasMaxLength(10);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.HsnCode).HasMaxLength(20);
        b.Property(x => x.WarehouseName).HasMaxLength(100);
        b.HasOne<SapSalesOrder>().WithMany(o => o.Lines).HasForeignKey(x => x.SalesOrderId);
        b.HasOne<SapItem>().WithMany().HasForeignKey(x => x.ItemId);
        b.HasIndex(x => new { x.SalesOrderId, x.LineNum }).IsUnique();
        b.HasIndex(x => x.ItemCode);
        b.HasAlternateKey(x => new { x.Id, x.SalesOrderId });
    }
}

public class SapDeliveryNoteConfig : IEntityTypeConfiguration<SapDeliveryNote>
{
    public void Configure(EntityTypeBuilder<SapDeliveryNote> b)
    {
        b.ToTable("DeliveryNote", "sap");
        b.SapSourced();
        b.Property(x => x.CardCode).HasMaxLength(15);
        b.Property(x => x.CardName).HasMaxLength(100);
        b.Property(x => x.NumAtCard).HasMaxLength(100);
        b.Property(x => x.Project).HasMaxLength(40);
        b.Property(x => x.DocumentStatus).HasMaxLength(20);
        b.Property(x => x.Comments).HasMaxLength(500);
        b.HasIndex(x => x.DocEntry).IsUnique();
        b.HasIndex(x => x.DocNum);
        b.HasIndex(x => new { x.CustomerId, x.DocDate });
        b.HasAlternateKey(x => new { x.Id, x.CustomerId });
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
    }
}

public class SapDeliveryNoteLineConfig : IEntityTypeConfiguration<SapDeliveryNoteLine>
{
    public void Configure(EntityTypeBuilder<SapDeliveryNoteLine> b)
    {
        b.ToTable("DeliveryNoteLine", "sap");
        b.Property(x => x.ItemCode).HasMaxLength(50);
        b.Property(x => x.ItemDescription).HasMaxLength(200);
        b.Property(x => x.WarehouseCode).HasMaxLength(20);
        b.HasOne<SapDeliveryNote>().WithMany(d => d.Lines).HasForeignKey(x => x.DeliveryNoteId);
        b.HasOne<SapSalesOrderLine>().WithMany().HasForeignKey(x => x.SalesOrderLineId);
        b.HasIndex(x => new { x.DeliveryNoteId, x.LineNum }).IsUnique();
        b.HasIndex(x => new { x.BaseType, x.BaseEntry, x.BaseLine });
        b.HasIndex(x => x.SalesOrderLineId);
    }
}
