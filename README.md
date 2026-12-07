# QRPortal 2.0 – Foundation

ASP.NET Core 8 Web API · SQL Server (EF Core) · Serilog · SAP B1 Service Layer (later phase)

## Run
```powershell
cd src\QRPortal.Api
# Secrets: never put these in appsettings.json
dotnet user-secrets set "ConnectionStrings:QRPortalDb" "Server=<host>;Database=<db>;User Id=<u>;Password=<p>;TrustServerCertificate=True"
# or: $env:ConnectionStrings__QRPortalDb = "..."   (production: set as machine/service env var)
dotnet run          # http://localhost:5272  (Swagger at /swagger in Development)
```
Health: `GET /api/health` (liveness) · `GET /api/health/ready` (SQL Server check, 503 if unreachable).

## Authentication
Cookie session (HttpOnly, SameSite=Strict, Secure outside Development). All endpoints require login unless marked
`[AllowAnonymous]` (health, login). Lockout after 5 failed logins for 15 min; login limited to 10/min per IP.
Settings live in the `Auth` section of appsettings.json.

Create the first administrator (password is prompted, or taken from env var `QRPORTAL_ADMIN_PASSWORD`):
```powershell
cd src\QRPortal.Api
dotnet run -- create-admin --username <name> --email <email> --name "<Display Name>"
```
Endpoints: `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`, `POST /api/auth/change-password`;
admin only: `GET/POST /api/users`, `PUT /api/users/{id}/active`. Swagger (Development) works with the same cookie.
Tests: `dotnet test` (unit). Password policy: min 10 chars, 3 of 4 character classes, must not contain the user name.

## Frontend (wwwroot)
Plain HTML/CSS/JS in the TriSquare look (red/green/grey, from the previous portal). Open http://localhost:5272/.
| File | Role |
|---|---|
| `index.html`, `js/login.js`, `css/login.css` | Sign-in page |
| `js/shell.js`, `css/app.css` | App frame: sidebar, header, `window.App` helpers (`api`, `el`, formatters). **Add new menu entries to `NAV` in shell.js.** |
| `dashboard.html`, `users.html`, `account.html` + `js/*.js` | Pages. Each page = HTML with `#content` + one script that waits for the `app:ready` event. |
Scripts build the DOM with `App.el()` (never innerHTML), so server data cannot inject markup. The server sends a strict
Content-Security-Policy (no inline script/style) and static files use `Cache-Control: no-cache` (always revalidated).

## Configuration precedence
appsettings.json → appsettings.{Env}.json → user-secrets (Development) → environment variables (`Section__Key`).
SAP settings follow the same rule: `SapServiceLayer__BaseUrl`, `__CompanyDb`, `__UserName`, `__Password`.

## Layout (src/QRPortal.Api)
| Folder | Responsibility |
|---|---|
| Program.cs | Composition only (~25 lines) |
| Extensions/ | DI registration, Serilog setup, middleware pipeline |
| Configuration/ | Strongly-typed options (Database, SapServiceLayer) |
| Controllers/ | Thin HTTP layer; no business logic |
| Services/ (+Interfaces, Sap/) | Business logic; Sap/ will hold the Service Layer client |
| Repositories/ (+Interfaces) | EF Core data access |
| Data/ | AppDbContext (no tables yet) |
| Models/Entities/ | Database entities (added per feature) |
| DTOs/ | API request/response contracts |
| Exceptions/ | AppException hierarchy → HTTP status |
| Middleware/ | Centralized exception handling (ProblemDetails) |
| wwwroot/ | Static HTML/CSS/JS frontend |
