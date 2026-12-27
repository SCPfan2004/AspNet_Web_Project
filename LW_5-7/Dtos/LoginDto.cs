using System.ComponentModel.DataAnnotations;

namespace LW_5_7.Dtos;

public record LoginDto(
    [EmailAddress]
    string Email,
    string Password
);