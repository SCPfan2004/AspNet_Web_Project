using Hotel.DAL.Entities;

namespace LW_5_7.Dtos;

public static class MappingDtosExtensions
{
    public static RoomTypeDto ToDto(this RoomType roomType)
    {
        return new RoomTypeDto(roomType.Id, roomType.Name, roomType.Description);
    }
}