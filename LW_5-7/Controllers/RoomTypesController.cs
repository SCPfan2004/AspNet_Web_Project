using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using LW_5_7.Dtos;
using LW_5_7.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/room-types")]
public class RoomTypesController : ControllerBase
{
    private readonly AppDbContext _db;
    public RoomTypesController(AppDbContext dbContext)
    {
        _db = dbContext;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<RoomTypeDto>>> GetAllRoomTypes(CancellationToken ct)
    {
        return await _db.RoomTypes.Select(x => x.ToDto()).ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomTypeDto>> GetRoomTypeById(int id, CancellationToken ct)
    {
        var roomType = await _db.RoomTypes.FindAsync([id], ct);
        return roomType is null ? throw new NotFoundException($"Тип кімнати за id {id} не знайдено") : roomType.ToDto();
    }

    [HttpGet("{id:int}/rooms")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<RoomListItemDto>>> GetRoomsByRoomType(int id, CancellationToken ct)
    {
        var roomType = await _db.RoomTypes.FindAsync([id], ct);
        
        if(roomType is null)
        {
            throw new NotFoundException($"Тип кімнати за id {id} не знайдено");
        }

        return await _db.Rooms
            .Where(x => x.RoomTypeId == roomType.Id)
            .OrderBy(x => x.Floor)
            .ThenBy(x => x.Number)
            .Select(x => new RoomListItemDto
                (x.Id, x.RoomType.Name, x.Number, x.Floor, x.PricePerNight, x.Capacity)
            )
            .ToListAsync(ct);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<RoomTypeDto>> SaveRoomType([FromBody] SaveRoomTypeDto dto, CancellationToken ct)
    {
        RoomType newRoomType = new RoomType
        {
            Name = dto.Name,
            Description = dto.Description
        };

        _db.Add(newRoomType);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetRoomTypeById), new {Id = newRoomType.Id}, newRoomType.ToDto());
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRoomType(int id, [FromBody] SaveRoomTypeDto dto, CancellationToken ct)
    {
        var obj = await _db.RoomTypes.FindAsync([id], ct);

        if(obj is null)
        {
            throw new NotFoundException($"Тип кімнати за id {id} не знайдено");
        }

        obj.Name = dto.Name;
        obj.Description = dto.Description;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRoomType(int id, CancellationToken ct)
    {
        var obj = await _db.RoomTypes.FindAsync([id], ct);

        if(obj is null)
        {
            throw new NotFoundException($"Тип кімнати за id {id} не знайдено");
        }

        _db.RoomTypes.Remove(obj);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}