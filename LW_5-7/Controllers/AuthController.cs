using Hotel.DAL.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Hotel.DAL.Entities;
using LW_5_7.Auth;
using LW_5_7.Dtos;
using LW_5_7.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _hasher;
    private readonly TokenService _tokenService;

    public AuthController(AppDbContext db, IPasswordHasher<User> hasher, TokenService tokenService)
    {
        _db = db;
        _hasher = hasher;
        _tokenService = tokenService;
    }

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeDto>> Register([FromBody] RegisterDto dto, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if(await _db.Users.AnyAsync(x => x.Email.Equals(email), ct))
        {
            throw new ConflictException("Такий користувач вже існує");
        }

        var role = await _db.Roles.FirstAsync(x => x.Name.Equals(RoleNames.Customer), ct);
        var user = new User {Email = email, RoleId = role.Id, CreatedAt = DateTime.UtcNow};
        user.PasswordHash = _hasher.HashPassword(user, dto.Password);

        var guest = new Guest {FullName = dto.FullName.Trim(), User = user};
        _db.Guests.Add(guest);
        await _db.SaveChangesAsync(ct);

        return Created("/api/me", new MeDto(user.Id, user.Email, role.Name, guest.Id, guest.FullName));
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenDto>> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
                    .Include(x => x.Role)
                    .FirstOrDefaultAsync(x => x.Email.Equals(email), ct);

        if(user is null || user.IsActive == false ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Не вдалося увійти",
                detail: "Неправильний email або пароль"
            );
        }

        return _tokenService.CreateToken(user);
    }
}