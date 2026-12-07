using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.DTOs.Auth;
using QRPortal.Api.Services;
using QRPortal.Api.Services.Interfaces;

namespace QRPortal.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = RoleNames.Administrator)]
public sealed class UsersController(IUserService users, ICurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<UserDto>> List(CancellationToken ct) => await users.ListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var created = await users.CreateAsync(request, current.UserId, current.UserName, ct);
        return Created($"/api/users/{created.Id}", created);
    }

    [HttpPut("{id:int}/active")]
    public async Task<UserDto> SetActive(int id, SetActiveRequest request, CancellationToken ct) =>
        await users.SetActiveAsync(id, request.IsActive, current.UserId!.Value, current.UserName, ct);
}
