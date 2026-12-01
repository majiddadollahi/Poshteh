using Microsoft.AspNetCore.Identity;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Domain.Users;

namespace Poshteh.Identities.Infrastructure.Identity;

/// <summary>Plugs the host's <see cref="IIdentityPasswordRule"/>s into ASP.NET Core Identity password validation.</summary>
internal sealed class PasswordRuleValidator(IEnumerable<IIdentityPasswordRule> rules) : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        var codes = rules
            .SelectMany(rule => rule.Validate(password ?? string.Empty, user.UserName ?? string.Empty))
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Distinct(StringComparer.Ordinal)
            .Select(code => new IdentityError { Code = code, Description = code })
            .ToArray();

        return Task.FromResult(codes.Length == 0 ? IdentityResult.Success : IdentityResult.Failed(codes));
    }
}
