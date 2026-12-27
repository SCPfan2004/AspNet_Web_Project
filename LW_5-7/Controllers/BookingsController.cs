using Microsoft.AspNetCore.Mvc;
using Hotel.DAL.Data;
using Hotel.DAL.Entities;
using LW_5_7.Dtos;
using Microsoft.EntityFrameworkCore;
using LW_5_7.Extensions;
using LW_5_7.Exceptions;
using Microsoft.AspNetCore.Authorization;
using LW_5_7.Auth;

namespace LW_5_7.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _db;
    public BookingsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetAll([FromQuery] BookingQuery query, CancellationToken ct)
    {
        var ID = await GetOwnGuestIdAsync(ct) ?? query.GuestId;
        return await QueryBookingsAsync(query, ID, ct);
    }

    [HttpGet("/api/me/bookings")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetMine([FromQuery] BookingQuery query, CancellationToken ct)
    {
        var guestId = await FindCurrentGuestIdAsync(ct);
        if(guestId is null)
        {
            return new PagedResult<BookingListItemDto>([], query.Page, query.PageSize, 0);
        }
        return await QueryBookingsAsync(query, guestId, ct);
    }

    [HttpGet("/api/guests/{guestId:int}/bookings")]
    [Authorize(Policy = Policies.StaffOnly)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetByGuest([FromRoute] int guestId, [FromQuery] BookingQuery query, CancellationToken ct)
    {
        if(!await _db.Guests.AnyAsync(x => x.Id == guestId, ct))
        {
            throw new NotFoundException($"Гостя із id {guestId} не знайдено");
        }
        return await QueryBookingsAsync(query, guestId, ct);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDetailsDto>> GetById([FromRoute] int id, CancellationToken ct)
    {
        var booking = await LoadDetailsAsync(id, ct);
        await EnsureOwnerAsync(booking.GuestId, ct);
        return booking;
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDetailsDto>> Create([FromBody] CreateBookingDto dto, CancellationToken ct)
    {
        var guestId = await GetOwnGuestIdAsync(ct) ?? dto.GuestId;

        if(guestId is null)
        {
            ModelState.AddModelError(nameof(dto.GuestId), "Вкажіть читача");
            return ValidationProblem();
        }

        if(!await _db.Guests.AnyAsync(x => x.Id == dto.GuestId, ct))
        {
            throw new NotFoundException($"Гостя з id {dto.GuestId} не існує");
        }

        var booking = new Booking
        {
            GuestId = guestId.Value,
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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingRoomDetailsDto>> CreatePositionByOperationId([FromRoute] int id, [FromBody] CreateBookingRoomDto dto, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");
        EnsureItemsEditable(booking);
        await EnsureOwnerAsync(booking.GuestId, ct);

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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdatePositionByOperationId([FromRoute] int id, [FromRoute] int lineId, [FromBody] UpdateBookingRoomDto dto, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");
        EnsureItemsEditable(booking);
        await EnsureOwnerAsync(booking.GuestId, ct);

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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteById(int id, CancellationToken ct)
    {
        var booking = await _db.Bookings.FindAsync([id], ct) ?? throw new NotFoundException($"Бронювання за id {id} не знайдено");;
        await EnsureOwnerAsync(booking.GuestId, ct);

        _db.Bookings.Remove(booking);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/check-in")]
    [Authorize(Policy = Policies.StaffOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckIn(int id, CancellationToken ct)
    {
        // Booked → CheckedIn
        return await ChangeStatusAsync(id, [BookingStatus.Booked], BookingStatus.CheckedIn, ct);
    }

    [HttpPost("{id:int}/check-out")]
    [Authorize(Policy = Policies.StaffOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckOut(int id, CancellationToken ct)
    {
        // CheckedIn → CheckedOut
        return await ChangeStatusAsync(id, [BookingStatus.CheckedIn], BookingStatus.CheckedOut, ct);
    }

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        // Booked → Cancelled
        return await ChangeStatusAsync(id, [BookingStatus.Booked], BookingStatus.Cancelled, ct);
    }


    // ///////////////////////////////////////// UTILITY METHODS

    private async Task<ActionResult<PagedResult<BookingListItemDto>>> QueryBookingsAsync(BookingQuery query, int? ID, CancellationToken ct)
    {
        IQueryable<Booking> db_query = _db.Bookings;

        if(query.Status is not null)
        {
            db_query = db_query.Where(x => x.Status == query.Status);
        }

        if(ID is not null)
        {
            db_query = db_query.Where(x => x.GuestId == ID);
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

    private async Task EnsureOwnerAsync(int GuestId, CancellationToken ct)
    {
        int? guestId = await GetOwnGuestIdAsync(ct);
        if(guestId is not null && GuestId != guestId)
        {
            throw new ForbiddenException("Бронювання належить іншому гостю");
        }
    }

    private async Task<int?> FindCurrentGuestIdAsync(CancellationToken ct)
    {
        var userId = User.GetUserId();
        return await _db.Guests
            .Where(x => x.UserId == userId)
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<int?> GetOwnGuestIdAsync(CancellationToken ct)
    {
        if(User.IsStaff())
        {
            return null;
        }

        var guestId = await FindCurrentGuestIdAsync(ct);
        return guestId ?? throw new ForbiddenException("Обліковий запис не має профілю гостя");
    }

    private async Task<BookingDetailsDto> LoadDetailsAsync(int id, CancellationToken ct)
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
        
        await EnsureOwnerAsync(booking.GuestId, ct);
        
        if (!allowedFrom.Contains(booking.Status))
        {
            throw new ConflictException($"Перехід {booking.Status} → {to} недопустимий");
        }

        booking.Status = to;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}