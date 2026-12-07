using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using QRPortal.Api.Configuration;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Repositories;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Extensions;

public static class AuthExtensions
{
    public static IServiceCollection AddQrPortalAuth(this IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        var auth = config.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        services.Configure<AuthOptions>(config.GetSection(AuthOptions.SectionName));

        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<PortalUser>, PasswordHasher<PortalUser>>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = auth.CookieName;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                o.ExpireTimeSpan = TimeSpan.FromHours(auth.SessionHours);
                o.SlidingExpiration = true;
                // APIs answer 401/403, never redirect to a login page.
                o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
                o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
                // A deactivated user loses access immediately, not when the cookie expires.
                o.Events.OnValidatePrincipal = async ctx =>
                {
                    var id = ClaimsFactory.ReadInt(ctx.Principal, System.Security.Claims.ClaimTypes.NameIdentifier);
                    var repo = ctx.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                    var user = id is null ? null : await repo.FindByIdAsync(id.Value, ctx.HttpContext.RequestAborted);
                    if (user is null || !user.IsActive || user.RegistrationStatus != Models.Enums.RegistrationStatus.Approved)
                    {
                        ctx.RejectPrincipal();
                        await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                };
            });

        // Deny by default: every endpoint needs a signed-in user unless it opts out with [AllowAnonymous].
        services.AddAuthorization(o =>
        {
            o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            o.AddPolicy(Policies.PortalData, p => p.RequireAssertion(c =>
                c.User.IsInRole(RoleNames.Administrator) || c.User.IsInRole(RoleNames.Auditor) ||
                c.User.HasClaim(ClaimsFactory.UserTypeClaim, "PrimaryCustomer") || c.User.HasClaim(ClaimsFactory.UserTypeClaim, "SecondaryCustomer")));
            o.AddPolicy(Policies.AdminOnly, p => p.RequireRole(RoleNames.Administrator));
            o.AddPolicy(Policies.ReadAll, p => p.RequireRole(RoleNames.Administrator, RoleNames.Auditor));
            o.AddPolicy(Policies.PrimaryOnly, p => p.RequireClaim(ClaimsFactory.UserTypeClaim, "PrimaryCustomer"));
            o.AddPolicy(Policies.AdminOrPrimary, p => p.RequireAssertion(c =>
                c.User.IsInRole(RoleNames.Administrator) || c.User.HasClaim(ClaimsFactory.UserTypeClaim, "PrimaryCustomer")));
            // Sales-order-less QR: which roles may do it is configuration (FRD: "authorized user"), Administrator unless set.
            // Customer logins never qualify, whatever the configuration says.
            var soLessRoles = (config.GetSection(QrOptions.SectionName).Get<QrOptions>()?.SalesOrderLessRoles ?? [])
                .Where(r => RoleNames.InternalRoles.Contains(r) && r != RoleNames.Auditor).ToArray();   // auditors are read-only
            o.AddPolicy(Policies.QrSalesOrderLess, p => p.RequireRole(soLessRoles.Length > 0 ? soLessRoles : [RoleNames.Administrator]));
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = auth.LoginRequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy("public", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy("register", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = auth.RegistrationsPerHour, Window = TimeSpan.FromHours(1) }));
        });

        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRegistrationService, RegistrationService>();
        services.AddScoped<QRPortal.Api.Services.Portal.IDataScope, QRPortal.Api.Services.Portal.DataScope>();
        services.AddScoped<QRPortal.Api.Services.Portal.IDashboardService, QRPortal.Api.Services.Portal.DashboardService>();
        services.AddScoped<QRPortal.Api.Services.Portal.IQrGenerationService, QRPortal.Api.Services.Portal.QrGenerationService>();
        return services;
    }
}




