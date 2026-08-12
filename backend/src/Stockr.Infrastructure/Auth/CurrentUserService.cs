using System.Text;
using Microsoft.AspNetCore.Http;
using Stockr.Application.Auth.Abstractions;

namespace Stockr.Infrastructure.Auth;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string GetUserId()
    {
        var authHeader = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrEmpty(authHeader)) return "default";

        var token = authHeader.Replace("Bearer ", "").Replace("bearer ", "");
        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token));
            var parts = decoded.Split(':');
            return parts.Length > 0 && !string.IsNullOrEmpty(parts[0]) ? parts[0] : "default";
        }
        catch
        {
            return "default";
        }
    }
}
