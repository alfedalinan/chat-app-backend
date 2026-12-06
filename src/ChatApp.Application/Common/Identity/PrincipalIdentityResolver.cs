using System.Security.Claims;

namespace ChatApp.Application.Common.Identity;

public static class PrincipalIdentityResolver
{
    public static Guid? ResolveUserId(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var nameIdentifier = ResolveClaim(principal, ClaimTypes.NameIdentifier);
        var subject = ResolveClaim(principal, "sub");

        if ((nameIdentifier.Present && !nameIdentifier.Value.HasValue) ||
            (subject.Present && !subject.Value.HasValue) ||
            (nameIdentifier.Value.HasValue && subject.Value.HasValue && nameIdentifier.Value != subject.Value))
        {
            return null;
        }

        return nameIdentifier.Value ?? subject.Value;
    }

    private static (bool Present, Guid? Value) ResolveClaim(ClaimsPrincipal principal, string claimType)
    {
        var values = principal.FindAll(claimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (values.Length == 0)
        {
            return (false, null);
        }

        if (values.Length != 1 || !Guid.TryParse(values[0], out var userId))
        {
            return (true, null);
        }

        return (true, userId);
    }
}
