namespace LW_5_7.Dtos;

public record RoomTypeDto(int Id, string Name, string? Description);
public record SaveRoomTypeDto(string Name, string? Description);