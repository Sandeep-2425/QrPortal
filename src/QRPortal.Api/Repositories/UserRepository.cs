using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QRPortal.Api.Data;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Repositories.Interfaces;

namespace QRPortal.Api.Repositories;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<PortalUser?> FindByUserNameAsync(string userName, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.UserName == userName, ct);

    public Task<PortalUser?> FindByIdAsync(int id, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken ct) =>
        await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
               where ur.UserId == userId select r.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<PortalUser>> ListAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync(ct);

    public async Task<ILookup<int, string>> GetRoleNamesForUsersAsync(IEnumerable<int> userIds, CancellationToken ct)
    {
        var ids = userIds.ToList();
        var rows = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                          where ids.Contains(ur.UserId) select new { ur.UserId, r.Name }).ToListAsync(ct);
        return rows.ToLookup(x => x.UserId, x => x.Name);
    }

    public async Task AddAsync(PortalUser user, IReadOnlyCollection<string> roleNames, CancellationToken ct)
    {
        var roles = await db.Roles.Where(r => roleNames.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != roleNames.Count) throw new AppException("One or more roles do not exist.");

        // EnableRetryOnFailure requires user transactions to run inside the execution strategy.
        var strategy = db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                db.Users.Add(user);
                await db.SaveChangesAsync(ct);
                db.UserRoles.AddRange(roles.Select(r => new PortalUserRole { UserId = user.Id, RoleId = r.Id }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            // Two requests raced past the pre-check: the unique index decides, and its name says which field.
            db.Entry(user).State = EntityState.Detached;
            throw sql.Message.Contains("IX_User_UserName") ? Taken("userName")
                : sql.Message.Contains("IX_User_Email") ? Taken("email")
                : sql.Message.Contains("IX_User_Mobile") ? Taken("mobile")
                : new ConflictException("A user with this user name or email already exists.");
        }
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<FieldException?> FindConflictAsync(string userName, string email, string? mobile, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.UserName == userName, ct)) return Taken("userName");
        if (await db.Users.AnyAsync(u => u.Email == email, ct)) return Taken("email");
        if (mobile is not null && await db.Users.AnyAsync(u => u.Mobile == mobile, ct)) return Taken("mobile");
        return null;
    }

    private static FieldException Taken(string field) => new(field, field switch
    {
        "userName" => "This login ID is already taken. Please choose another.",
        "email" => "An account with this email address already exists.",
        _ => "An account with this mobile number already exists.",
    }, StatusCodes.Status409Conflict);

    public Task<bool?> GetPortalEnabledAsync(int primaryCustomerId, CancellationToken ct) =>
        db.PrimaryCustomers.Where(p => p.Id == primaryCustomerId)
            .Select(p => (bool?)p.IsPortalEnabled).FirstOrDefaultAsync(ct);

    public Task<bool> SecondaryBelongsToPrimaryAsync(int secondaryCustomerId, int primaryCustomerId, CancellationToken ct) =>
        db.SecondaryCustomers.AnyAsync(s => s.Id == secondaryCustomerId && s.PrimaryCustomerId == primaryCustomerId, ct);
}
