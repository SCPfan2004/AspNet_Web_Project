using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using LW_5_7.Auth;
using LW_5_7.Dtos;
using LW_5_7.Extensions;
using Hotel.DAL.Data;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/readers")]
[Authorize(Policy = Policies.StaffOnly)]
public class ReadersController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReadersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<GuestListItemDto>>> GetAll([FromQuery] PageQuery query, CancellationToken ct)
    {
        return await _db.Guests
            .OrderBy(r => r.FullName).ThenBy(r => r.Id)
            .Select(r => new GuestListItemDto(
                r.Id, r.FullName, r.User != null ? r.User.Email : null, r.Bookings.Count))
            .ToPagedResultAsync(query, ct);
    }
}