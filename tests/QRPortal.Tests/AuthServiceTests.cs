using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Exceptions;
using QRPortal.Api.Models.Entities;
using QRPortal.Api.Models.Enums;
using QRPortal.Api.Repositories.Interfaces;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Tests;

public class AuthServiceTests
{
    private const string Good = "Correct-Horse-42";

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeUsers : IUserRepository
    {
        public List<PortalUser> Users { get; } = [];
        public Dictionary<int, bool> PortalEnabled { get; } = [];
        public int Saves;
        public Task<PortalUser?> FindByUserNameAsync(string n, CancellationToken ct) => Task.FromResult(Users.FirstOrDefault(u => u.UserName == n));
        public Task<PortalUser?> FindByIdAsync(int id, CancellationToken ct) => Task.FromResult(Users.FirstOrDefault(u => u.Id == id));
        public Task<IReadOnlyList<string>> GetRoleNamesAsync(int id, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(["InternalUser"]);
        public Task<IReadOnlyList<PortalUser>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PortalUser>>(Users);
        public Task<ILookup<int, string>> GetRoleNamesForUsersAsync(IEnumerable<int> ids, CancellationToken ct) => Task.FromResult(Enumerable.Empty<int>().ToLookup(x => x, x => ""));
        public Task AddAsync(PortalUser u, IReadOnlyCollection<string> r, CancellationToken ct) { Users.Add(u); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
        public Task<bool?> GetPortalEnabledAsync(int id, CancellationToken ct) => Task.FromResult(PortalEnabled.TryGetValue(id, out var v) ? (bool?)v : null);
        public Task<bool> SecondaryBelongsToPrimaryAsync(int s, int p, CancellationToken ct) => Task.FromResult(true);
        public Task<FieldException?> FindConflictAsync(string n, string e, string? m, CancellationToken ct) => Task.FromResult<FieldException?>(null);
    }

    private sealed class FakeAudit : IAuditService
    {
        public List<(AuditAction Action, string? User, string? Detail)> Entries { get; } = [];
        public Task LogAsync(AuditAction a, string e, string? id, int? uid, string? un, int? pc = null, object? o = null, object? n = null, CancellationToken ct = default)
        { Entries.Add((a, un, n?.ToString())); return Task.CompletedTask; }
    }

    private readonly FakeUsers _users = new();
    private readonly FakeAudit _audit = new();
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly PasswordHasher<PortalUser> _hasher = new();

    private AuthService Sut(int threshold = 3) => new(_users, _audit, _hasher,
        Options.Create(new AuthOptions { LockoutThreshold = threshold, LockoutMinutes = 15 }), _time, NullLogger<AuthService>.Instance);

    private PortalUser AddUser(string name = "alice", bool active = true, int? primaryCustomer = null)
    {
        var u = new PortalUser { Id = _users.Users.Count + 1, UserName = name, IsActive = active, PrimaryCustomerId = primaryCustomer,
            UserType = primaryCustomer is null ? PortalUserType.Internal : PortalUserType.PrimaryCustomer };
        u.PasswordHash = _hasher.HashPassword(u, Good);
        _users.Users.Add(u);
        return u;
    }

    [Fact]
    public async Task Login_with_correct_password_succeeds_and_is_audited()
    {
        var u = AddUser();
        u.FailedLoginCount = 2;
        var result = await Sut().LoginAsync("alice", Good, default);
        Assert.Equal(u.Id, result.User.Id);
        Assert.Equal(0, u.FailedLoginCount);
        Assert.Equal(_time.Now.UtcDateTime, u.LastLoginUtc);
        Assert.Contains(_audit.Entries, e => e.Action == AuditAction.Login);
    }

    [Fact]
    public async Task Login_through_own_portal_succeeds()
    {
        AddUser();                                            // internal staff -> Administrator portal
        Assert.NotNull(await Sut().LoginAsync("alice", Good, PortalNames.Administrator, default));
        AddUser("bob", primaryCustomer: 7);
        _users.PortalEnabled[7] = true;
        Assert.NotNull(await Sut().LoginAsync("bob", Good, PortalNames.PrimaryCustomer, default));
    }

    [Fact]
    public async Task Login_through_another_portal_fails_like_a_wrong_password_without_lockout()
    {
        var u = AddUser("bob", primaryCustomer: 7);
        _users.PortalEnabled[7] = true;
        var wrongPortal = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("bob", Good, PortalNames.SecondaryCustomer, default));
        var wrongPassword = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("bob", "bad", default));
        Assert.Equal(wrongPassword.Message, wrongPortal.Message);
        Assert.Equal(1, u.FailedLoginCount);                // only the bad password counts towards lockout
        Assert.Null(u.LastLoginUtc);
        Assert.Contains(_audit.Entries, e => e.Action == AuditAction.LoginFailed && e.Detail != null && e.Detail.Contains("SecondaryCustomer"));
    }

