using System.Security.Claims;
using ChatApp.Application.Common.Identity;
using FluentAssertions;

namespace ChatApp.Application.Tests.Common.Identity;

public class PrincipalIdentityResolverTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void ResolveUserId_ShouldAcceptNameIdentifierOnly() =>
        Resolve((ClaimTypes.NameIdentifier, UserId.ToString())).Should().Be(UserId);

    [Fact]
    public void ResolveUserId_ShouldAcceptSubjectOnly() =>
        Resolve(("sub", UserId.ToString())).Should().Be(UserId);

    [Fact]
    public void ResolveUserId_ShouldAcceptMatchingClaims() =>
        Resolve((ClaimTypes.NameIdentifier, UserId.ToString()), ("sub", UserId.ToString())).Should().Be(UserId);

    [Theory]
    [InlineData("not-a-guid", null)]
    [InlineData(null, "not-a-guid")]
    public void ResolveUserId_ShouldRejectMalformedClaims(string? nameIdentifier, string? subject)
    {
        var claims = new List<(string Type, string Value)>();
        if (nameIdentifier != null) claims.Add((ClaimTypes.NameIdentifier, nameIdentifier));
        if (subject != null) claims.Add(("sub", subject));

        Resolve(claims.ToArray()).Should().BeNull();
    }

    [Fact]
    public void ResolveUserId_ShouldRejectConflictingClaims() =>
        Resolve((ClaimTypes.NameIdentifier, UserId.ToString()), ("sub", Guid.NewGuid().ToString())).Should().BeNull();

    [Fact]
    public void ResolveUserId_ShouldRejectMissingClaims() =>
        PrincipalIdentityResolver.ResolveUserId(new ClaimsPrincipal(new ClaimsIdentity()))
            .Should().BeNull();

    private static Guid? Resolve(params (string Type, string Value)[] claims) =>
        PrincipalIdentityResolver.ResolveUserId(new ClaimsPrincipal(
            new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "test")));
}
