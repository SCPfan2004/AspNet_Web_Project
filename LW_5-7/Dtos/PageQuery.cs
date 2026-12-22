using System.ComponentModel.DataAnnotations;

namespace LW_5_7.Dtos;

public class PageQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(List<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages = (int)Math.Ceiling(TotalCount / (double)PageSize);
}