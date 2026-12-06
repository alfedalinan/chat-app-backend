using ChatApp.Application.Common.Identity;
using ChatApp.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace ChatApp.Infrastructure.Identity;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user == null)
            {
                return null;
            }

            return PrincipalIdentityResolver.ResolveUserId(user);
        }
    }
}
