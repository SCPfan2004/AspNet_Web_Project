using System.ComponentModel.DataAnnotations;

namespace LW_5_7.Dtos;

public record RegisterDto(
    [EmailAddress]
    string Email,
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль має містити щонайменше 8 символів")]
    string Password,
    [StringLength(100, MinimumLength = 2)]
    string FullName
);