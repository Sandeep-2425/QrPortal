using Serilog;

namespace QRPortal.Api.Extensions;

public static class LoggingExtensions
{
    /// <summary>Serilog fully driven by the "Serilog" section of appsettings (console + rolling file).</summary>
    public static WebApplicationBuilder AddQrPortalLogging(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, cfg) => cfg
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext());
        return builder;
    }
}
