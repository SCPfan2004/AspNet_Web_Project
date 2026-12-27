using Hotel.DAL.Data;
using Microsoft.AspNetCore.Mvc;
using LW_5_7.Dtos;
using LW_5_7.Auth;
using LW_5_7.Exceptions;
using Hotel.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/me")]
[Authorize]
public class MeController : ControllerBase
{
    private readonly AppDbContext _db;

    public MeController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeDto>> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();

        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException($"Користувача за id {userId} не існує");
        var guest = await _db.Guests.FirstOrDefaultAsync(x => x.UserId == userId, ct);

        return new MeDto(user.Id, user.Email, user.Role.Name, guest?.Id, guest?.FullName);
    }
}