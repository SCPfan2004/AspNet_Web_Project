using System.ComponentModel.DataAnnotations;
using Hotel.DAL.Entities;

namespace LW_5_7.Dtos;

public record BookingListItemDto(int Id, string GuestName, DateOnly CheckedIn, DateOnly CheckedOut, int NightsCount, int RoomsCount, decimal Price, BookingStatus Status);
public record BookingDetailsDto(int Id, int GuestId, string GuestName, List<BookingRoomDto> Items, DateOnly CheckedIn, DateOnly CheckedOut, decimal Price, BookingStatus Status);

public record BookingRoomDto(int Id, int BookingId, string RoomNumber, string RoomTypeName, int GuestsCount, decimal PricePerNight);
public record BookingRoomDetailsDto(int Id, int BookingId, int RoomId, int GuestsCount, decimal PricePerNight);

public class BookingQuery : PageQuery
{
    public BookingStatus? Status { get; set; }
    public int? GuestId { get; set; }
    public bool Desc { get; set; } = false;
}

public record CreateBookingDto(
    [Range(1, int.MaxValue)]
    int? GuestId,
    DateOnly CheckIn,
    DateOnly CheckOut
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if(CheckIn >= CheckOut)
        {
            yield return new ValidationResult("Дата виселення має бути пізніше дати заселення", [nameof(CheckIn), nameof(CheckOut)]);
        }
    }
};

public record CreateBookingRoomDto([Range(1, int.MaxValue)] int RoomId, [Range(1, int.MaxValue)] int GuestsCount);
public record UpdateBookingRoomDto([Range(1, int.MaxValue)] int GuestsCount);