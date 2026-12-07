using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QRPortal.Api.Models.Entities;

namespace QRPortal.Api.Data.Configurations;

internal static class ConfigExtensions
{
    /// <summary>Audit columns + rowversion for QRPortal-managed tables.</summary>
    public static void Audited<T>(this EntityTypeBuilder<T> b) where T : AuditedEntity
    {
        b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();
    }

    /// <summary>Sync metadata for SAP-mirrored tables.</summary>
    public static void SapSourced<T>(this EntityTypeBuilder<T> b) where T : SapSourcedEntity
    {
        b.Property(x => x.SourceHash).HasColumnType("binary(32)");
        b.Property(x => x.SyncedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne<SapSyncRun>().WithMany().HasForeignKey(x => x.LastSyncRunId);
    }

    /// <summary>Ties a row to its tenant (primary customer).</summary>
    public static void Tenant<T>(this EntityTypeBuilder<T> b, Expression<Func<T, object?>> fk) where T : class
        => b.HasOne<PrimaryCustomer>().WithMany().HasForeignKey(fk);
}
