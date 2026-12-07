using QRPortal.Api.Extensions;
using Serilog;

// Bootstrap logger: captures failures that happen before the host/config is fully built.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.AddQrPortalLogging();
    builder.Services.AddQrPortalOptions(builder.Configuration);
    builder.Services.AddQrPortalPersistence(builder.Configuration);
    builder.Services.AddQrPortalServices();
    builder.Services.AddQrPortalSalesOrderSource(builder.Configuration);
    builder.Services.AddQrPortalAuth(builder.Configuration, builder.Environment);
    builder.Services.AddQrPortalApi();

    var app = builder.Build();
    if (await app.RunCommandsAsync(args)) return Environment.ExitCode;
    app.UseQrPortalPipeline();
    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "QRPortal terminated unexpectedly during startup");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}

return 0;
