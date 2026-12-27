using System.ComponentModel.DataAnnotations;

namespace LW_5_7.Dtos;

public record RoomDetailsDto(int Id, int RoomTypeId, string RoomTypeName, string Number, int Floor, decimal PricePerNight, int Capacity);
public record RoomListItemDto(int Id, string RoomTypeName, string Number, int Floor, decimal PricePerNight, int Capacity);

public class RoomQuery : PageQuery
{
    [Range(1, int.MaxValue)]
    public int? RoomTypeId { get; set; }
    public int? MinCapacity { get; set; }
    [RegularExpression("^(pricePerNight|floor)$", ErrorMessage = "sortBy: pricePerNight або floor")]
    public string? SortBy { get; set; }
    public bool Desc { get; set; } = false;
}

public record SaveRoomDto(
    [Range(1, int.MaxValue)] int RoomTypeId,
    [Required]
    [RegularExpression(@"^([1-9]\d{0,5}|1\d{6}|2000000)$")] string Number,
    [Range(1, int.MaxValue)] int Floor,
    [Range(1, double.MaxValue)] decimal PricePerNight,
    [Range(1, int.MaxValue)] int Capacity
    );