using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using LW_5_7.Auth;
using LW_5_7.Dtos;
using LW_5_7.Exceptions;
using LW_5_7.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.AdminOnly)]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> GetAll([FromQuery] PageQuery query, CancellationToken ct)
    {
        return await _db.Users
        .OrderBy(x => x.Id)
        .Select(x => new UserListItemDto
        (
            x.Id,
            x.Email,
            x.RoleId,
            x.IsActive,
            x.CreatedAt
        ))
        .ToPagedResultAsync(query, ct);
    }

    [HttpPut("{id:int}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> ChangeRole([FromRoute] int id, [FromBody] ChangeRoleDto dto, CancellationToken ct)
    {
        var user = await _db.Users.FindAsync([id], ct) ?? throw new NotFoundException($"Юзера з id {id} не знайдено");
        
        if(user.RoleId == await _db.Roles.Where(x => x.Name.Equals(RoleNames.Admin)).Select(x => x.Id).FirstOrDefaultAsync(ct))
        {
            throw new ConflictException("Не можна зняти роль Admin");
        }

        var role = await _db.Roles.FirstAsync(x => x.Name.Equals(dto.Role), ct);
        user.RoleId = role.Id;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}