    [Fact]
    public async Task Unknown_user_gets_generic_401_and_is_audited()
    {
        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("nobody", Good, default));
        Assert.Equal(401, ex.StatusCode);
        Assert.Contains(_audit.Entries, e => e.Action == AuditAction.LoginFailed && e.User == "nobody");
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_return_identical_message()
    {
        AddUser();
        var wrong = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("alice", "bad", default));
        var unknown = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("nobody", "bad", default));
        Assert.Equal(wrong.Message, unknown.Message);
    }

    [Fact]
    public async Task Inactive_user_cannot_log_in_even_with_correct_password()
    {
        AddUser(active: false);
        await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("alice", Good, default));
    }

    [Fact]
    public async Task Account_locks_after_threshold_and_correct_password_is_then_refused()
    {
        var u = AddUser();
        var sut = Sut(threshold: 3);
        for (var i = 0; i < 3; i++) await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", "bad", default));

        Assert.Equal(_time.Now.UtcDateTime.AddMinutes(15), u.LockoutEndUtc);
        await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", Good, default)); // locked
    }

    [Fact]
    public async Task Lockout_expires()
    {
        AddUser();
        var sut = Sut(threshold: 2);
        for (var i = 0; i < 2; i++) await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", "bad", default));
        _time.Now = _time.Now.AddMinutes(16);
        var ok = await sut.LoginAsync("alice", Good, default);
        Assert.NotNull(ok);
    }

    [Fact]
    public async Task Failures_below_threshold_do_not_lock()
    {
        var u = AddUser();
        var sut = Sut(threshold: 3);
        await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", "bad", default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", "bad", default));
        Assert.Null(u.LockoutEndUtc);
        Assert.Equal(2, u.FailedLoginCount);
    }

    [Fact]
    public async Task Customer_user_is_refused_when_portal_access_is_disabled()
    {
        AddUser(primaryCustomer: 7);
        _users.PortalEnabled[7] = false;
        await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("alice", Good, default));

        _users.PortalEnabled[7] = true;
        Assert.NotNull(await Sut().LoginAsync("alice", Good, default));
    }

    [Fact]
    public async Task Change_password_requires_current_password_and_policy()
    {
        var u = AddUser();
        var sut = Sut();
        await Assert.ThrowsAsync<AppException>(() => sut.ChangePasswordAsync(u.Id, "wrong", "New-Passw0rd-xyz", default));
        await Assert.ThrowsAsync<AppException>(() => sut.ChangePasswordAsync(u.Id, Good, "short", default));

        await sut.ChangePasswordAsync(u.Id, Good, "New-Passw0rd-xyz", default);
        Assert.NotNull(await sut.LoginAsync("alice", "New-Passw0rd-xyz", default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => sut.LoginAsync("alice", Good, default));
    }

    [Fact]
    public async Task Pending_registration_cannot_sign_in_and_is_told_why_only_with_the_right_password()
    {
        var u = AddUser("newcust");
        u.UserType = PortalUserType.PrimaryCustomer;          // self-registered primary customer: no tenant until approved
        u.IsSelfRegistered = true;
        u.RegistrationStatus = RegistrationStatus.PendingApproval;

        var pending = await Assert.ThrowsAsync<ForbiddenException>(() => Sut().LoginAsync("newcust", Good, PortalNames.PrimaryCustomer, default));
        Assert.Contains("pending approval", pending.Message);
        Assert.Null(u.LastLoginUtc);
        Assert.Contains(_audit.Entries, e => e.Action == AuditAction.LoginFailed && e.Detail != null && e.Detail.Contains("PendingApproval"));

        // without the password nothing about the account is revealed: same generic 401 as an unknown user
        var wrong = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("newcust", "bad", PortalNames.PrimaryCustomer, default));
        var unknown = await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("nobody", "bad", default));
        Assert.Equal(unknown.Message, wrong.Message);
    }

    [Fact]
    public async Task Rejected_registration_cannot_sign_in_and_approved_one_can()
    {
        var u = AddUser("auditor1");
        u.IsSelfRegistered = true;
        u.RegistrationStatus = RegistrationStatus.Rejected;
        var rejected = await Assert.ThrowsAsync<ForbiddenException>(() => Sut().LoginAsync("auditor1", Good, default));
        Assert.Contains("not approved", rejected.Message);

        u.RegistrationStatus = RegistrationStatus.Approved;
        Assert.NotNull(await Sut().LoginAsync("auditor1", Good, default));
    }

    [Theory]
    [InlineData("+91 98765-43210", "+919876543210")]
    [InlineData("(022) 2345 6789", "02223456789")]
    [InlineData("9876543210", "9876543210")]
    public void Mobile_numbers_are_normalised(string input, string expected) =>
        Assert.Equal(expected, ContactRules.NormalizeMobile(input));

    [Theory]
    [InlineData("12345")]
    [InlineData("98765abc10")]
    [InlineData("+1234567890123456")]
    public void Invalid_mobile_numbers_are_refused_on_the_mobile_field(string input)
    {
        var ex = Assert.Throws<FieldException>(() => ContactRules.NormalizeMobile(input));
        Assert.Equal("mobile", ex.Field);
    }

    [Fact]
    public async Task Audit_entries_never_contain_the_password()
    {
        AddUser();
        await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().LoginAsync("alice", "Sup3r-Secret-Guess!", default));
        Assert.DoesNotContain(_audit.Entries, e => (e.Detail ?? "").Contains("Sup3r-Secret-Guess!"));
    }
}
