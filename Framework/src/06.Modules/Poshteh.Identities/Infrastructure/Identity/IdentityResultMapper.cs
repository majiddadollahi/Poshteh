using Microsoft.AspNetCore.Identity;
using Poshteh.Core.Domain;
using Poshteh.Identities.Domain;

namespace Poshteh.Identities.Infrastructure.Identity;

/// <summary>
/// Maps ASP.NET Core Identity errors to stable module codes. Password rule violations become one
/// <c>Identities.User.PasswordInvalid</c> error whose arguments are the individual rule codes, which the
/// localizer translates and joins (<c>Get(Error)</c> with string arguments).
/// </summary>
internal static class IdentityResultMapper
{
    public static Error ToError(IdentityResult result)
    {
        var errors = result.Errors.ToArray();

        if (errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return IdentitiesErrors.UserAlreadyExists;
        }

        if (errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return IdentitiesErrors.EmailAlreadyExists;
        }

        if (errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidUserName)))
        {
            return IdentitiesErrors.InvalidUserName;
        }

        if (errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidEmail)))
        {
            return IdentitiesErrors.InvalidEmail;
        }

        if (errors.Any(error => error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            return IdentitiesErrors.PasswordMismatch;
        }

        var passwordCodes = errors
            .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal) || error.Code.Contains('.', StringComparison.Ordinal))
            .Select(error => error.Code.Contains('.', StringComparison.Ordinal) ? error.Code : IdentitiesErrors.PasswordRulePrefix + error.Code)
            .Distinct(StringComparer.Ordinal)
            .Cast<object>()
            .ToArray();

        return passwordCodes.Length > 0
            ? Error.WithArgs(IdentitiesErrors.PasswordInvalidCode, passwordCodes)
            : new Error(IdentitiesErrors.OperationFailedCode);
    }
}
