using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using LW_5_7.Dtos;
using LW_5_7.Auth;
using LW_5_7.Exceptions;
using LW_5_7.Extensions;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/rooms")]
[Authorize(Policy = Policies.AdminOnly)]
public class RoomsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RoomsController(AppDbContext dbContext)
    {
        _db = dbContext;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RoomListItemDto>>> GetAllRooms([FromQuery] RoomQuery query, CancellationToken ct)
    {
        IQueryable<Room> db_query = _db.Rooms;

        if(query.RoomTypeId is not null)
        {
            db_query = db_query.Where(x => x.RoomTypeId == query.RoomTypeId);
        }

        if(query.MinCapacity is not null)
        {
            db_query = db_query.Where(x => x.Capacity >= query.MinCapacity);
        }

        db_query = (query.SortBy, query.Desc) switch
        {
            ("pricePerNight", false) => db_query.OrderBy(x => x.PricePerNight).ThenBy(x => x.Id),
            ("pricePerNight", true) => db_query.OrderByDescending(x => x.PricePerNight).ThenByDescending(x => x.Id),
            (_, false) => db_query.OrderBy(x => x.Floor).ThenBy(x => x.Id),
            _ => db_query.OrderByDescending(x => x.Floor).ThenByDescending(x => x.Id),
        };

        return await db_query
            .Select(x => new RoomListItemDto
                (
                    x.Id,
                    x.RoomType.Name,
                    x.Number,
                    x.Floor,
                    x.PricePerNight,
                    x.Capacity
                ))
            .ToPagedResultAsync(query, ct);
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomDetailsDto>> GetRoomById([Range(1, int.MaxValue)] int id, CancellationToken ct)
    {
        return await LoadRoomDetailsAsync(id, ct);
    }

    [HttpGet("by-number/{number}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomDetailsDto>> GetRoomByNumber([RegularExpression(@"^([1-9]\d{0,5}|1\d{6}|2000000)$")] string number, CancellationToken ct)
    {
        var ent = await _db.Rooms
            .Join(_db.RoomTypes,
                r => r.RoomTypeId,
                t => t.Id,
                (room, type) => new
                {
                    room, type
                }
            )
            .Where(x => x.room.Number.Equals(number))
            .Select(x => new RoomDetailsDto
                    (x.room.Id, x.room.RoomTypeId, x.type.Name, x.room.Number, x.room.Floor, x.room.PricePerNight, x.room.Capacity)
            )
            .FirstOrDefaultAsync(ct);

        return ent is not null ? ent
        : throw new NotFoundException($"Кімнату за номером {number} не знайдено");
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RoomDetailsDto>> SaveRoom([FromBody] SaveRoomDto dto, CancellationToken ct)
    {
        if(await _db.Rooms.AnyAsync(x => x.Number.Equals(dto.Number), ct))
        {
            throw new ConflictException($"A room with a number {dto.Number} already exists.");
        }

        if(dto.Floor != GetFirstNumber(int.Parse(dto.Number)))
        {
            throw new BusinessRuleException($"Кімната з номером {dto.Number} не може існувати на поверсі {dto.Floor}");
        }

        if(!await _db.RoomTypes.AnyAsync(x => x.Id == dto.RoomTypeId, ct))
        {
            throw new NotFoundException($"Типу кімнати з id {dto.RoomTypeId} не існує");
        }

        var room = new Room {
            RoomTypeId = dto.RoomTypeId,
            Number = dto.Number,
            Floor = dto.Floor,
            PricePerNight = dto.PricePerNight,
            Capacity = dto.Capacity,
        };

        _db.Add(room);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetRoomById), new {Id = room.Id}, await LoadRoomDetailsAsync(room.Id, ct));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateRoom([FromRoute] int id, [FromBody] SaveRoomDto dto, CancellationToken ct)
    {
        var room = await _db.Rooms.FindAsync([id], ct);
        
        if ( room is null )
        {
            throw new NotFoundException($"Кімнату за id {id} не знайдено");
        }

        if(!await _db.Rooms.AnyAsync(x => x.Number.Equals(dto.Number), ct))
        {
            throw new NotFoundException($"Кімнату за номером {dto.Number} не знайдено");
        }

        if(!await _db.RoomTypes.AnyAsync(x => x.Id == dto.RoomTypeId, ct))
        {
            throw new ConflictException($"Типу кімнати з id {dto.RoomTypeId} не існує");
        }
        
        room.RoomTypeId = dto.RoomTypeId;
        room.Number = dto.Number;
        room.Floor = dto.Floor;
        room.PricePerNight = dto.PricePerNight;
        room.Capacity = dto.Capacity;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteRoom([FromRoute] int id, CancellationToken ct)
    {
        var room = await _db.Rooms.FindAsync([id], ct);
        
        if ( room is null )
        {
            throw new NotFoundException($"Кімнату за id {id} не знайдено");
        }
        
        _db.Rooms.Remove(room);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }


    //////////////////////////////////////////////////// UTILITY METHODS

    private async Task<RoomDetailsDto> LoadRoomDetailsAsync(int id, CancellationToken ct)
    {
        var ent = await _db.Rooms
            .Where(x => x.Id == id)
            .Select(x => new RoomDetailsDto
            (
                x.Id,
                x.RoomTypeId,
                x.RoomType.Name,
                x.Number,
                x.Floor,
                x.PricePerNight,
                x.Capacity
            ))
            .FirstOrDefaultAsync(ct);

        return ent is not null ? ent
        : throw new NotFoundException($"Кімнату за id {id} не знайдено");
    }

    private static int GetFirstNumber(int number)
    {
        int i = 0;
        while (number - (int)Math.Pow(10, ++i) >= 0) {}
        return number / (int)Math.Pow(10, (i - 1));
    }
}