using System.ComponentModel.DataAnnotations;

namespace LW_5_7.Dtos;

public record UserListItemDto(int Id, string Email, int RoleId, bool IsActive, DateTime CreatedAt);
public record ChangeRoleDto(
    [RegularExpression("^(Admin|Staff|Customer)$", ErrorMessage = "Роль: Admin, Staff або Customer")]
    string Role
);