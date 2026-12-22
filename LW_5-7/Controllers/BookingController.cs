using Microsoft.AspNetCore.Mvc;
using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using LW_5_7.Dtos;
using Microsoft.EntityFrameworkCore;
using LW_5_7.Extensions;
using LW_5_7.Exceptions;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingController : ControllerBase
{
    private readonly AppDbContext _db;
    public BookingController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetAll([FromQuery] BookingQuery query, CancellationToken ct)
    {
        IQueryable<Booking> db_query = _db.Bookings;

        if(query.Status is not null)
        {
            db_query = db_query.Where(x => x.Status == query.Status);
        }

        if(query.GuestId is not null)
        {
            db_query = db_query.Where(x => x.GuestId == query.GuestId);
        }

        db_query = query.Desc switch
        {
            true => db_query.OrderByDescending(x => x.CheckIn),
            _ => db_query.OrderBy(x => x.CheckIn)
        };

        var bookings = db_query
            .Select(x => new BookingListItemDto
                (x.Id,
                x.Guest.FullName,
                x.CheckIn,
                x.CheckOut,
                x.CheckOut.DayNumber - x.CheckIn.DayNumber,
                x.Rooms.Count,
                x.Rooms.Sum(r => r.PricePerNight),
                x.Status)
            );
            
        return await bookings.ToPagedResultAsync(query, ct);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDetailsDto>> GetById([FromRoute] int id, CancellationToken ct)
    {
        return await LoadDetailsAsync(id, ct);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDetailsDto>> Create([FromBody] CreateBookingDto dto, CancellationToken ct)
    {
        if(!await _db.Guests.AnyAsync(x => x.Id == dto.GuestId, ct))
        {
            throw new NotFoundException($"Гостя з id {dto.GuestId} не існує");
        }

        var booking = new Booking
        {
            GuestId = dto.GuestId,
            CheckIn = dto.CheckIn,
            CheckOut = dto.CheckOut,
            CreatedAt = DateTime.UtcNow,
            Status = BookingStatus.Booked
        };

        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new {id = booking.Id}, await LoadDetailsAsync(booking.Id, ct));
    }

    [HttpPost("{id:int}/rooms")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingRoomDetailsDto>> CreatePositionByOperationId([FromRoute] int id, [FromBody] CreateBookingRoomDto dto, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");
        EnsureItemsEditable(booking);

        var roomToMoveIn = await _db.Rooms.FindAsync([dto.RoomId], ct) ?? throw new NotFoundException($"Кімнати за id {dto.RoomId} не знайдено");

        if(dto.GuestsCount > roomToMoveIn.Capacity)
        {
            throw new ConflictException($"Конфлікт даних: максимальна місткість кімнати - {roomToMoveIn.Capacity}");
        }

        BookingRoom room = new()
        {
            BookingId = id,
            RoomId = dto.RoomId,
            GuestsCount = dto.GuestsCount,
            PricePerNight = roomToMoveIn.PricePerNight
        };

        _db.BookingRooms.Add(room);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetById), new { id }, new BookingRoomDetailsDto(room.Id, id, room.RoomId, room.GuestsCount, room.PricePerNight));
    }

    [HttpPut("{id:int}/rooms/{lineId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdatePositionByOperationId([FromRoute] int id, [FromRoute] int lineId, [FromBody] UpdateBookingRoomDto dto, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");
        EnsureItemsEditable(booking);

        var roomToMoveIn = await _db.BookingRooms
                    .Join(_db.Rooms,
                        br => br.RoomId,
                        r => r.Id,
                        (br, r) => new
                        {
                            bookingRoom = br,
                            room = r
                        }
                    )
                    .FirstOrDefaultAsync(x => x.bookingRoom.Id == lineId && x.bookingRoom.BookingId == id, ct)
                    ?? throw new NotFoundException($"Кімната за id {lineId} не належить бронюванню за id {id} або її не знайдено");

        if(dto.GuestsCount > roomToMoveIn.room.Capacity)
        {
            throw new ConflictException($"Конфлікт даних: максимальна місткість кімнати - {roomToMoveIn.room.Capacity}");
        }

        roomToMoveIn.bookingRoom.GuestsCount = dto.GuestsCount;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteById(int id, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");;
        
        _db.Bookings.Remove(booking);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/check-in")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckIn(int id, CancellationToken ct)
    {
        // Booked → CheckedIn
        return await ChangeStatusAsync(id, [BookingStatus.Booked], BookingStatus.CheckedIn, ct);
    }

    [HttpPost("{id:int}/check-out")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckOut(int id, CancellationToken ct)
    {
        // CheckedIn → CheckedOut
        return await ChangeStatusAsync(id, [BookingStatus.CheckedIn], BookingStatus.CheckedOut, ct);
    }

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        // Booked → Cancelled
        return await ChangeStatusAsync(id, [BookingStatus.Booked], BookingStatus.Cancelled, ct);
    }


    // ///////////////////////////////////////// UTILITY METHODS
    public async Task<BookingDetailsDto> LoadDetailsAsync(int id, CancellationToken ct)
    {
        var bookings = _db.Bookings
            .Where(x => x.Id == id)
            .Select(x => new BookingDetailsDto
                (x.Id,
                x.GuestId,
                x.Guest.FullName,
                x.Rooms.Select(r => new BookingRoomDto
                    (r.Id, r.BookingId, r.Room.Number, r.Room.RoomType.Name, r.GuestsCount, r.PricePerNight)
                    ).ToList(),
                x.CheckIn,
                x.CheckOut,
                x.Rooms.Sum(r => r.PricePerNight),
                x.Status)
            );
        
        return await bookings.FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");
    }

    private static void EnsureItemsEditable(Booking booking)
    {
        if (booking.Status != BookingStatus.Booked)
        {
            throw new ConflictException(
                $"Бронювання можна змінювати лише у видачі зі статусом Booked, поточний статус — {booking.Status}");
        }
    }

    private async Task<IActionResult> ChangeStatusAsync(int id, BookingStatus[] allowedFrom, BookingStatus to, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не існує");
        
        if (!allowedFrom.Contains(booking.Status))
        {
            throw new ConflictException($"Перехід {booking.Status} → {to} недопустимий");
        }

        booking.Status = to;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}