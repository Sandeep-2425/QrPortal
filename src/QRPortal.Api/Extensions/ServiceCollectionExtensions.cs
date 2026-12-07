using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Configuration;
using QRPortal.Api.Data;
using QRPortal.Api.Integration.SalesOrders;
using QRPortal.Api.Repositories;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;
using QRPortal.Api.Services.Documents;
using QRPortal.Api.Services.Qr;

namespace QRPortal.Api.Extensions;

/// <summary>Dependency-injection composition. One method per concern keeps Program.cs trivial.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddQrPortalOptions(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.SectionName));
        services.Configure<SapServiceLayerOptions>(config.GetSection(SapServiceLayerOptions.SectionName));
        services.Configure<QrOptions>(config.GetSection(QrOptions.SectionName));
        services.Configure<DocumentOptions>(config.GetSection(DocumentOptions.SectionName));
        return services;
    }

    public static IServiceCollection AddQrPortalPersistence(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString(DatabaseOptions.ConnectionStringName);
        var dbOptions = config.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();

        services.AddDbContext<AppDbContext>(options =>
        {
            // Missing connection string must not stop the app from starting; /api/health/ready reports it instead.
            options.UseSqlServer(connectionString ?? string.Empty, sql =>
            {
                sql.CommandTimeout(dbOptions.CommandTimeoutSeconds);
                sql.EnableRetryOnFailure(dbOptions.MaxRetryCount);
            });
            if (dbOptions.EnableSensitiveDataLogging) options.EnableSensitiveDataLogging();
        });

        services.AddScoped<IHealthRepository, HealthRepository>();
        return services;
    }

    /// <summary>
    /// Sales Order data source (read-only) and the importer that fills the sap.* mirror. The provider is chosen by
    /// SalesOrderSource:Provider; moving to the production SAP B1 database is a configuration change, and moving to the
    /// Service Layer is one more ISalesOrderSource implementation registered here. Nothing else changes.
    /// </summary>
    public static IServiceCollection AddQrPortalSalesOrderSource(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<SalesOrderSourceOptions>(config.GetSection(SalesOrderSourceOptions.SectionName));
        var provider = config.GetSection(SalesOrderSourceOptions.SectionName).Get<SalesOrderSourceOptions>()?.Provider ?? SalesOrderSourceProvider.None;
        switch (provider)
        {
            case SalesOrderSourceProvider.SapB1Sql: services.AddScoped<ISalesOrderSource, SapB1SqlSource>(); break;
            default: services.AddScoped<ISalesOrderSource, NotConfiguredSalesOrderSource>(); break;
        }
        services.AddScoped<ISalesOrderImporter, SalesOrderImporter>();
        services.AddSingleton<SalesOrderSyncRunner>();
        services.AddHostedService<SalesOrderSyncScheduler>();
        return services;
    }

    public static IServiceCollection AddQrPortalServices(this IServiceCollection services)
    {
        services.AddScoped<IHealthService, HealthService>();
        // Module 2 - automatic QR generation (IQrGenerationService itself is registered with the portal services in AuthExtensions)
        services.AddScoped<IQrTokenService, QrTokenService>();
        services.AddScoped<IQrIdentifierService, QrIdentifierService>();
        services.AddScoped<IQrEligibilityService, QrEligibilityService>();
        services.AddScoped<IQrLifecycleService, QrLifecycleService>();
        services.AddScoped<ISalesOrderLessQrService, SalesOrderLessQrService>();
        services.AddScoped<IQrAutoGeneration, QrAutoGeneration>();
        services.AddScoped<IQrDeliveryProcessor, QrDeliveryProcessor>();
        services.AddScoped<IDocumentUploadService, NotImplementedDocumentUploadService>();   // replace when document storage is built
        return services;
    }

    public static IServiceCollection AddQrPortalApi(this IServiceCollection services)
    {
        services.AddControllers().AddJsonOptions(o =>
            o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        return services;
    }
}
