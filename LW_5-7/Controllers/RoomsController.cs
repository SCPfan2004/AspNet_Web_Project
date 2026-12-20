using Microsoft.AspNetCore.Mvc;
using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using LW_5_7.Dtos;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/rooms")]
public class RoomsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RoomsController(AppDbContext dbContext)
    {
        _db = dbContext;
    }

    [HttpGet]
    public async Task<ActionResult<List<RoomDto>>> GetAllRooms(CancellationToken ct)
    {
        return await _db.Rooms.Select(x => x.ToDto()).ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RoomDto>> GetRoomById(int id, CancellationToken ct)
    {
        var room = await _db.Rooms.FindAsync([id], ct);
        return room is null ? NotFound() : room.ToDto();
    }

    [HttpGet("by-number/{number}")]
    public async Task<ActionResult<RoomDto>> GetRoomByNumber(string number, CancellationToken ct)
    {
        var room = await _db.Rooms.FirstOrDefaultAsync(x => x.Number.Equals(number), ct);
        return room is null ? NotFound() : room.ToDto();
    }

    [HttpPost]
    public async Task<ActionResult<RoomDto>> SaveRoom([FromBody] SaveRoomDto dto, CancellationToken ct)
    {
        bool roomInUse = await _db.Rooms.AnyAsync(x => x.Number.Equals(dto.Number), ct);

        if(roomInUse)
        {
            return Conflict($"A room with a number {dto.Number} already exists.");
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
        return CreatedAtAction(nameof(GetRoomById), new {Id = room.Id}, room.ToDto());
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult> UpdateRoom([FromRoute] int id, [FromBody] SaveRoomDto dto, CancellationToken ct)
    {
        var room = await _db.Rooms.FindAsync([id], ct);
        
        if ( room is null )
        {
            return NotFound();
        }

        bool roomInUse = await _db.Rooms.AnyAsync(x => x.Number.Equals(dto.Number), ct);

        if(!roomInUse)
        {
            return NotFound($"A room with a number {dto.Number} does not exist.");
        }

        bool isRoomTypeValid = await _db.RoomTypes.AnyAsync(x => x.Id == dto.RoomTypeId, ct);
        if(!isRoomTypeValid)
        {
            return Conflict($"Room type {dto.RoomTypeId} does not exist.");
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
    public async Task<ActionResult> UpdateRoom([FromRoute] int id, CancellationToken ct)
    {
        var room = await _db.Rooms.FindAsync([id], ct);
        
        if ( room is null )
        {
            return NotFound();
        }
        
        _db.Rooms.Remove(room);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}