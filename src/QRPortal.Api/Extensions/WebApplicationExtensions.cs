using QRPortal.Api.Middleware;
using Serilog;

namespace QRPortal.Api.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>Middleware order matters: exception handler first so it wraps everything below it.</summary>
    public static WebApplication UseQrPortalPipeline(this WebApplication app)
    {
        app.UseMiddleware<ExceptionHandlingMiddleware>();

        // Browser hardening. The strict CSP (no inline script/style) is skipped for Swagger UI, which needs both.
        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "same-origin";
            if (!ctx.Request.Path.StartsWithSegments("/swagger"))
                h["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            await next();
        });
        app.UseSerilogRequestLogging();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseDefaultFiles();
        // "no-cache" = always revalidate (ETag), so a deployed change to a script/style is never served stale.
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
        });
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        // Scanned QR codes open /qr/<token>: one static page that loads product details from /api/public/qr/<token>.
        app.MapGet("/qr/{token}", (IWebHostEnvironment env) => Results.File(Path.Combine(env.WebRootPath, "qr.html"), "text/html")).AllowAnonymous();
        return app;
    }
}

