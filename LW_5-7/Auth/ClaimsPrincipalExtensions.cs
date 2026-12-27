using System.Security.Claims;
using Hotel.DAL.Entities;

namespace LW_5_7.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
    {
        return int.Parse(user.FindFirstValue(AppClaims.UserId)!);
    }

    public static bool IsStaff(this ClaimsPrincipal user)
    {
        return user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Staff);
    }
}