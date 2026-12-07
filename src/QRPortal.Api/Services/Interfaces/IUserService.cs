using QRPortal.Api.DTOs.Auth;

namespace QRPortal.Api.Services.Interfaces;

public interface IUserService
{
    /// <param name="actorUserId">Who is creating the user; null for the bootstrap command.</param>
    Task<UserDto> CreateAsync(CreateUserRequest request, int? actorUserId, string? actorUserName, CancellationToken ct);
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct);
    Task<UserDto> SetActiveAsync(int userId, bool isActive, int actorUserId, string? actorUserName, CancellationToken ct);
}
